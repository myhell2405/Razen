"use client";

import { useCallback, useEffect, useState } from "react";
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
  operationInputClass,
  secondaryButtonClass,
  useOperationalBranches,
} from "@/components/OperationsCommon";
import api from "@/lib/api";

interface OrderItem {
  id: string;
  productId: string;
  productName: string;
  quantity: number;
  unitPrice: number;
  subtotal: number;
}

interface Order {
  id: string;
  orderNumber: string;
  branchName: string;
  orderType: string;
  paymentMethod: string;
  subtotal: number;
  discountAmount: number;
  totalAmount: number;
  totalCogs: number;
  paidAmount: number;
  changeAmount: number;
  status: "COMPLETED" | "VOIDED";
  voidReason: string | null;
  hasStockWarning: boolean;
  hasUncostedItems: boolean;
  createdAt: string;
  userName: string;
  items: OrderItem[];
}

function toUtcStart(date: string): string {
  return new Date(`${date}T00:00:00`).toISOString();
}

function toUtcEnd(date: string): string {
  return new Date(`${date}T23:59:59.999`).toISOString();
}

export default function OrdersPage() {
  const { user } = useSession();
  const canViewAll = user.role === "Owner";
  const { branches } = useOperationalBranches(canViewAll);
  const [branchId, setBranchId] = useState(user.branchId ?? "");
  const [from, setFrom] = useState(getLocalDateInputValue());
  const [to, setTo] = useState(getLocalDateInputValue());
  const [orders, setOrders] = useState<Order[]>([]);
  const [selected, setSelected] = useState<Order | null>(null);
  const [voidReason, setVoidReason] = useState("");
  const [voiding, setVoiding] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  const loadOrders = useCallback(async () => {
    const params: Record<string, string> = { from: toUtcStart(from), to: toUtcEnd(to) };
    if (branchId) params.branchId = branchId;
    const { data } = await api.get<Order[]>("/orders", { params });
    return data;
  }, [branchId, from, to]);

  useEffect(() => {
    let active = true;
    loadOrders()
      .then((data) => {
        if (active) setOrders(data);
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
  }, [loadOrders]);

  function refreshOrders() {
    setLoading(true);
    loadOrders()
      .then(setOrders)
      .catch((requestError: unknown) => setError(getInventoryError(requestError)))
      .finally(() => setLoading(false));
  }

  async function submitVoid() {
    if (!selected || !voidReason.trim()) return;
    setVoiding(true);
    setError("");
    try {
      const { data } = await api.post<Order>(`/orders/${selected.id}/void`, {
        voidReason: voidReason.trim(),
      });
      setOrders((current) => current.map((item) => item.id === data.id ? data : item));
      setSelected(data);
      setVoidReason("");
      setNotice(`Pesanan ${data.orderNumber} berhasil dibatalkan dan stok dipulihkan.`);
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setVoiding(false);
    }
  }

  return (
    <section>
      <div className="hidden lg:block"><PageHeader title="Riwayat Transaksi" description="Telusuri transaksi kasir, lihat rincian struk, dan batalkan pesanan dengan alasan yang tercatat.">
        {canViewAll && <div className="w-full sm:w-64"><BranchSelect branches={branches} value={branchId} onChange={setBranchId} allowAll /></div>}
      </PageHeader></div>
      {(error || notice) && <Notice error={Boolean(error)}>{error || notice}</Notice>}
      {canViewAll && <div className="mb-3 lg:hidden"><BranchSelect branches={branches} value={branchId} onChange={setBranchId} allowAll /></div>}
      <div className="mt-3 grid gap-3 rounded-xl border border-stone-200 bg-white p-3 sm:grid-cols-[1fr_1fr_auto] sm:items-end sm:p-4 lg:mt-6">
        <label className="text-sm font-medium text-stone-700">Dari tanggal<input type="date" value={from} max={to} onChange={(event) => setFrom(event.target.value)} className={operationInputClass} /></label>
        <label className="text-sm font-medium text-stone-700">Sampai tanggal<input type="date" value={to} min={from} onChange={(event) => setTo(event.target.value)} className={operationInputClass} /></label>
        <button type="button" onClick={refreshOrders} className={secondaryButtonClass}>Muat ulang</button>
      </div>
      <div className="mt-4 overflow-hidden rounded-xl border border-stone-200 bg-white">
        {loading ? <p className="px-5 py-12 text-center text-sm text-stone-500">Memuat transaksi...</p> : (
          <>
          <div className="divide-y divide-stone-100 sm:hidden">
            {orders.length === 0 ? <p className="px-4 py-10 text-center text-sm text-stone-500">Tidak ada transaksi pada rentang tanggal ini.</p> : orders.map((order, index) => (
              <button key={order.id} type="button" onClick={() => { setSelected(order); setVoidReason(""); }} className="block w-full px-4 py-3 text-left hover:bg-stone-50">
                <span className="flex items-center justify-between gap-2">
                  <span className="text-xs text-stone-500">{String(index + 1).padStart(3, "0")} · {new Intl.DateTimeFormat("id-ID", { hour: "2-digit", minute: "2-digit" }).format(new Date(order.createdAt))}</span>
                  <span className={`rounded-full px-2.5 py-1 text-[10px] font-semibold ${order.status === "COMPLETED" ? "bg-green-100 text-green-800" : "bg-stone-100 text-stone-600"}`}>{order.status === "COMPLETED" ? "Selesai" : "Batal"}</span>
                </span>
                <span className="mt-2 flex items-end justify-between gap-3">
                  <span><span className="block text-sm font-bold text-stone-900">{formatCurrency(order.totalAmount)}</span><span className="mt-1 block text-[10px] text-stone-500">{order.orderNumber} · {order.paymentMethod.replaceAll("_", " ")}</span></span>
                  <span className="text-[10px] font-semibold text-[#bf111b]">Lihat detail</span>
                </span>
              </button>
            ))}
          </div>
          <div className="hidden overflow-x-auto sm:block">
            <table className="w-full min-w-[900px] text-left text-sm">
              <thead className="bg-stone-50 text-xs uppercase text-stone-500">
                <tr>{canViewAll && <th className="px-4 py-3">Cabang</th>}<th className="px-4 py-3">Waktu</th><th className="px-4 py-3">Nomor</th><th className="px-4 py-3">Jenis</th><th className="px-4 py-3">Pembayaran</th><th className="px-4 py-3">Total</th><th className="px-4 py-3">Status</th><th className="px-4 py-3">Detail</th></tr>
              </thead>
              <tbody className="divide-y divide-stone-100">
                {orders.length === 0 ? <tr><td colSpan={canViewAll ? 8 : 7} className="px-4 py-10 text-center text-stone-500">Tidak ada transaksi pada rentang tanggal ini.</td></tr> : orders.map((order) => (
                  <tr key={order.id}>
                    {canViewAll && <td className="px-4 py-3">{order.branchName}</td>}
                    <td className="whitespace-nowrap px-4 py-3">{formatDate(order.createdAt)}</td>
                    <td className="px-4 py-3 font-medium">{order.orderNumber}</td>
                    <td className="px-4 py-3">{order.orderType.replaceAll("_", " ")}</td>
                    <td className="px-4 py-3">{order.paymentMethod.replaceAll("_", " ")}</td>
                    <td className="px-4 py-3 font-semibold">{formatCurrency(order.totalAmount)}</td>
                    <td className="px-4 py-3"><span className={`rounded-full px-2.5 py-1 text-xs font-semibold ${order.status === "COMPLETED" ? "bg-green-100 text-green-800" : "bg-stone-100 text-stone-600"}`}>{order.status}</span></td>
                    <td className="px-4 py-3"><button type="button" onClick={() => { setSelected(order); setVoidReason(""); }} className="font-semibold text-orange-800 hover:underline">Lihat</button></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          </>
        )}
      </div>

      {selected && (
        <div className="fixed inset-0 z-30 grid place-items-center bg-black/50 p-4" role="dialog" aria-modal="true" aria-labelledby="order-detail-title">
          <div className="max-h-[90vh] w-full max-w-xl overflow-y-auto rounded-2xl bg-white p-6 shadow-xl">
            <div className="flex items-start justify-between gap-4">
              <div><h2 id="order-detail-title" className="text-xl font-bold">{selected.orderNumber}</h2><p className="mt-1 text-sm text-stone-500">{formatDate(selected.createdAt)} · {selected.branchName}</p></div>
              <button type="button" onClick={() => setSelected(null)} aria-label="Tutup detail" className="rounded-lg px-2 py-1 text-xl text-stone-400 hover:bg-stone-100">×</button>
            </div>
            <div className="mt-5 divide-y divide-stone-100 rounded-xl border border-stone-100">
              {selected.items.map((item) => <div key={item.id} className="flex justify-between gap-3 p-3 text-sm"><span>{item.quantity} × {item.productName}<span className="block text-xs text-stone-400">{formatCurrency(item.unitPrice)} per item</span></span><strong>{formatCurrency(item.subtotal)}</strong></div>)}
            </div>
            <div className="mt-4 space-y-2 text-sm">
              <MoneyLine label="Subtotal" amount={selected.subtotal} />
              <MoneyLine label="Diskon" amount={selected.discountAmount} />
              <MoneyLine label="Total" amount={selected.totalAmount} strong />
              <MoneyLine label="Dibayar" amount={selected.paidAmount} />
              <MoneyLine label="Kembalian" amount={selected.changeAmount} />
              <p className="pt-2 text-stone-500">Kasir: {selected.userName} · HPP: {formatCurrency(selected.totalCogs)}</p>
            </div>
            {selected.hasStockWarning && <p className="mt-3 rounded-lg bg-amber-50 p-3 text-sm text-amber-800">Transaksi ini dicatat saat stok bahan tidak mencukupi.</p>}
            {selected.hasUncostedItems && <p className="mt-3 rounded-lg bg-amber-50 p-3 text-sm text-amber-800">Ada produk tanpa resep. Stok bahan tidak dikurangi dan HPP transaksi belum lengkap.</p>}
            {selected.voidReason && <p className="mt-3 rounded-lg bg-stone-100 p-3 text-sm text-stone-600">Alasan pembatalan: {selected.voidReason}</p>}
            {selected.status === "COMPLETED" && (
              <div className="mt-5 border-t border-stone-100 pt-4">
                <label className="block text-sm font-medium text-stone-700">Alasan pembatalan
                  <textarea rows={2} maxLength={500} required value={voidReason} onChange={(event) => setVoidReason(event.target.value)} className={operationInputClass} />
                </label>
                <button type="button" onClick={() => void submitVoid()} disabled={voiding || !voidReason.trim()} className="mt-3 rounded-lg bg-red-700 px-4 py-2.5 text-sm font-semibold text-white hover:bg-red-800 disabled:opacity-50">{voiding ? "Membatalkan..." : "Batalkan transaksi"}</button>
              </div>
            )}
          </div>
        </div>
      )}
    </section>
  );
}

function MoneyLine({ label, amount, strong = false }: { label: string; amount: number; strong?: boolean }) {
  return <div className={`flex justify-between ${strong ? "font-bold" : "text-stone-600"}`}><span>{label}</span><span>{formatCurrency(amount)}</span></div>;
}
