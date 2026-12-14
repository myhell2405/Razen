"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { useSession } from "@/app/(protected)/layout";
import { formatCurrency, formatDate, getInventoryError, Notice } from "@/components/InventoryCommon";
import { getLocalDateInputValue, operationButtonClass, secondaryButtonClass } from "@/components/OperationsCommon";
import api, { markApiErrorHandled } from "@/lib/api";

interface CashierOrder {
  id: string;
  orderNumber: string;
  totalAmount: number;
  status: string;
  hasUncostedItems: boolean;
  createdAt: string;
}

interface CashierShift {
  id: string;
  status: "OPEN" | "CLOSED";
  openedAt: string;
  expectedCash: number;
}

const cashierQuickLinks = [
  { href: "/pos", label: "Mulai Penjualan", icon: "+", color: "bg-[#bf111b]" },
  { href: "/orders", label: "Lihat Transaksi", icon: "≡", color: "bg-blue-600" },
  { href: "/shifts", label: "Buka / Tutup Sif", icon: "◷", color: "bg-teal-600" },
];

function isNotFound(error: unknown): boolean {
  return typeof error === "object"
    && error !== null
    && "response" in error
    && typeof error.response === "object"
    && error.response !== null
    && "status" in error.response
    && error.response.status === 404;
}

function localDayRange() {
  const start = new Date();
  start.setHours(0, 0, 0, 0);
  const end = new Date(start);
  end.setDate(end.getDate() + 1);
  return { from: start.toISOString(), to: new Date(end.getTime() - 1).toISOString() };
}

export default function CashierDashboard() {
  const { user } = useSession();
  const branchId = user.branchId ?? "";
  const range = useMemo(localDayRange, []);
  const [orders, setOrders] = useState<CashierOrder[]>([]);
  const [shift, setShift] = useState<CashierShift | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    let active = true;
    const ordersRequest = api.get<CashierOrder[]>("/orders", {
      params: { branchId, from: range.from, to: range.to, status: "COMPLETED" },
    });
    const shiftRequest = api.get<CashierShift>("/shifts/current", { params: { branchId } });

    Promise.allSettled([ordersRequest, shiftRequest]).then(([ordersResult, shiftResult]) => {
      if (!active) return;
      const errors: string[] = [];
      if (ordersResult.status === "fulfilled") setOrders(ordersResult.value.data);
      else errors.push(getInventoryError(ordersResult.reason));

      if (shiftResult.status === "fulfilled") setShift(shiftResult.value.data);
      else if (isNotFound(shiftResult.reason)) {
        markApiErrorHandled(shiftResult.reason);
        setShift(null);
      } else errors.push(getInventoryError(shiftResult.reason));

      setError(errors.join(" "));
      setLoading(false);
    });

    return () => { active = false; };
  }, [branchId, range.from, range.to]);

  const dailyRevenue = orders.reduce((total, order) => total + order.totalAmount, 0);
  const uncostedOrders = orders.filter((order) => order.hasUncostedItems).length;

  return (
    <section className="space-y-5">
      <header className="rounded-2xl bg-[#bf111b] p-5 text-white shadow-sm sm:p-7">
        <p className="text-xs font-semibold uppercase tracking-[0.16em] text-white/75">Dashboard Kasir</p>
        <h1 className="mt-2 text-2xl font-bold sm:text-3xl">Halo, {user.fullName}</h1>
        <p className="mt-1 text-sm text-white/80">{user.branchName ?? "Cabang Anda"} · {getLocalDateInputValue()}</p>
        <Link href="/pos" className="mt-5 inline-flex rounded-xl bg-white px-5 py-3 text-sm font-bold text-[#a90f19] shadow-sm hover:bg-red-50">
          Mulai transaksi
        </Link>
      </header>

      <nav aria-label="Kartu akses kasir" className="grid grid-cols-3 gap-3">
        {cashierQuickLinks.map((item) => (
          <Link key={item.href} href={item.href} className="flex min-h-28 flex-col items-center justify-center gap-2 rounded-xl border border-stone-200 bg-white p-3 text-center transition hover:shadow-sm">
            <span className={`grid h-11 w-11 place-items-center rounded-xl text-xl font-bold text-white ${item.color}`}>{item.icon}</span>
            <span className="text-xs font-semibold leading-tight text-stone-700 sm:text-sm">{item.label}</span>
          </Link>
        ))}
      </nav>

      {error && <Notice error>{error}</Notice>}

      <div className="grid gap-3 sm:grid-cols-2">
        <MetricCard label="Penjualan hari ini" value={loading ? "Memuat…" : formatCurrency(dailyRevenue)} />
        <MetricCard label="Transaksi selesai hari ini" value={loading ? "…" : orders.length.toLocaleString("id-ID")} />
      </div>

      <section className="rounded-xl border border-stone-200 bg-white p-4 sm:p-5">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <h2 className="font-bold">Sif kasir</h2>
            <p className="mt-1 text-sm text-stone-500">
              {shift ? `Sedang berjalan sejak ${formatDate(shift.openedAt)}` : "Belum ada sif yang dibuka hari ini."}
            </p>
          </div>
          <Link href="/shifts" className={shift ? secondaryButtonClass : operationButtonClass}>
            {shift ? "Lihat / tutup sif" : "Buka sif"}
          </Link>
        </div>
      </section>

      {uncostedOrders > 0 && (
        <Notice error>
          {uncostedOrders} transaksi hari ini memuat produk yang resepnya belum diatur. Bahan untuk produk tersebut belum dikurangi dari stok dan HPP-nya belum tercatat.
        </Notice>
      )}

      <section className="overflow-hidden rounded-xl border border-stone-200 bg-white">
        <div className="flex items-center justify-between gap-3 border-b border-stone-100 px-4 py-4 sm:px-5">
          <h2 className="font-bold">Transaksi terbaru hari ini</h2>
          <Link href="/orders" className="text-sm font-semibold text-orange-800 hover:underline">Lihat semua</Link>
        </div>
        {loading ? <p className="p-6 text-center text-sm text-stone-500">Memuat transaksi…</p> : orders.length === 0 ? (
          <p className="p-6 text-center text-sm text-stone-500">Belum ada transaksi selesai hari ini.</p>
        ) : (
          <ul className="divide-y divide-stone-100">
            {orders.slice(0, 5).map((order) => (
              <li key={order.id} className="flex items-center justify-between gap-3 px-4 py-3.5 sm:px-5">
                <div className="min-w-0">
                  <p className="truncate text-sm font-semibold">{order.orderNumber}</p>
                  <p className="mt-1 text-xs text-stone-500">{formatDate(order.createdAt)}{order.hasUncostedItems ? " · resep belum lengkap" : ""}</p>
                </div>
                <span className="shrink-0 text-sm font-bold">{formatCurrency(order.totalAmount)}</span>
              </li>
            ))}
          </ul>
        )}
      </section>
    </section>
  );
}

function MetricCard({ label, value }: { label: string; value: string }) {
  return (
    <article className="rounded-xl border border-stone-200 bg-white p-4 sm:p-5">
      <p className="text-xs font-semibold text-stone-500">{label}</p>
      <p className="mt-2 text-xl font-bold text-stone-900">{value}</p>
    </article>
  );
}
