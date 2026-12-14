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
} from "@/components/InventoryCommon";
import {
  getLocalDateInputValue,
  operationButtonClass,
  operationInputClass,
  secondaryButtonClass,
  useOperationalBranches,
} from "@/components/OperationsCommon";
import FinanceNavigation from "@/components/FinanceNavigation";
import api from "@/lib/api";

type ExpenseCategory = "GAS" | "LISTRIK" | "AIR" | "KEMASAN" | "TRANSPORT" | "LAINNYA";

interface Expense {
  id: string;
  branchId: string;
  branchName: string;
  dailyShiftId: string | null;
  userName: string;
  category: ExpenseCategory;
  description: string;
  amount: number;
  expenseDate: string;
  receiptImageUrl: string | null;
}

const categories: ExpenseCategory[] = ["GAS", "LISTRIK", "AIR", "KEMASAN", "TRANSPORT", "LAINNYA"];

interface ExpenseForm {
  branchId: string;
  category: ExpenseCategory;
  description: string;
  amount: string;
  expenseDate: string;
  receiptImageUrl: string;
}

function emptyForm(branchId: string): ExpenseForm {
  return {
    branchId,
    category: "LAINNYA",
    description: "",
    amount: "",
    expenseDate: getLocalDateInputValue(),
    receiptImageUrl: "",
  };
}

