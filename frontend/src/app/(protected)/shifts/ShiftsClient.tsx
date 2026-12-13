"use client";

import { useCallback, useEffect, useState, type FormEvent } from "react";
import { useSession } from "@/app/(protected)/layout";
import {
  BranchSelect,
  Notice,
  PageHeader,
  formatCurrency,
  formatDate,
  getInventoryError,
  primaryButtonClass,
} from "@/components/InventoryCommon";
import {
  operationInputClass,
  useOperationalBranches,
} from "@/components/OperationsCommon";
import api, { markApiErrorHandled } from "@/lib/api";

type ShiftStatus = "OPEN" | "CLOSED";

interface DailyShift {
  id: string;
  branchId: string;
  branchName: string;
  openedByUserName: string;
  closedByUserName: string | null;
  openedAt: string;
  closedAt: string | null;
  openingCash: number;
  cashSales: number;
  cashExpenses: number;
  cashPurchases: number;
  expectedCash: number;
  actualCash: number;
  cashDifference: number;
  status: ShiftStatus;
  notes: string | null;
}

function isNotFound(error: unknown): boolean {
  return typeof error === "object"
    && error !== null
    && "response" in error
    && typeof error.response === "object"
    && error.response !== null
    && "status" in error.response
    && error.response.status === 404;
}

