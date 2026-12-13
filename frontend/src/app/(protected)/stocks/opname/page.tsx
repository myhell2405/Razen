"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";
import { useSession } from "@/app/(protected)/layout";
import {
  BranchSelect,
  Notice,
  PageHeader,
  formatDate,
  formatQuantity,
  getInventoryError,
  inputClass,
  primaryButtonClass,
  useInventoryOptions,
} from "@/components/InventoryCommon";
import api from "@/lib/api";
import { useBranchSelection } from "@/components/OperationsCommon";

interface StockBalance {
  rawMaterialId: string;
  currentStock: number;
}

interface OpnameItem {
  id: string;
  rawMaterialId: string;
  rawMaterialName: string;
  unitName: string;
  systemStock: number;
  physicalStock: number;
  difference: number;
  reason: string;
}

interface StockOpname {
  id: string;
  branchName: string;
  userName: string;
  opnameDate: string;
  items: OpnameItem[];
}

interface CountInput {
  physicalStock: string;
  reason: string;
}

export default function StockOpnamePage() {
  const { user } = useSession();
  const { branches, materials, loading: optionsLoading, error: optionsError } = useInventoryOptions();
  const canViewAll = user.role === "Owner";
  const [branchId, setBranchId] = useBranchSelection(user);
  const [opnameDate, setOpnameDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [notes, setNotes] = useState("");
  const [balances, setBalances] = useState<StockBalance[]>([]);
  const [counts, setCounts] = useState<Record<string, CountInput>>({});
  const [history, setHistory] = useState<StockOpname[]>([]);
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  useEffect(() => {
    let active = true;
    if (!branchId) {
      return () => {
        active = false;
      };
    }

    Promise.all([
      api.get<StockBalance[]>("/stocks", { params: { branchId } }),
      api.get<StockOpname[]>("/stock-opnames", { params: { branchId } }),
    ])
      .then(([stockResponse, opnameResponse]) => {
        if (!active) return;
        const nextBalances = stockResponse.data;
        setBalances(nextBalances);
        setHistory(opnameResponse.data);
        setCounts(Object.fromEntries(materials.map((material) => [
          material.id,
          {
            physicalStock: String(nextBalances.find((stock) => stock.rawMaterialId === material.id)?.currentStock ?? 0),
            reason: "",
          },
        ])));
        setError("");
      })
      .catch((requestError: unknown) => {
        if (active) setError(getInventoryError(requestError));
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [branchId, materials]);

  const systemStockByMaterial = useMemo(
    () => new Map(balances.map((balance) => [balance.rawMaterialId, balance.currentStock])),
    [balances],
  );
  const variances = materials.reduce((count, material) => {
    const input = counts[material.id];
    if (!input || input.physicalStock === "") return count;
    const systemStock = systemStockByMaterial.get(material.id) ?? 0;
    return count + (Number(input.physicalStock) !== systemStock ? 1 : 0);
  }, 0);

  function updateCount(rawMaterialId: string, patch: Partial<CountInput>) {
    setCounts((current) => ({
      ...current,
      [rawMaterialId]: { ...current[rawMaterialId], ...patch },
    }));
  }

  async function submitOpname(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError("");
    setNotice("");
    if (!branchId) {
      setError("Pilih cabang untuk melakukan stok opname.");
      return;
    }
    if (variances > 0 && materials.some((material) => {
      const input = counts[material.id];
      return input
        && Number(input.physicalStock) !== (systemStockByMaterial.get(material.id) ?? 0)
        && !input.reason.trim();
    })) {
      setError("Isi alasan untuk setiap bahan yang memiliki selisih.");
      return;
    }

    setSaving(true);
    try {
      const { data } = await api.post<StockOpname>("/stock-opnames", {
        branchId,
        opnameDate: new Date(opnameDate).toISOString(),
        notes: notes.trim() || null,
        items: materials.map((material) => ({
          rawMaterialId: material.id,
          physicalStock: Number(counts[material.id]?.physicalStock ?? 0),
          reason: counts[material.id]?.reason.trim() || null,
        })),
      });
      setHistory((current) => [data, ...current]);
      setBalances((current) => {
        const knownMaterialIds = new Set(current.map((stock) => stock.rawMaterialId));
        const updated = current.map((stock) => {
          const count = counts[stock.rawMaterialId];
          return count ? { ...stock, currentStock: Number(count.physicalStock) } : stock;
        });
        const newlyStocked = materials
          .filter((material) => !knownMaterialIds.has(material.id))
          .map((material) => ({
            rawMaterialId: material.id,
            currentStock: Number(counts[material.id]?.physicalStock ?? 0),
          }));
        return [...updated, ...newlyStocked];
      });
      setNotice("Stok opname tersimpan dan saldo stok telah disesuaikan.");
      setNotes("");
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setSaving(false);
    }
  }

  return (
    <section>
      <PageHeader
        title="Stok Opname"
        description="Masukkan hitungan fisik untuk setiap bahan. Selisih dihitung terhadap saldo sistem dan wajib disertai alasan."
      />
      {(optionsError || error) && <Notice error>{optionsError || error}</Notice>}
      {notice && <Notice>{notice}</Notice>}
      {!canViewAll && !user.branchId && <Notice error>Akun Manajer belum ditetapkan ke cabang.</Notice>}

      <form onSubmit={(event) => void submitOpname(event)} className="mt-6 rounded-xl border border-stone-200 bg-white p-5 sm:p-6">
        <div className="grid gap-4 sm:grid-cols-3">
          <BranchSelect
            branches={branches}
            value={branchId}
            onChange={(value) => {
              setBranchId(value);
              setLoading(Boolean(value));
            }}
            disabled={!canViewAll}
          />
          <label className="block text-sm font-medium text-stone-700">
            Tanggal opname
            <input required type="date" value={opnameDate} onChange={(event) => setOpnameDate(event.target.value)} className={inputClass} />
          </label>
          <label className="block text-sm font-medium text-stone-700">
            Catatan umum
            <input value={notes} onChange={(event) => setNotes(event.target.value)} maxLength={1000} className={inputClass} placeholder="Opsional" />
          </label>
        </div>

        <div className="mt-6 flex flex-col gap-1 sm:flex-row sm:items-end sm:justify-between">
          <div>
            <h2 className="font-semibold">Hitung fisik bahan baku</h2>
            <p className="mt-1 text-xs text-stone-500">Selisih terhitung: {variances} bahan</p>
          </div>
          <span className="text-xs text-stone-500">Nilai dalam satuan dasar bahan</span>
        </div>
        <div className="mt-3 overflow-x-auto rounded-lg border border-stone-200">
          <table className="w-full min-w-[760px] text-left text-sm">
            <thead className="bg-stone-50 text-xs uppercase tracking-wide text-stone-500">
              <tr>
                <th className="px-4 py-3 font-semibold">Bahan</th>
                <th className="px-4 py-3 font-semibold">Stok sistem</th>
                <th className="px-4 py-3 font-semibold">Stok fisik</th>
                <th className="px-4 py-3 font-semibold">Selisih</th>
                <th className="px-4 py-3 font-semibold">Alasan selisih</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-stone-100">
              {materials.map((material) => {
                const systemStock = systemStockByMaterial.get(material.id) ?? 0;
                const input = counts[material.id];
                const difference = input?.physicalStock === "" || !input
                  ? 0
                  : Number(input.physicalStock) - systemStock;
                return (
                  <tr key={material.id}>
                    <td className="px-4 py-3 font-medium">{material.name} <span className="text-xs font-normal text-stone-500">({material.unitName})</span></td>
                    <td className="px-4 py-3">{formatQuantity(systemStock)}</td>
                    <td className="px-4 py-3">
                      <input
                        required
                        type="number"
                        min="0"
                        step="0.001"
                        value={input?.physicalStock ?? ""}
                        onChange={(event) => updateCount(material.id, { physicalStock: event.target.value })}
                        className="w-32 rounded-lg border border-stone-300 px-3 py-2"
                      />
                    </td>
                    <td className={`px-4 py-3 font-semibold ${difference < 0 ? "text-red-700" : difference > 0 ? "text-green-700" : "text-stone-500"}`}>
                      {difference > 0 ? "+" : ""}{formatQuantity(difference)} {material.unitName}
                    </td>
                    <td className="px-4 py-3">
                      <input
                        value={input?.reason ?? ""}
                        onChange={(event) => updateCount(material.id, { reason: event.target.value })}
                        required={difference !== 0}
                        maxLength={500}
                        placeholder={difference !== 0 ? "Wajib diisi" : "Opsional"}
                        className="w-full min-w-48 rounded-lg border border-stone-300 px-3 py-2"
                      />
                    </td>
                  </tr>
                );
              })}
              {materials.length === 0 && (
                <tr><td colSpan={5} className="px-4 py-10 text-center text-stone-500">{optionsLoading ? "Memuat bahan baku..." : "Belum ada data bahan baku."}</td></tr>
              )}
            </tbody>
          </table>
        </div>
        <div className="mt-5 flex justify-end">
          <button type="submit" disabled={saving || loading || optionsLoading || materials.length === 0} className={primaryButtonClass}>
            {saving ? "Menyimpan opname..." : "Simpan stok opname"}
          </button>
        </div>
      </form>

      <section className="mt-8">
        <h2 className="text-lg font-bold">Riwayat stok opname</h2>
        <div className="mt-3 space-y-3">
          {history.map((opname) => (
            <details key={opname.id} className="rounded-xl border border-stone-200 bg-white p-4">
              <summary className="cursor-pointer text-sm font-semibold">
                {formatDate(opname.opnameDate)} · {opname.branchName} · {opname.items.length} bahan
              </summary>
              <p className="mt-2 text-xs text-stone-500">Dicatat oleh {opname.userName}</p>
              <div className="mt-3 space-y-2">
                {opname.items.map((item) => (
                  <div key={item.id} className="flex flex-wrap justify-between gap-2 border-t border-stone-100 pt-2 text-sm">
                    <span>{item.rawMaterialName} · {formatQuantity(item.systemStock)} → {formatQuantity(item.physicalStock)} {item.unitName}</span>
                    <span className={item.difference === 0 ? "text-stone-500" : "font-medium text-orange-800"}>
                      {item.difference > 0 ? "+" : ""}{formatQuantity(item.difference)} ({item.reason})
                    </span>
                  </div>
                ))}
              </div>
            </details>
          ))}
          {!loading && history.length === 0 && <p className="rounded-xl border border-stone-200 bg-white px-5 py-8 text-center text-sm text-stone-500">Belum ada stok opname di cabang ini.</p>}
        </div>
      </section>
    </section>
  );
}
