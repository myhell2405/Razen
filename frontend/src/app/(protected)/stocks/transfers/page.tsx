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

interface StockBalance {
  rawMaterialId: string;
  currentStock: number;
}

interface StockTransfer {
  id: string;
  fromBranchId: string;
  fromBranchName: string;
  toBranchId: string;
  toBranchName: string;
  rawMaterialId: string;
  rawMaterialName: string;
  unitName: string;
  quantity: number;
  status: "PENDING" | "RECEIVED" | "REJECTED";
  sentByUserName: string;
  receivedByUserName: string | null;
  transferDate: string;
  notes: string | null;
}

export default function StockTransfersPage() {
  const { user } = useSession();
  const { branches, materials, loading: optionsLoading, error: optionsError } = useInventoryOptions();
  const canViewAll = user.role === "Owner" || user.role === "Admin";
  const [filterBranchId, setFilterBranchId] = useState("");
  const [fromBranchId, setFromBranchId] = useState(user.branchId ?? "");
  const [toBranchId, setToBranchId] = useState("");
  const [rawMaterialId, setRawMaterialId] = useState("");
  const [quantity, setQuantity] = useState("");
  const [notes, setNotes] = useState("");
  const [balances, setBalances] = useState<StockBalance[]>([]);
  const [transfers, setTransfers] = useState<StockTransfer[]>([]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [receivingId, setReceivingId] = useState("");
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  useEffect(() => {
    let active = true;
    const params = filterBranchId ? { branchId: filterBranchId } : undefined;
    api.get<StockTransfer[]>("/stock-transfers", { params })
      .then(({ data }) => {
        if (active) {
          setTransfers(data);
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
  }, [filterBranchId]);

  useEffect(() => {
    let active = true;
    if (!fromBranchId) {
      return () => {
        active = false;
      };
    }
    api.get<StockBalance[]>("/stocks", { params: { branchId: fromBranchId } })
      .then(({ data }) => {
        if (active) setBalances(data);
      })
      .catch((requestError: unknown) => {
        if (active) setError(getInventoryError(requestError));
      });
    return () => {
      active = false;
    };
  }, [fromBranchId]);

  const selectedMaterial = materials.find((material) => material.id === rawMaterialId);
  const sourceStock = useMemo(
    () => balances.find((stock) => stock.rawMaterialId === rawMaterialId)?.currentStock ?? 0,
    [balances, rawMaterialId],
  );
  const destinationBranches = branches.filter((branch) => branch.id !== fromBranchId);

  async function submitTransfer(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError("");
    setNotice("");
    setSaving(true);
    try {
      const { data } = await api.post<StockTransfer>("/stock-transfers", {
        fromBranchId,
        toBranchId,
        rawMaterialId,
        quantity: Number(quantity),
        notes: notes.trim() || null,
      });
      setTransfers((current) => [data, ...current]);
      setBalances((current) => current.map((stock) =>
        stock.rawMaterialId === rawMaterialId
          ? { ...stock, currentStock: stock.currentStock - Number(quantity) }
          : stock,
      ));
      setFilterBranchId("");
      setQuantity("");
      setNotes("");
      setNotice("Transfer dibuat dengan status menunggu penerimaan; stok cabang asal telah dikurangi.");
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setSaving(false);
    }
  }

  async function receiveTransfer(transfer: StockTransfer) {
    setError("");
    setNotice("");
    setReceivingId(transfer.id);
    try {
      const { data } = await api.put<StockTransfer>(`/stock-transfers/${transfer.id}/receive`);
      setTransfers((current) => current.map((item) => item.id === transfer.id ? data : item));
      setNotice(`Penerimaan ${transfer.rawMaterialName} di ${transfer.toBranchName} telah dikonfirmasi.`);
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setReceivingId("");
    }
  }

  return (
    <section>
      <PageHeader
        title="Transfer Stok Antarcabang"
        description="Pengiriman mengurangi saldo cabang asal dan menunggu konfirmasi cabang tujuan sebelum stok tujuan bertambah."
      >
        {canViewAll && (
          <div className="w-full sm:w-64">
            <BranchSelect
              label="Filter cabang"
              branches={branches}
              value={filterBranchId}
              onChange={setFilterBranchId}
              allowAll
            />
          </div>
        )}
      </PageHeader>
      {(optionsError || error) && <Notice error>{optionsError || error}</Notice>}
      {notice && <Notice>{notice}</Notice>}
      {!canViewAll && !user.branchId && <Notice error>Akun Employee belum ditetapkan ke cabang.</Notice>}

      <form onSubmit={(event) => void submitTransfer(event)} className="mt-6 rounded-xl border border-stone-200 bg-white p-5 sm:p-6">
        <h2 className="font-semibold">Buat transfer baru</h2>
        <div className="mt-4 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <BranchSelect
            label="Cabang asal"
            branches={branches}
            value={fromBranchId}
            onChange={(value) => {
              setFromBranchId(value);
              if (!value) setBalances([]);
              if (value === toBranchId) setToBranchId("");
            }}
            disabled={!canViewAll}
          />
          <BranchSelect
            label="Cabang tujuan"
            branches={destinationBranches}
            value={toBranchId}
            onChange={setToBranchId}
          />
          <label className="block text-sm font-medium text-stone-700">
            Bahan baku
            <select required value={rawMaterialId} onChange={(event) => setRawMaterialId(event.target.value)} className={inputClass}>
              <option value="">Pilih bahan baku</option>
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
            Catatan
            <input value={notes} onChange={(event) => setNotes(event.target.value)} maxLength={1000} className={inputClass} />
          </label>
          {selectedMaterial && (
            <p className="pb-2 text-sm text-stone-500">
              Stok asal: <strong className="text-stone-800">{formatQuantity(sourceStock)} {selectedMaterial.unitName}</strong>
            </p>
          )}
          <button type="submit" disabled={saving || optionsLoading || !fromBranchId} className={primaryButtonClass}>
            {saving ? "Mengirim..." : "Kirim transfer"}
          </button>
        </div>
      </form>

      <section className="mt-8">
        <h2 className="text-lg font-bold">Daftar transfer</h2>
        <div className="mt-3 overflow-hidden rounded-xl border border-stone-200 bg-white">
          {loading ? (
            <p className="px-5 py-10 text-center text-sm text-stone-500">Memuat daftar transfer...</p>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[900px] text-left text-sm">
                <thead className="bg-stone-50 text-xs uppercase tracking-wide text-stone-500">
                  <tr>
                    <th className="px-4 py-3 font-semibold">Tanggal</th>
                    <th className="px-4 py-3 font-semibold">Asal → Tujuan</th>
                    <th className="px-4 py-3 font-semibold">Bahan</th>
                    <th className="px-4 py-3 font-semibold">Jumlah</th>
                    <th className="px-4 py-3 font-semibold">Status</th>
                    <th className="px-4 py-3 font-semibold">Pengirim</th>
                    <th className="px-4 py-3 font-semibold">Konfirmasi</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-stone-100">
                  {transfers.length === 0 ? (
                    <tr><td colSpan={7} className="px-4 py-10 text-center text-stone-500">Belum ada transfer untuk filter ini.</td></tr>
                  ) : transfers.map((transfer) => {
                    const canReceive = transfer.status === "PENDING"
                      && (canViewAll || transfer.toBranchId === user.branchId);
                    return (
                      <tr key={transfer.id}>
                        <td className="whitespace-nowrap px-4 py-3">{formatDate(transfer.transferDate)}</td>
                        <td className="px-4 py-3">{transfer.fromBranchName} <span className="text-stone-400">→</span> {transfer.toBranchName}</td>
                        <td className="px-4 py-3 font-medium">{transfer.rawMaterialName}</td>
                        <td className="px-4 py-3">{formatQuantity(transfer.quantity)} {transfer.unitName}</td>
                        <td className="px-4 py-3">
                          <span className={`rounded-full px-2.5 py-1 text-xs font-semibold ${transfer.status === "RECEIVED" ? "bg-green-100 text-green-800" : transfer.status === "PENDING" ? "bg-amber-100 text-amber-800" : "bg-red-100 text-red-800"}`}>
                            {transfer.status}
                          </span>
                        </td>
                        <td className="px-4 py-3">{transfer.sentByUserName}</td>
                        <td className="px-4 py-3">
                          {canReceive ? (
                            <button
                              type="button"
                              disabled={receivingId === transfer.id}
                              onClick={() => void receiveTransfer(transfer)}
                              className="rounded-lg border border-green-700 px-3 py-1.5 text-xs font-semibold text-green-800 hover:bg-green-50 disabled:opacity-50"
                            >
                              {receivingId === transfer.id ? "Memproses..." : "Konfirmasi terima"}
                            </button>
                          ) : transfer.receivedByUserName ?? "—"}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </section>
    </section>
  );
}
