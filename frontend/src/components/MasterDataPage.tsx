"use client";

import { FormEvent, ReactNode, useCallback, useEffect, useMemo, useState } from "react";
import api, { getApiErrorMessage } from "@/lib/api";
import { useSession } from "@/app/(protected)/layout";

type FormValue = string | number | boolean | string[] | null;
type DataRow = Record<string, unknown> & { id: string };

export interface FieldOption {
  value: string;
  label: string;
}

export interface FormField {
  name: string;
  label: string;
  type?: "text" | "number" | "password" | "select" | "checkbox" | "checkboxes" | "image";
  required?: boolean;
  requiredOnCreate?: boolean;
  defaultValue?: FormValue;
  options?: FieldOption[];
  optionsEndpoint?: string;
  optionValueKey?: string;
  optionLabelKey?: string;
  placeholder?: string;
  description?: string;
  minLength?: number;
  hiddenWhen?: { fieldName: string; equals: string };
  selectionRules?: { roleField: string; byRole: Record<string, { min: number; max: number; instruction: string }> };
}

export interface TableColumn {
  key: string;
  label: string;
  format?: (value: unknown, row: DataRow) => ReactNode;
}

interface MasterDataPageProps {
  title: string;
  description: string;
  endpoint: string;
  columns: TableColumn[];
  fields: FormField[];
  filterName?: string;
  filterEndpoint?: string;
  filterLabel?: string;
  rowAction?: (row: DataRow) => ReactNode;
}

function getErrorMessage(error: unknown): string {
  return getApiErrorMessage(error);
}

function getInitialForm(fields: FormField[], row?: DataRow): Record<string, FormValue> {
  return Object.fromEntries(
    fields.map((field) => {
      if (field.type === "password") return [field.name, ""];
      const value = row?.[field.name];
      if (value !== undefined) return [field.name, value as FormValue];
      if (field.defaultValue !== undefined) return [field.name, field.defaultValue];
      if (field.type === "checkbox") return [field.name, false];
      if (field.type === "checkboxes") return [field.name, Array.isArray(value) ? value as string[] : []];
      return [field.name, ""];
    }),
  );
}

