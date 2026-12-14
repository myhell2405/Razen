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
  rawMaterialName: string;
  unitName: string;
  currentStock: number;
}

interface StockMovement {
  id: string;
  rawMaterialName: string;
  unitName: string;
  movementType: string;
  quantity: number;
  notes: string | null;
  createdAt: string;
}

export default function WastePage() {
  const { user } = useSession();
  const { branches, materials, loading: optionsLoading, error: optionsError } = useInventoryOptions();
  const canViewAll = user.role === "Owner";
  const [branchId, setBranchId] = useBranchSelection(user);
  const [rawMaterialId, setRawMaterialId] = useState("");
  const [movementType, setMovementType] = useState("WASTE_SPOILAGE");
  const [quantity, setQuantity] = useState("");
  const [reason, setReason] = useState("");
  const [balances, setBalances] = useState<StockBalance[]>([]);
  const [movements, setMovements] = useState<StockMovement[]>([]);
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
      api.get<StockMovement[]>("/stocks/movements", { params: { branchId } }),
    ])
      .then(([stockResponse, movementResponse]) => {
        if (active) {
          setBalances(stockResponse.data);
          setMovements(movementResponse.data.filter((movement) =>
            movement.movementType === "WASTE_SPOILAGE" || movement.movementType === "STAFF_MEAL",
          ));
          setError("");
        }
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
  }, [branchId]);

  const selectedMaterial = materials.find((material) => material.id === rawMaterialId);
  const selectedStock = useMemo(
    () => balances.find((stock) => stock.rawMaterialId === rawMaterialId)?.currentStock ?? 0,
    [balances, rawMaterialId],
  );

  async function submitAdjustment(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError("");
    setNotice("");
    setSaving(true);
    try {
      await api.post("/stocks/adjustments", {
        branchId,
        rawMaterialId,
        movementType,
        quantity: Number(quantity),
        reason: reason.trim(),
      });
      setNotice("Penyesuaian stok berhasil dicatat.");
      setQuantity("");
      setReason("");
      const [stockResponse, movementResponse] = await Promise.all([
        api.get<StockBalance[]>("/stocks", { params: { branchId } }),
        api.get<StockMovement[]>("/stocks/movements", { params: { branchId } }),
      ]);
      setBalances(stockResponse.data);
      setMovements(movementResponse.data.filter((movement) =>
        movement.movementType === "WASTE_SPOILAGE" || movement.movementType === "STAFF_MEAL",
      ));
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setSaving(false);
    }
  }

  return (
    <section>
      <PageHeader
        title="Catat Bahan Rusak atau Terpakai"
        description="Catat bahan yang rusak, kedaluwarsa, tersisa, atau dipakai karyawan. Tulis alasannya. Jumlah yang dicatat tidak boleh lebih banyak dari stok tersedia."
      />
      {(optionsError || error) && <Notice error>{optionsError || error}</Notice>}
      {notice && <Notice>{notice}</Notice>}
      {!canViewAll && !user.branchId && <Notice error>Akun Manajer belum ditetapkan ke cabang.</Notice>}

      <form onSubmit={(event) => void submitAdjustment(event)} className="mt-6 rounded-xl border border-stone-200 bg-white p-5 sm:p-6">
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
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
            Jenis kejadian
            <select required value={movementType} onChange={(event) => setMovementType(event.target.value)} className={inputClass}>
              <option value="WASTE_SPOILAGE">Rusak / kedaluwarsa / sisa tidak terjual</option>
              <option value="STAFF_MEAL">Konsumsi karyawan</option>
            </select>
          </label>
          <label className="block text-sm font-medium text-stone-700">
            Nama bahan
            <select required value={rawMaterialId} onChange={(event) => setRawMaterialId(event.target.value)} className={inputClass}>
              <option value="">Pilih bahan</option>
              {materials.map((material) => (
                <option key={material.id} value={material.id}>{material.name} ({material.unitName})</option>
              ))}
            </select>
          </label>
          <label className="block text-sm font-medium text-stone-700">
            Jumlah {selectedMaterial && `(${selectedMaterial.unitName})`}
            <input required type="number" min="0.001" step="0.001" value={quantity} onChange={(event) => setQuantity(event.target.value)} className={inputClass} />
          </label>
        </div>
        <div className="mt-4 flex flex-col gap-3 sm:flex-row sm:items-end">
          <label className="block flex-1 text-sm font-medium text-stone-700">
            Alasan
            <textarea required value={reason} onChange={(event) => setReason(event.target.value)} maxLength={500} rows={2} className={inputClass} placeholder="Contoh: bahan kedaluwarsa saat pemeriksaan" />
          </label>
          {selectedMaterial && (
            <p className="pb-2 text-sm text-stone-500">
              Stok tersedia: <strong className="text-stone-800">{formatQuantity(selectedStock)} {selectedMaterial.unitName}</strong>
            </p>
          )}
          <button type="submit" disabled={saving || optionsLoading || !branchId} className={primaryButtonClass}>
            {saving ? "Mencatat..." : "Catat pengurangan"}
          </button>
        </div>
      </form>

      <section className="mt-8">
        <h2 className="text-lg font-bold">Riwayat barang rusak / konsumsi</h2>
        <div className="mt-3 overflow-hidden rounded-xl border border-stone-200 bg-white">
          {loading ? (
            <p className="px-5 py-10 text-center text-sm text-stone-500">Memuat riwayat penyesuaian...</p>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[620px] text-left text-sm">
                <thead className="bg-stone-50 text-xs uppercase tracking-wide text-stone-500">
                  <tr>
                    <th className="px-4 py-3 font-semibold">Waktu</th>
                    <th className="px-4 py-3 font-semibold">Bahan</th>
                    <th className="px-4 py-3 font-semibold">Kategori</th>
                    <th className="px-4 py-3 font-semibold">Jumlah</th>
                    <th className="px-4 py-3 font-semibold">Alasan</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-stone-100">
                  {movements.length === 0 ? (
                    <tr><td colSpan={5} className="px-4 py-10 text-center text-stone-500">Belum ada penyesuaian di cabang ini.</td></tr>
                  ) : movements.map((movement) => (
                    <tr key={movement.id}>
                      <td className="whitespace-nowrap px-4 py-3">{formatDate(movement.createdAt)}</td>
                      <td className="px-4 py-3 font-medium">{movement.rawMaterialName}</td>
                      <td className="px-4 py-3">{movement.movementType === "STAFF_MEAL" ? "Konsumsi karyawan" : "Rusak / sisa"}</td>
                      <td className="px-4 py-3 text-red-700">{formatQuantity(Math.abs(movement.quantity))} {movement.unitName}</td>
                      <td className="px-4 py-3">{movement.notes ?? "—"}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </section>
    </section>
  );
}
