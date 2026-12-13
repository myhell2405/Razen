"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { useSession } from "@/app/(protected)/layout";
import {
  BranchSelect,
  Notice,
  PageHeader,
  formatCurrency,
  formatDate,
  formatQuantity,
  getInventoryError,
  inputClass,
  primaryButtonClass,
  useInventoryOptions,
} from "@/components/InventoryCommon";
import api from "@/lib/api";
import { useBranchSelection } from "@/components/OperationsCommon";

interface PurchaseLine {
  id: string;
  rawMaterialId: string;
  rawMaterialName: string;
  unitName: string;
  quantity: number;
  unitPrice: number;
  subtotal: number;
}

interface Purchase {
  id: string;
  branchId: string;
  branchName: string;
  userName: string;
  supplierName: string | null;
  purchaseDate: string;
  paymentMethod: string;
  totalAmount: number;
  receiptImageUrl: string | null;
  notes: string | null;
  items: PurchaseLine[];
}

interface PurchaseFormRow {
  key: number;
  rawMaterialId: string;
  quantity: string;
  unitPrice: string;
}

function localDateTimeValue(): string {
  const now = new Date();
  return new Date(now.getTime() - now.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
}

export default function PurchasesPage() {
  const { user } = useSession();
  const { branches, materials, loading: optionsLoading, error: optionsError } = useInventoryOptions();
  const canViewAll = user.role === "Owner";
  const rowKey = useRef(1);
  const [branchId, setBranchId] = useBranchSelection(user);
  const [supplierName, setSupplierName] = useState("");
  const [purchaseDate, setPurchaseDate] = useState(localDateTimeValue);
  const [paymentMethod, setPaymentMethod] = useState("CASH");
  const [notes, setNotes] = useState("");
  const [receipt, setReceipt] = useState<File | null>(null);
  const [rows, setRows] = useState<PurchaseFormRow[]>([
    { key: 1, rawMaterialId: "", quantity: "", unitPrice: "" },
  ]);
  const [purchases, setPurchases] = useState<Purchase[]>([]);
  const [listLoading, setListLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  useEffect(() => {
    let active = true;
    const params = branchId ? { branchId } : undefined;
    api.get<Purchase[]>("/purchases", { params })
      .then(({ data }) => {
        if (active) {
          setPurchases(data);
          setError("");
        }
      })
      .catch((requestError: unknown) => {
        if (active) setError(getInventoryError(requestError));
      })
      .finally(() => {
        if (active) setListLoading(false);
      });
    return () => {
      active = false;
    };
  }, [branchId]);

  function updateRow(key: number, patch: Partial<PurchaseFormRow>) {
    setRows((current) => current.map((row) => row.key === key ? { ...row, ...patch } : row));
  }

  function addRow() {
    rowKey.current += 1;
    setRows((current) => [
      ...current,
      { key: rowKey.current, rawMaterialId: "", quantity: "", unitPrice: "" },
    ]);
  }

  async function submitPurchase(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError("");
    setNotice("");
    if (!branchId) {
      setError("Pilih cabang untuk transaksi pembelian.");
      return;
    }

    setSaving(true);
    try {
      const request = {
        branchId,
        supplierName: supplierName.trim() || null,
        purchaseDate: new Date(purchaseDate).toISOString(),
        paymentMethod,
        notes: notes.trim() || null,
        items: rows.map((row) => {
          const material = materials.find((item) => item.id === row.rawMaterialId);
          if (!material) throw new Error("Pilih bahan baku untuk setiap baris pembelian.");
          return {
            rawMaterialId: material.id,
            unitId: material.unitId,
            quantity: Number(row.quantity),
            unitPrice: Number(row.unitPrice),
          };
        }),
      };
      const formData = new FormData();
      formData.append("request", JSON.stringify(request));
      if (receipt) formData.append("receipt", receipt);
      const { data } = await api.post<Purchase>("/purchases", formData);
      setPurchases((current) => [data, ...current]);
      setSupplierName("");
      setNotes("");
      setReceipt(null);
      setRows([{ key: ++rowKey.current, rawMaterialId: "", quantity: "", unitPrice: "" }]);
      setNotice("Pembelian berhasil dicatat dan saldo stok telah diperbarui.");
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setSaving(false);
    }
  }

  return (
    <section>
      <PageHeader
        title="Pembelian Bahan Baku"
        description="Catat pembelian multi-item. Stok cabang dan biaya rata-rata tertimbang akan diperbarui dalam satu transaksi."
      >
        {canViewAll && (
          <div className="w-full sm:w-64">
            <BranchSelect branches={branches} value={branchId} onChange={setBranchId} allowAll />
          </div>
        )}
      </PageHeader>

      {(optionsError || error) && <Notice error>{optionsError || error}</Notice>}
      {notice && <Notice>{notice}</Notice>}
      {!canViewAll && !user.branchId && <Notice error>Akun Manajer belum ditetapkan ke cabang.</Notice>}

      <form onSubmit={(event) => void submitPurchase(event)} className="mt-6 rounded-xl border border-stone-200 bg-white p-5 sm:p-6">
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {!canViewAll && (
            <div className="sm:col-span-2">
              <BranchSelect branches={branches} value={branchId} onChange={setBranchId} disabled />
            </div>
          )}
          {canViewAll && !branchId && (
            <div className="sm:col-span-2">
              <BranchSelect branches={branches} value={branchId} onChange={setBranchId} />
            </div>
          )}
          <label className="block text-sm font-medium text-stone-700">
            Tanggal pembelian
            <input required type="datetime-local" value={purchaseDate} onChange={(event) => setPurchaseDate(event.target.value)} className={inputClass} />
          </label>
          <label className="block text-sm font-medium text-stone-700">
            Metode pembayaran
            <select required value={paymentMethod} onChange={(event) => setPaymentMethod(event.target.value)} className={inputClass}>
              <option value="CASH">Tunai (CASH)</option>
              <option value="TRANSFER">Transfer</option>
              <option value="QRIS">QRIS</option>
            </select>
          </label>
          <label className="block text-sm font-medium text-stone-700">
            Pemasok (opsional)
            <input value={supplierName} onChange={(event) => setSupplierName(event.target.value)} maxLength={200} className={inputClass} placeholder="Nama pemasok" />
          </label>
        </div>

        <div className="mt-6 flex items-center justify-between">
          <h2 className="font-semibold">Rincian bahan</h2>
          <button type="button" onClick={addRow} className="rounded-lg border border-orange-700 px-3 py-2 text-sm font-semibold text-orange-800 hover:bg-orange-50">
            + Tambah bahan
          </button>
        </div>
        <div className="mt-3 space-y-3">
          {rows.map((row) => {
            const selectedMaterial = materials.find((material) => material.id === row.rawMaterialId);
            return (
              <div key={row.key} className="grid gap-3 rounded-lg border border-stone-100 bg-stone-50 p-3 sm:grid-cols-2 lg:grid-cols-[minmax(0,2fr)_1fr_1fr_auto] lg:items-end">
                <label className="block text-sm font-medium text-stone-700">
                  Bahan baku
                  <select
                    required
                    value={row.rawMaterialId}
                    onChange={(event) => updateRow(row.key, { rawMaterialId: event.target.value })}
                    className={inputClass}
                  >
                    <option value="">Pilih bahan baku</option>
                    {materials.map((material) => (
                      <option key={material.id} value={material.id}>{material.name} ({material.unitName})</option>
                    ))}
                  </select>
                </label>
                <label className="block text-sm font-medium text-stone-700">
                  Jumlah {selectedMaterial && <span className="font-normal text-stone-500">({selectedMaterial.unitName})</span>}
                  <input required type="number" min="0.001" step="0.001" value={row.quantity} onChange={(event) => updateRow(row.key, { quantity: event.target.value })} className={inputClass} />
                </label>
                <label className="block text-sm font-medium text-stone-700">
                  Harga per unit (Rp)
                  <input required type="number" min="0" step="0.01" value={row.unitPrice} onChange={(event) => updateRow(row.key, { unitPrice: event.target.value })} className={inputClass} />
                </label>
                <button
                  type="button"
                  disabled={rows.length === 1}
                  onClick={() => setRows((current) => current.filter((item) => item.key !== row.key))}
                  className="rounded-lg px-3 py-2.5 text-sm font-medium text-red-700 hover:bg-red-50 disabled:opacity-40"
                >
                  Hapus
                </button>
              </div>
            );
          })}
        </div>

        <div className="mt-5 grid gap-4 sm:grid-cols-2">
          <label className="block text-sm font-medium text-stone-700">
            Bukti nota (JPEG/PNG/WebP, maks. 5 MB)
            <input
              type="file"
              accept="image/jpeg,image/png,image/webp"
              onChange={(event) => setReceipt(event.target.files?.[0] ?? null)}
              className="mt-1.5 block w-full text-sm text-stone-600 file:mr-3 file:rounded-lg file:border-0 file:bg-orange-50 file:px-3 file:py-2 file:font-semibold file:text-orange-800"
            />
          </label>
          <label className="block text-sm font-medium text-stone-700">
            Catatan
            <textarea value={notes} onChange={(event) => setNotes(event.target.value)} maxLength={1000} rows={2} className={inputClass} />
          </label>
        </div>
        <div className="mt-5 flex justify-end">
          <button type="submit" disabled={saving || optionsLoading || (!canViewAll && !user.branchId)} className={primaryButtonClass}>
            {saving ? "Menyimpan pembelian..." : "Simpan pembelian"}
          </button>
        </div>
      </form>

      <div className="mt-8">
        <h2 className="text-lg font-bold">Riwayat pembelian</h2>
        <div className="mt-3 overflow-hidden rounded-xl border border-stone-200 bg-white">
          {listLoading ? (
            <p className="px-5 py-10 text-center text-sm text-stone-500">Memuat riwayat pembelian...</p>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[850px] text-left text-sm">
                <thead className="bg-stone-50 text-xs uppercase tracking-wide text-stone-500">
                  <tr>
                    <th className="px-4 py-3 font-semibold">Tanggal</th>
                    {canViewAll && <th className="px-4 py-3 font-semibold">Cabang</th>}
                    <th className="px-4 py-3 font-semibold">Pemasok</th>
                    <th className="px-4 py-3 font-semibold">Item</th>
                    <th className="px-4 py-3 font-semibold">Pembayaran</th>
                    <th className="px-4 py-3 font-semibold">Total</th>
                    <th className="px-4 py-3 font-semibold">Bukti</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-stone-100">
                  {purchases.length === 0 ? (
                    <tr><td colSpan={canViewAll ? 7 : 6} className="px-4 py-10 text-center text-stone-500">Belum ada transaksi pembelian.</td></tr>
                  ) : purchases.map((purchase) => (
                    <tr key={purchase.id}>
                      <td className="whitespace-nowrap px-4 py-3">{formatDate(purchase.purchaseDate)}</td>
                      {canViewAll && <td className="px-4 py-3">{purchase.branchName}</td>}
                      <td className="px-4 py-3">{purchase.supplierName ?? "—"}</td>
                      <td className="px-4 py-3">
                        {purchase.items.map((item) => (
                          <div key={item.id}>{item.rawMaterialName}: {formatQuantity(item.quantity)} {item.unitName}</div>
                        ))}
                      </td>
                      <td className="px-4 py-3">{purchase.paymentMethod}</td>
                      <td className="whitespace-nowrap px-4 py-3 font-semibold">{formatCurrency(purchase.totalAmount)}</td>
                      <td className="px-4 py-3">
                        {purchase.receiptImageUrl ? (
                          <a href={`${process.env.NEXT_PUBLIC_API_URL?.replace(/\/api\/v1\/?$/, "")}${purchase.receiptImageUrl}`} target="_blank" rel="noreferrer" className="font-medium text-orange-800 hover:underline">
                            Lihat nota
                          </a>
                        ) : "—"}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </div>
    </section>
  );
}