export default function MasterDataPage({
  title,
  description,
  endpoint,
  columns,
  fields,
  filterName,
  filterEndpoint,
  filterLabel,
  rowAction,
}: MasterDataPageProps) {
  const { user } = useSession();
  const canManage = user.role === "Owner" || user.role === "Admin";
  const [rows, setRows] = useState<DataRow[]>([]);
  const [optionsByEndpoint, setOptionsByEndpoint] = useState<Record<string, FieldOption[]>>({});
  const [search, setSearch] = useState("");
  const [filterValue, setFilterValue] = useState("");
  const [loading, setLoading] = useState(true);
  const [errorMessage, setErrorMessage] = useState("");
  const [notice, setNotice] = useState("");
  const [editing, setEditing] = useState<DataRow | null>(null);
  const [form, setForm] = useState<Record<string, FormValue>>({});
  const [saving, setSaving] = useState(false);
  const [uploadingImage, setUploadingImage] = useState(false);

  const loadRows = useCallback(async () => {
    try {
      const params = filterName && filterValue ? { [filterName]: filterValue } : undefined;
      const response = await api.get<DataRow[]>(endpoint, { params });
      setRows(response.data);
      setErrorMessage("");
    } catch (error: unknown) {
      setErrorMessage(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, [endpoint, filterName, filterValue]);

  useEffect(() => {
    let active = true;
    const params = filterName && filterValue ? { [filterName]: filterValue } : undefined;
    api.get<DataRow[]>(endpoint, { params })
      .then(({ data }) => {
        if (active) {
          setRows(data);
          setErrorMessage("");
        }
      })
      .catch((error: unknown) => {
        if (active) setErrorMessage(getErrorMessage(error));
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [endpoint, filterName, filterValue]);

  useEffect(() => {
    const sources = new Set(
      [
        ...fields.map((field) => field.optionsEndpoint),
        filterEndpoint,
      ].filter((source): source is string => Boolean(source)),
    );
    if (sources.size === 0) return;

    let active = true;
    void Promise.all(
      [...sources].map(async (source) => {
        const { data } = await api.get<Record<string, unknown>[]>(source);
        const field = fields.find((candidate) => candidate.optionsEndpoint === source);
        const valueKey = field?.optionValueKey ?? "id";
        const labelKey = field?.optionLabelKey ?? "name";
        return [
          source,
          data.map((item) => ({
            value: String(item[valueKey] ?? ""),
            label: String(item[labelKey] ?? ""),
          })),
        ] as const;
      }),
    )
      .then((entries) => {
        if (active) setOptionsByEndpoint(Object.fromEntries(entries));
      })
      .catch((error: unknown) => {
        if (active) setErrorMessage(getErrorMessage(error));
      });

    return () => {
      active = false;
    };
  }, [fields, filterEndpoint]);

  const visibleRows = useMemo(() => {
    const query = search.trim().toLocaleLowerCase();
    if (!query) return rows;
    return rows.filter((row) =>
      columns.some((column) =>
        String(row[column.key] ?? "").toLocaleLowerCase().includes(query),
      ),
    );
  }, [columns, rows, search]);

  function openCreate() {
    setEditing(null);
    setForm(getInitialForm(fields));
    setNotice("");
  }

  function openEdit(row: DataRow) {
    setEditing(row);
    setForm(getInitialForm(fields, row));
    setNotice("");
  }

  function closeForm() {
    setEditing(null);
    setForm({});
  }

  function updateField(name: string, value: FormValue) {
    setForm((current) => ({ ...current, [name]: value }));
  }

  async function submitForm(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (uploadingImage) return;
    setSaving(true);
    setErrorMessage("");
    try {
      const payload = Object.fromEntries(
        fields.map((field) => {
          const value = form[field.name];
          if (field.type === "number") return [field.name, value === "" ? null : Number(value)];
          if (field.type === "select") return [field.name, value || null];
          return [field.name, value];
        }),
      );
      for (const field of fields) {
        if (field.hiddenWhen && form[field.hiddenWhen.fieldName] === field.hiddenWhen.equals) continue;
        if (field.type !== "checkboxes" || !field.selectionRules) continue;
        const role = String(form[field.selectionRules.roleField] ?? "");
        const rule = field.selectionRules.byRole[role];
        const selected = form[field.name];
        const count = Array.isArray(selected) ? selected.length : 0;
        if (rule && (count < rule.min || count > rule.max)) {
          setErrorMessage(rule.instruction);
          return;
        }
      }
      if (editing) {
        await api.put(`${endpoint}/${editing.id}`, payload);
        setNotice("Data berhasil diperbarui.");
      } else {
        await api.post(endpoint, payload);
        setNotice("Data berhasil ditambahkan.");
      }
      closeForm();
      await loadRows();
    } catch (error: unknown) {
      setErrorMessage(getErrorMessage(error));
    } finally {
      setSaving(false);
    }
  }

  async function deleteRow(row: DataRow) {
    const name = String(row.name ?? row.fullName ?? row.username ?? "data ini");
    if (!window.confirm(`Hapus ${name}?`)) return;
    setErrorMessage("");
    setNotice("");
    try {
      await api.delete(`${endpoint}/${row.id}`);
      setNotice("Data berhasil dihapus.");
      await loadRows();
    } catch (error: unknown) {
      setErrorMessage(getErrorMessage(error));
    }
  }

  return (
    <section>
      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">{title}</h1>
          <p className="mt-1 text-sm text-stone-500">{description}</p>
        </div>
        {canManage && (
          <button
            type="button"
            onClick={openCreate}
            className="rounded-lg bg-orange-700 px-4 py-2.5 text-sm font-semibold text-white hover:bg-orange-800"
          >
            + Tambah data
          </button>
        )}
      </div>

      <div className="mt-6 flex flex-col gap-3 sm:flex-row">
        <input
          type="search"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
          placeholder="Cari data..."
          className="w-full rounded-lg border border-stone-300 bg-white px-3 py-2 text-sm outline-none focus:border-orange-600 sm:max-w-sm"
        />
        {filterName && filterEndpoint && (
          <select
            value={filterValue}
            onChange={(event) => {
              setLoading(true);
              setFilterValue(event.target.value);
            }}
            aria-label={filterLabel ?? "Filter"}
            className="rounded-lg border border-stone-300 bg-white px-3 py-2 text-sm"
          >
            <option value="">Semua {filterLabel ?? "data"}</option>
            {(optionsByEndpoint[filterEndpoint] ?? []).map((option) => (
              <option value={option.value} key={option.value}>
                {option.label}
              </option>
            ))}
          </select>
        )}
      </div>

      {notice && (
        <p role="status" className="mt-4 rounded-lg bg-green-50 px-4 py-3 text-sm text-green-800">
          {notice}
        </p>
      )}
      {errorMessage && (
        <p role="alert" className="mt-4 rounded-lg bg-red-50 px-4 py-3 text-sm text-red-800">
          {errorMessage}
        </p>
      )}

      <div className="mt-4 overflow-hidden rounded-xl border border-stone-200 bg-white">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[640px] border-collapse text-left text-sm">
            <thead className="bg-stone-50 text-xs uppercase tracking-wide text-stone-500">
              <tr>
                {columns.map((column) => (
                  <th key={column.key} className="px-4 py-3 font-semibold">{column.label}</th>
                ))}
                {(canManage || rowAction) && <th className="px-4 py-3 font-semibold">Aksi</th>}
              </tr>
            </thead>
            <tbody className="divide-y divide-stone-100">
              {loading ? (
                <tr><td colSpan={columns.length + 1} className="px-4 py-10 text-center text-stone-500">Memuat data...</td></tr>
              ) : visibleRows.length === 0 ? (
                <tr><td colSpan={columns.length + 1} className="px-4 py-10 text-center text-stone-500">Belum ada data.</td></tr>
              ) : (
                visibleRows.map((row) => (
                  <tr key={row.id} className="hover:bg-stone-50/70">
                    {columns.map((column) => (
                      <td key={column.key} className="px-4 py-3.5 text-stone-700">
                        {column.format
                          ? column.format(row[column.key], row)
                          : String(row[column.key] ?? "—")}
                      </td>
                    ))}
                    {(canManage || rowAction) && (
                      <td className="px-4 py-3.5">
                        <div className="flex items-center gap-3">
                          {canManage && (
                            <>
                              <button type="button" onClick={() => openEdit(row)} className="font-medium text-orange-800 hover:underline">
                                Ubah
                              </button>
                              <button type="button" onClick={() => void deleteRow(row)} className="font-medium text-red-700 hover:underline">
                                Hapus
                              </button>
                            </>
                          )}
                          {rowAction?.(row)}
                        </div>
                      </td>
                    )}
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
        <div className="border-t border-stone-100 px-4 py-3 text-xs text-stone-500">
          {visibleRows.length} data ditampilkan
        </div>
      </div>

      {editing !== null || (canManage && Object.keys(form).length > 0) ? (
        <div className="fixed inset-0 z-30 grid place-items-center overflow-y-auto bg-stone-950/40 p-4">
          <section
            role="dialog"
            aria-modal="true"
            aria-labelledby="master-form-title"
            className="my-auto w-full max-w-xl rounded-2xl bg-white p-6 shadow-xl"
          >
            <div className="flex items-start justify-between gap-4">
              <div>
                <h2 id="master-form-title" className="text-lg font-bold">
                  {editing ? `Ubah ${title.toLocaleLowerCase()}` : `Tambah ${title.toLocaleLowerCase()}`}
                </h2>
                <p className="mt-1 text-sm text-stone-500">Lengkapi informasi berikut.</p>
              </div>
              <button type="button" onClick={closeForm} aria-label="Tutup formulir" className="text-2xl leading-none text-stone-400 hover:text-stone-700">
                ×
              </button>
            </div>
            <form onSubmit={submitForm} className="mt-5 space-y-4">
              {fields.map((field) => {
                if (field.hiddenWhen && form[field.hiddenWhen.fieldName] === field.hiddenWhen.equals) return null;
                const value = form[field.name];
                const required = field.required ?? (field.requiredOnCreate ? !editing : true);
                if (field.type === "checkbox") {
                  return (
                    <label key={field.name} className="flex items-center gap-3 text-sm font-medium text-stone-700">
                      <input
                        type="checkbox"
                        checked={Boolean(value)}
                        onChange={(event) => updateField(field.name, event.target.checked)}
                        className="size-4 accent-orange-700"
                      />
                      {field.label}
                    </label>
                  );
                }

                if (field.type === "image") {
                  const imageUrl = typeof value === "string" ? value : "";
                  const apiOrigin = (process.env.NEXT_PUBLIC_API_URL ?? "").replace(/\/api\/v1\/?$/, "");
                  const previewUrl = imageUrl.startsWith("/") ? `${apiOrigin}${imageUrl}` : imageUrl;
                  return (
                    <div key={field.name} className="block text-sm font-medium text-stone-700">
                      <span>{field.label}</span>
                      <input
                        type="file"
                        accept="image/jpeg,image/png,image/webp"
                        disabled={uploadingImage}
                        onChange={async (event) => {
                          const file = event.target.files?.[0];
                          if (!file) return;
                          setUploadingImage(true);
                          setErrorMessage("");
                          try {
                            const upload = new FormData();
                            upload.append("image", file);
                            const { data } = await api.post<{ imageUrl: string }>("/catalog-images", upload);
                            updateField(field.name, data.imageUrl);
                          } catch (error: unknown) {
                            setErrorMessage(getErrorMessage(error));
                          } finally {
                            setUploadingImage(false);
                            event.target.value = "";
                          }
                        }}
                        className="mt-1.5 block w-full rounded-lg border border-stone-300 bg-white px-3 py-2.5 text-sm font-normal"
                      />
                      <p className="mt-1 text-xs font-normal text-stone-500">JPG, PNG, atau WebP. Maksimal 5 MB.</p>
                      {uploadingImage && <p className="mt-2 text-xs text-stone-500">Mengunggah gambar...</p>}
                      {previewUrl && <img src={previewUrl} alt={`Pratinjau ${field.label.toLocaleLowerCase()}`} className="mt-3 h-24 w-24 rounded-lg border border-stone-200 object-cover" />}
                    </div>
                  );
                }

                if (field.type === "select") {
                  const availableOptions = field.options ?? optionsByEndpoint[field.optionsEndpoint ?? ""] ?? [];
                  const options = field.name === "role" && user.role !== "Owner"
                    ? availableOptions.filter((option) => option.value === "Employee")
                    : availableOptions;
                  return (
                    <label key={field.name} className="block text-sm font-medium text-stone-700">
                      {field.label}
                      <select
                        disabled={field.name === "role" && user.role !== "Owner"}
                        required={required}
                        value={String(value ?? "")}
                        onChange={(event) => updateField(field.name, event.target.value || null)}
                        className="mt-1.5 w-full rounded-lg border border-stone-300 bg-white px-3 py-2.5 outline-none focus:border-orange-600"
                      >
                        <option value="">Pilih {field.label.toLocaleLowerCase()}</option>
                        {options.map((option) => (
                          <option key={option.value} value={option.value}>{option.label}</option>
                        ))}
                      </select>
                    </label>
                  );
                }

                if (field.type === "checkboxes") {
                  const availableOptions = field.options ?? optionsByEndpoint[field.optionsEndpoint ?? ""] ?? [];
                  const role = String(form[field.selectionRules?.roleField ?? ""] ?? "");
                  const rule = field.selectionRules?.byRole[role];
                  const selectedValues = Array.isArray(value) ? value : [];
                  return (
                    <fieldset key={field.name} className="rounded-xl border border-stone-200 p-4">
                      <legend className="px-1 text-sm font-semibold text-stone-800">{field.label}</legend>
                      {field.description && <p className="mb-3 text-xs leading-5 text-stone-500">{field.description}</p>}
                      <div className="grid gap-2 sm:grid-cols-2">
                        {availableOptions.map((option) => {
                          const checked = selectedValues.includes(option.value);
                          const atLimit = Boolean(rule && selectedValues.length >= rule.max && !checked);
                          return (
                            <label key={option.value} className={`flex items-center gap-2 rounded-lg border px-3 py-2.5 text-sm ${checked ? "border-orange-300 bg-orange-50" : "border-stone-200"}`}>
                              <input
                                type="checkbox"
                                checked={checked}
                                disabled={atLimit}
                                onChange={(event) => updateField(field.name, event.target.checked
                                  ? [...selectedValues, option.value]
                                  : selectedValues.filter((id) => id !== option.value))}
                                className="size-4 accent-orange-700"
                              />
                              {option.label}
                            </label>
                          );
                        })}
                      </div>
                      {rule && <p className="mt-3 text-xs font-medium text-stone-600">Aturan: {rule.instruction}</p>}
                    </fieldset>
                  );
                }

                return (
                  <label key={field.name} className="block text-sm font-medium text-stone-700">
                    {field.label}
                    <input
                      type={field.type ?? "text"}
                      required={required}
                      minLength={field.minLength}
                      min={field.type === "number" ? 0 : undefined}
                      step={field.type === "number" ? "any" : undefined}
                      value={String(value ?? "")}
                      placeholder={field.placeholder}
                      onChange={(event) =>
                        updateField(
                          field.name,
                          field.type === "number" && event.target.value !== ""
                            ? Number(event.target.value)
                            : event.target.value,
                        )
                      }
                      className="mt-1.5 w-full rounded-lg border border-stone-300 px-3 py-2.5 outline-none focus:border-orange-600"
                    />
                    {field.description && <span className="mt-1 block text-xs font-normal leading-5 text-stone-500">{field.description}</span>}
                  </label>
                );
              })}
              <div className="flex justify-end gap-3 border-t border-stone-100 pt-4">
                <button type="button" onClick={closeForm} className="rounded-lg border border-stone-300 px-4 py-2 text-sm font-medium hover:bg-stone-50">
                  Batal
                </button>
                <button type="submit" disabled={saving || uploadingImage} className="rounded-lg bg-orange-700 px-4 py-2 text-sm font-semibold text-white hover:bg-orange-800 disabled:opacity-60">
                  {saving ? "Menyimpan..." : "Simpan"}
                </button>
              </div>
            </form>
          </section>
        </div>
      ) : null}
    </section>
  );
}
