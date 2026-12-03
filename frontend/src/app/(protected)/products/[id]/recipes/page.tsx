"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import axios from "axios";
import api from "@/lib/api";
import { useSession } from "@/app/(protected)/layout";

interface Product {
  id: string;
  name: string;
  categoryName: string;
}

interface RawMaterial {
  id: string;
  name: string;
  unitName: string;
}

interface RecipeItem {
  id: string;
  productId: string;
  rawMaterialId: string;
  rawMaterialName: string;
  unitName: string;
  quantityRequired: number;
}

interface RecipeFormRow {
  key: number;
  rawMaterialId: string;
  quantityRequired: string;
}

interface ApiProblem {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

function getErrorMessage(error: unknown): string {
  if (axios.isAxiosError<ApiProblem>(error)) {
    const problem = error.response?.data;
    const validationMessage = problem?.errors
      ? Object.values(problem.errors).flat().join(" ")
      : "";
    return validationMessage || problem?.detail || problem?.title || "Permintaan gagal diproses.";
  }
  return "Terjadi kesalahan yang tidak diketahui.";
}

export default function ProductRecipesPage() {
  const { id } = useParams<{ id: string }>();
  const { user } = useSession();
  const canManage = user.role === "Owner" || user.role === "Admin";
  const nextRowKey = useRef(1);
  const [product, setProduct] = useState<Product | null>(null);
  const [materials, setMaterials] = useState<RawMaterial[]>([]);
  const [rows, setRows] = useState<RecipeFormRow[]>([]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");

  useEffect(() => {
    let active = true;
    async function load() {
      try {
        const [productResult, materialResult, recipeResult] = await Promise.all([
          api.get<Product>(`/products/${id}`),
          api.get<RawMaterial[]>("/raw-materials"),
          api.get<RecipeItem[]>(`/products/${id}/recipes`),
        ]);
        if (!active) return;
        setProduct(productResult.data);
        setMaterials(materialResult.data);
        setRows(recipeResult.data.map((item) => ({
          key: nextRowKey.current++,
          rawMaterialId: item.rawMaterialId,
          quantityRequired: String(item.quantityRequired),
        })));
      } catch (requestError: unknown) {
        if (active) setError(getErrorMessage(requestError));
      } finally {
        if (active) setLoading(false);
      }
    }

    void load();
    return () => {
      active = false;
    };
  }, [id]);

  function addRow() {
    setRows((current) => [
      ...current,
      { key: nextRowKey.current++, rawMaterialId: "", quantityRequired: "" },
    ]);
  }

  function updateRow(key: number, patch: Partial<RecipeFormRow>) {
    setRows((current) => current.map((row) => row.key === key ? { ...row, ...patch } : row));
  }

  async function saveRecipe() {
    setSaving(true);
    setError("");
    setMessage("");
    try {
      const { data } = await api.put<RecipeItem[]>(`/products/${id}/recipes`, {
        items: rows.map((row) => ({
          rawMaterialId: row.rawMaterialId,
          quantityRequired: Number(row.quantityRequired),
        })),
      });
      setRows(data.map((item) => ({
        key: nextRowKey.current++,
        rawMaterialId: item.rawMaterialId,
        quantityRequired: String(item.quantityRequired),
      })));
      setMessage("Komposisi resep berhasil disimpan.");
    } catch (requestError: unknown) {
      setError(getErrorMessage(requestError));
    } finally {
      setSaving(false);
    }
  }

  return (
    <section>
      <Link href="/products" className="text-sm font-medium text-orange-800 hover:underline">
        ← Kembali ke master produk
      </Link>
      <div className="mt-4 flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <p className="text-sm font-medium text-stone-500">Manajemen Resep / Komposisi Produk</p>
          <h1 className="mt-1 text-2xl font-bold">{product?.name ?? "Resep Produk"}</h1>
          {product && <p className="mt-1 text-sm text-stone-500">Kategori: {product.categoryName}</p>}
        </div>
        {canManage && (
          <button
            type="button"
            onClick={addRow}
            className="rounded-lg border border-orange-700 px-4 py-2.5 text-sm font-semibold text-orange-800 hover:bg-orange-50"
          >
            + Tambah bahan
          </button>
        )}
      </div>

      {message && <p role="status" className="mt-5 rounded-lg bg-green-50 px-4 py-3 text-sm text-green-800">{message}</p>}
      {error && <p role="alert" className="mt-5 rounded-lg bg-red-50 px-4 py-3 text-sm text-red-800">{error}</p>}

      <div className="mt-6 overflow-hidden rounded-xl border border-stone-200 bg-white">
        {loading ? (
          <p className="px-5 py-10 text-center text-sm text-stone-500">Memuat komposisi resep...</p>
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[620px] text-left text-sm">
                <thead className="bg-stone-50 text-xs uppercase tracking-wide text-stone-500">
                  <tr>
                    <th className="px-4 py-3 font-semibold">Bahan baku</th>
                    <th className="px-4 py-3 font-semibold">Kuantitas per produk</th>
                    {canManage && <th className="px-4 py-3 font-semibold">Aksi</th>}
                  </tr>
                </thead>
                <tbody className="divide-y divide-stone-100">
                  {rows.length === 0 ? (
                    <tr>
                      <td colSpan={canManage ? 3 : 2} className="px-4 py-10 text-center text-stone-500">
                        Belum ada bahan pada resep ini.
                      </td>
                    </tr>
                  ) : rows.map((row) => (
                    <tr key={row.key}>
                      <td className="px-4 py-3">
                        <select
                          disabled={!canManage}
                          required
                          value={row.rawMaterialId}
                          onChange={(event) => updateRow(row.key, { rawMaterialId: event.target.value })}
                          className="w-full rounded-lg border border-stone-300 bg-white px-3 py-2 disabled:bg-stone-50"
                        >
                          <option value="">Pilih bahan baku</option>
                          {materials.map((material) => (
                            <option key={material.id} value={material.id}>
                              {material.name} ({material.unitName})
                            </option>
                          ))}
                        </select>
                      </td>
                      <td className="px-4 py-3">
                        <div className="flex items-center gap-2">
                          <input
                            type="number"
                            min="0.001"
                            step="0.001"
                            required
                            disabled={!canManage}
                            value={row.quantityRequired}
                            onChange={(event) => updateRow(row.key, { quantityRequired: event.target.value })}
                            className="w-full rounded-lg border border-stone-300 px-3 py-2 disabled:bg-stone-50"
                          />
                          <span className="shrink-0 text-xs text-stone-500">
                            {materials.find((material) => material.id === row.rawMaterialId)?.unitName ?? ""}
                          </span>
                        </div>
                      </td>
                      {canManage && (
                        <td className="px-4 py-3">
                          <button
                            type="button"
                            onClick={() => setRows((current) => current.filter((item) => item.key !== row.key))}
                            className="font-medium text-red-700 hover:underline"
                          >
                            Hapus
                          </button>
                        </td>
                      )}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {canManage && (
              <div className="flex justify-end border-t border-stone-100 p-4">
                <button
                  type="button"
                  disabled={saving}
                  onClick={() => void saveRecipe()}
                  className="rounded-lg bg-orange-700 px-5 py-2.5 text-sm font-semibold text-white hover:bg-orange-800 disabled:cursor-not-allowed disabled:opacity-50"
                >
                  {saving ? "Menyimpan..." : "Simpan komposisi"}
                </button>
              </div>
            )}
          </>
        )}
      </div>
      <p className="mt-3 text-xs leading-5 text-stone-500">
        Simpan akan mengganti komposisi resep secara atomik; bahan yang dihapus dari formulir juga dihapus dari resep.
      </p>
    </section>
  );
}