export default function ShiftsPage() {
  const { user } = useSession();
  const canViewAll = user.role === "Owner";
  const { branches, error: branchesError } = useOperationalBranches(canViewAll);
  const [branchId, setBranchId] = useState(user.branchId ?? "");
  const [current, setCurrent] = useState<DailyShift | null>(null);
  const [shiftForBranch, setShiftForBranch] = useState("");
  const [history, setHistory] = useState<DailyShift[]>([]);
  const [openingCash, setOpeningCash] = useState("0");
  const [actualCash, setActualCash] = useState("");
  const [notes, setNotes] = useState("");
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  const loadShifts = useCallback(async () => {
    const params = branchId ? { branchId } : undefined;
    const historyResponse = await api.get<DailyShift[]>("/shifts", { params });
    let activeShift: DailyShift | null = null;
    if (branchId) {
      try {
        const currentResponse = await api.get<DailyShift>("/shifts/current", { params: { branchId } });
        activeShift = currentResponse.data;
      } catch (requestError: unknown) {
        if (!isNotFound(requestError)) throw requestError;
        markApiErrorHandled(requestError);
      }
    }
    return { history: historyResponse.data, current: activeShift, branchId };
  }, [branchId]);

  const refreshShifts = useCallback(async () => {
    setError("");
    try {
      const result = await loadShifts();
      setHistory(result.history);
      setCurrent(result.current);
      setShiftForBranch(result.branchId);
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setLoading(false);
    }
  }, [loadShifts]);

  useEffect(() => {
    let active = true;
    loadShifts()
      .then((result) => {
        if (active) {
          setHistory(result.history);
          setCurrent(result.current);
          setShiftForBranch(result.branchId);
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
  }, [loadShifts]);

  async function submitOpen(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setSaving(true);
    setLoading(true);
    setError("");
    setNotice("");
    try {
      const { data } = await api.post<DailyShift>("/shifts/open", {
        branchId,
        openingCash: Number(openingCash),
        notes: notes.trim() || null,
      });
      setCurrent(data);
      setNotice("Shift kasir berhasil dibuka.");
      setNotes("");
      await refreshShifts();
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setSaving(false);
    }
  }

  async function submitClose(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const activeCurrent = shiftForBranch === branchId ? current : null;
    if (!activeCurrent) return;
    setSaving(true);
    setLoading(true);
    setError("");
    setNotice("");
    try {
      const { data } = await api.post<DailyShift>(`/shifts/${activeCurrent.id}/close`, {
        actualCash: Number(actualCash),
        notes: notes.trim() || null,
      });
      setCurrent(data);
      setNotice(`Shift ditutup. Selisih kas: ${formatCurrency(data.cashDifference)}.`);
      setNotes("");
      await refreshShifts();
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setSaving(false);
    }
  }

  const activeCurrent = shiftForBranch === branchId ? current : null;
  const shiftsLoading = loading || (Boolean(branchId) && shiftForBranch !== branchId);

  return (
    <section>
      <PageHeader
        title="Shift Kasir"
        description="Buka dan tutup sesi kasir, lalu cocokkan uang fisik dengan penjualan tunai, pengeluaran, dan pembelian tunai."
      >
        {canViewAll && (
          <div className="w-full sm:w-64">
            <BranchSelect branches={branches} value={branchId} onChange={setBranchId} />
          </div>
        )}
      </PageHeader>
      {(branchesError || error) && <Notice error>{branchesError || error}</Notice>}
      {notice && <Notice>{notice}</Notice>}
      {!canViewAll && !user.branchId && <Notice error>Akun Anda belum ditetapkan ke cabang.</Notice>}
      {!branchId && canViewAll && <Notice>Pilih cabang untuk mengelola shift kasirnya.</Notice>}

      {branchId && !shiftsLoading && !activeCurrent && (
        <form onSubmit={(event) => void submitOpen(event)} className="mt-6 max-w-2xl rounded-xl border border-stone-200 bg-white p-5">
          <h2 className="text-lg font-semibold">Buka shift baru</h2>
          <p className="mt-1 text-sm text-stone-500">Masukkan uang kas awal sebelum mulai menerima transaksi POS.</p>
          <div className="mt-5 grid gap-4 sm:grid-cols-2">
            <label className="text-sm font-medium text-stone-700">
              Kas awal (Rp)
              <input required min="0" step="0.01" type="number" value={openingCash} onChange={(event) => setOpeningCash(event.target.value)} className={operationInputClass} />
            </label>
            <label className="text-sm font-medium text-stone-700">
              Catatan (opsional)
              <input maxLength={1000} value={notes} onChange={(event) => setNotes(event.target.value)} className={operationInputClass} />
            </label>
          </div>
          <button type="submit" disabled={saving} className={`${primaryButtonClass} mt-5`}>
            {saving ? "Membuka shift..." : "Buka shift"}
          </button>
        </form>
      )}
      {activeCurrent?.status === "OPEN" && (
        <div className="mt-6 grid gap-5 lg:grid-cols-[1fr_360px]">
          <div className="rounded-xl border border-stone-200 bg-white p-5">
            <div className="flex flex-wrap items-start justify-between gap-3">
              <div>
                <h2 className="text-lg font-semibold">Shift sedang berjalan</h2>
                <p className="mt-1 text-sm text-stone-500">{activeCurrent.branchName} · dibuka {formatDate(activeCurrent.openedAt)}</p>
              </div>
              <span className="rounded-full bg-green-100 px-3 py-1 text-xs font-semibold text-green-800">OPEN</span>
            </div>
            <div className="mt-5 grid gap-3 sm:grid-cols-2">
              <Summary label="Kas awal" value={activeCurrent.openingCash} />
              <Summary label="Penjualan tunai" value={activeCurrent.cashSales} />
              <Summary label="Pengeluaran shift" value={activeCurrent.cashExpenses} />
              <Summary label="Pembelian tunai" value={activeCurrent.cashPurchases} />
              <Summary label="Kas yang diharapkan" value={activeCurrent.expectedCash} emphasis />
            </div>
          </div>
          <form onSubmit={(event) => void submitClose(event)} className="rounded-xl border border-stone-200 bg-white p-5">
              <h2 className="text-lg font-semibold">Tutup & rekonsiliasi</h2>
              <label className="mt-4 block text-sm font-medium text-stone-700">
                Kas fisik aktual (Rp)
                <input required min="0" step="0.01" type="number" value={actualCash} onChange={(event) => setActualCash(event.target.value)} className={operationInputClass} />
              </label>
              <label className="mt-4 block text-sm font-medium text-stone-700">
                Catatan penutupan
                <textarea rows={3} maxLength={1000} value={notes} onChange={(event) => setNotes(event.target.value)} className={operationInputClass} />
              </label>
              <p className="mt-3 text-sm text-stone-600">Perkiraan selisih: <strong>{actualCash ? formatCurrency(Number(actualCash) - activeCurrent.expectedCash) : "—"}</strong></p>
              <button type="submit" disabled={saving || !actualCash} className={`${primaryButtonClass} mt-4 w-full`}>
                {saving ? "Menutup shift..." : "Tutup shift"}
              </button>
          </form>
        </div>
      )}

      <section className="mt-8">
        <h2 className="text-lg font-semibold">Riwayat shift</h2>
        <div className="mt-3 overflow-hidden rounded-xl border border-stone-200 bg-white">
          {shiftsLoading ? <p className="px-5 py-10 text-center text-sm text-stone-500">Memuat shift...</p> : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[780px] text-left text-sm">
                <thead className="bg-stone-50 text-xs uppercase text-stone-500">
                  <tr>{canViewAll && <th className="px-4 py-3">Cabang</th>}<th className="px-4 py-3">Dibuka</th><th className="px-4 py-3">Kasir</th><th className="px-4 py-3">Kas diharapkan</th><th className="px-4 py-3">Kas aktual</th><th className="px-4 py-3">Selisih</th><th className="px-4 py-3">Status</th></tr>
                </thead>
                <tbody className="divide-y divide-stone-100">
                  {history.length === 0 ? <tr><td colSpan={canViewAll ? 7 : 6} className="px-4 py-10 text-center text-stone-500">Belum ada riwayat shift.</td></tr> : history.map((shift) => (
                    <tr key={shift.id}>
                      {canViewAll && <td className="px-4 py-3">{shift.branchName}</td>}
                      <td className="whitespace-nowrap px-4 py-3">{formatDate(shift.openedAt)}</td>
                      <td className="px-4 py-3">{shift.openedByUserName}</td>
                      <td className="px-4 py-3">{formatCurrency(shift.expectedCash)}</td>
                      <td className="px-4 py-3">{shift.status === "CLOSED" ? formatCurrency(shift.actualCash) : "—"}</td>
                      <td className={`px-4 py-3 ${shift.cashDifference === 0 ? "" : "font-semibold text-red-700"}`}>{shift.status === "CLOSED" ? formatCurrency(shift.cashDifference) : "—"}</td>
                      <td className="px-4 py-3">{shift.status}</td>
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

function Summary({ label, value, emphasis = false }: { label: string; value: number; emphasis?: boolean }) {
  return (
    <div className={`rounded-lg p-4 ${emphasis ? "bg-orange-50" : "bg-stone-50"}`}>
      <p className="text-sm text-stone-500">{label}</p>
      <p className={`mt-1 font-semibold ${emphasis ? "text-orange-900" : "text-stone-900"}`}>{formatCurrency(value)}</p>
    </div>
  );
}