export default function ExpensesPage() {
  const { user } = useSession();
  const canViewAll = user.role === "Owner";
  const { branches } = useOperationalBranches(canViewAll);
  const [branchId, setBranchId] = useState(user.branchId ?? "");
  const [categoryFilter, setCategoryFilter] = useState("");
  const [expenses, setExpenses] = useState<Expense[]>([]);
  const [editing, setEditing] = useState<Expense | null>(null);
  const [form, setForm] = useState<ExpenseForm>(() => emptyForm(user.branchId ?? ""));
  const [modalOpen, setModalOpen] = useState(false);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  const loadExpenses = useCallback(async () => {
    const params: Record<string, string> = {};
    if (branchId) params.branchId = branchId;
    if (categoryFilter) params.category = categoryFilter;
    const { data } = await api.get<Expense[]>("/expenses", { params });
    return data;
  }, [branchId, categoryFilter]);

  useEffect(() => {
    let active = true;
    loadExpenses()
      .then((data) => {
        if (active) setExpenses(data);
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
  }, [loadExpenses]);

  function refreshExpenses() {
    setLoading(true);
    loadExpenses()
      .then(setExpenses)
      .catch((requestError: unknown) => setError(getInventoryError(requestError)))
      .finally(() => setLoading(false));
  }

  function openCreate() {
    setEditing(null);
    setForm(emptyForm(branchId || user.branchId || ""));
    setError("");
    setModalOpen(true);
  }

  function openEdit(expense: Expense) {
    setEditing(expense);
    setForm({
      branchId: expense.branchId,
      category: expense.category,
      description: expense.description,
      amount: String(expense.amount),
      expenseDate: getLocalDateInputValue(new Date(expense.expenseDate)),
      receiptImageUrl: expense.receiptImageUrl ?? "",
    });
    setError("");
    setModalOpen(true);
  }

  async function submitExpense(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setSaving(true);
    setError("");
    try {
      const payload = {
        category: form.category,
        description: form.description.trim(),
        amount: Number(form.amount),
        expenseDate: new Date(`${form.expenseDate}T12:00:00`).toISOString(),
        receiptImageUrl: form.receiptImageUrl.trim() || null,
      };
      if (editing) {
        const { data } = await api.put<Expense>(`/expenses/${editing.id}`, payload);
        setExpenses((current) => current.map((expense) => expense.id === data.id ? data : expense));
        setNotice("Pengeluaran berhasil diperbarui.");
      } else {
        const { data } = await api.post<Expense>("/expenses", { ...payload, branchId: form.branchId });
        setExpenses((current) => [data, ...current]);
        setNotice("Pengeluaran berhasil dicatat.");
      }
      setModalOpen(false);
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setSaving(false);
    }
  }

  async function deleteExpense(expense: Expense) {
    if (!window.confirm(`Hapus pengeluaran "${expense.description}"?`)) return;
    setError("");
    try {
      await api.delete(`/expenses/${expense.id}`);
      setExpenses((current) => current.filter((item) => item.id !== expense.id));
      setNotice("Pengeluaran berhasil dihapus.");
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    }
  }

  return (
    <section>
      <div className="mb-5"><FinanceNavigation /></div>
      <PageHeader title="Pengeluaran Operasional" description="Catat biaya cabang, kelola kategori pengeluaran, dan lampirkan tautan bukti transaksi.">
        <button type="button" onClick={openCreate} className={operationButtonClass}>Tambah pengeluaran</button>
      </PageHeader>
      {(error || notice) && <Notice error={Boolean(error)}>{error || notice}</Notice>}
      {!canViewAll && !user.branchId && <Notice error>Akun Employee belum ditetapkan ke cabang.</Notice>}
      <div className="mt-6 grid gap-3 rounded-xl border border-stone-200 bg-white p-4 sm:grid-cols-[1fr_1fr_auto] sm:items-end">
        {canViewAll && <BranchSelect branches={branches} value={branchId} onChange={setBranchId} allowAll />}
        <label className="text-sm font-medium text-stone-700">Kategori
          <select value={categoryFilter} onChange={(event) => setCategoryFilter(event.target.value)} className={operationInputClass}><option value="">Semua kategori</option>{categories.map((category) => <option key={category}>{category}</option>)}</select>
        </label>
        <button type="button" onClick={refreshExpenses} className={secondaryButtonClass}>Muat ulang</button>
      </div>
      <div className="mt-4 overflow-hidden rounded-xl border border-stone-200 bg-white">
        {loading ? <p className="px-5 py-12 text-center text-sm text-stone-500">Memuat pengeluaran...</p> : (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[850px] text-left text-sm">
              <thead className="bg-stone-50 text-xs uppercase text-stone-500">
                <tr>{canViewAll && <th className="px-4 py-3">Cabang</th>}<th className="px-4 py-3">Tanggal</th><th className="px-4 py-3">Kategori</th><th className="px-4 py-3">Deskripsi</th><th className="px-4 py-3">Jumlah</th><th className="px-4 py-3">Pencatat</th><th className="px-4 py-3">Bukti</th><th className="px-4 py-3">Aksi</th></tr>
              </thead>
              <tbody className="divide-y divide-stone-100">
                {expenses.length === 0 ? <tr><td colSpan={canViewAll ? 8 : 7} className="px-4 py-10 text-center text-stone-500">Belum ada pengeluaran.</td></tr> : expenses.map((expense) => (
                  <tr key={expense.id}>
                    {canViewAll && <td className="px-4 py-3">{expense.branchName}</td>}
                    <td className="whitespace-nowrap px-4 py-3">{formatDate(expense.expenseDate)}</td>
                    <td className="px-4 py-3">{expense.category}</td>
                    <td className="px-4 py-3 font-medium">{expense.description}</td>
                    <td className="px-4 py-3 font-semibold">{formatCurrency(expense.amount)}</td>
                    <td className="px-4 py-3">{expense.userName}</td>
                    <td className="px-4 py-3">{expense.receiptImageUrl ? <a href={expense.receiptImageUrl} target="_blank" rel="noreferrer" className="text-orange-800 hover:underline">Lihat bukti</a> : "—"}</td>
                    <td className="px-4 py-3"><div className="flex gap-3"><button type="button" onClick={() => openEdit(expense)} className="font-semibold text-orange-800 hover:underline">Ubah</button><button type="button" onClick={() => void deleteExpense(expense)} className="font-semibold text-red-700 hover:underline">Hapus</button></div></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {modalOpen && (
        <div className="fixed inset-0 z-30 grid place-items-center bg-black/50 p-4" role="dialog" aria-modal="true" aria-labelledby="expense-modal-title">
          <form onSubmit={(event) => void submitExpense(event)} className="max-h-[90vh] w-full max-w-lg overflow-y-auto rounded-2xl bg-white p-6 shadow-xl">
            <div className="flex items-center justify-between">
              <h2 id="expense-modal-title" className="text-xl font-bold">{editing ? "Ubah pengeluaran" : "Catat pengeluaran"}</h2>
              <button type="button" onClick={() => setModalOpen(false)} aria-label="Tutup form" className="rounded-lg px-2 py-1 text-xl text-stone-400 hover:bg-stone-100">×</button>
            </div>
            <div className="mt-5 grid gap-4 sm:grid-cols-2">
              {!editing && canViewAll && <BranchSelect branches={branches} value={form.branchId} onChange={(value) => setForm((current) => ({ ...current, branchId: value }))} />}
              <label className="text-sm font-medium text-stone-700">Kategori
                <select required value={form.category} onChange={(event) => setForm((current) => ({ ...current, category: event.target.value as ExpenseCategory }))} className={operationInputClass}>{categories.map((category) => <option key={category}>{category}</option>)}</select>
              </label>
              <label className="text-sm font-medium text-stone-700 sm:col-span-2">Deskripsi
                <input required maxLength={300} value={form.description} onChange={(event) => setForm((current) => ({ ...current, description: event.target.value }))} className={operationInputClass} />
              </label>
              <label className="text-sm font-medium text-stone-700">Jumlah (Rp)
                <input required min="0.01" step="0.01" type="number" value={form.amount} onChange={(event) => setForm((current) => ({ ...current, amount: event.target.value }))} className={operationInputClass} />
              </label>
              <label className="text-sm font-medium text-stone-700">Tanggal pengeluaran
                <input required type="date" value={form.expenseDate} onChange={(event) => setForm((current) => ({ ...current, expenseDate: event.target.value }))} className={operationInputClass} />
              </label>
              <label className="text-sm font-medium text-stone-700 sm:col-span-2">URL/path bukti (opsional)
                <input type="text" maxLength={500} value={form.receiptImageUrl} onChange={(event) => setForm((current) => ({ ...current, receiptImageUrl: event.target.value }))} placeholder="https://... atau /uploads/..." className={operationInputClass} />
              </label>
            </div>
            <p className="mt-3 text-xs text-stone-500">Pengeluaran akan dikaitkan ke sif aktif cabang, jika tersedia.</p>
            <div className="mt-6 flex justify-end gap-3">
              <button type="button" onClick={() => setModalOpen(false)} className={secondaryButtonClass}>Batal</button>
              <button type="submit" disabled={saving || (!editing && canViewAll && !form.branchId)} className={operationButtonClass}>{saving ? "Menyimpan..." : "Simpan"}</button>
            </div>
          </form>
        </div>
      )}
    </section>
  );
}
