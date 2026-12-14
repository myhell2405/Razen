"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { useSession } from "@/app/(protected)/layout";
import {
  BranchSelect,
  Notice,
  formatCurrency,
  formatQuantity,
  getInventoryError,
} from "@/components/InventoryCommon";
import { operationInputClass, useOperationalBranches } from "@/components/OperationsCommon";
import {
  formatReportDate,
  getMonthStartInputValue,
  type DailyRevenueTrend,
  type DashboardReport,
} from "@/lib/reports";
import { getLocalDateInputValue } from "@/components/OperationsCommon";
import api from "@/lib/api";
import CashierDashboard from "@/components/CashierDashboard";

interface RevenueDay {
  date: string;
  total: number;
  branches: Map<string, { name: string; revenue: number }>;
}

const quickActions = [
  { href: "/reports", label: "Penjualan", color: "bg-green-600", icon: "▧" },
  { href: "/expenses", label: "Pengeluaran", color: "bg-amber-600", icon: "−" },
  { href: "/reports/profit-loss", label: "Laba Rugi", color: "bg-indigo-600", icon: "=" },
];

const managerInventoryActions = [
  { href: "/stocks", label: "Lihat Stok", color: "bg-orange-600", icon: "▦" },
  { href: "/purchases", label: "Catat Pembelian", color: "bg-blue-600", icon: "+" },
  { href: "/stocks/waste", label: "Catat Bahan Rusak atau Terpakai", color: "bg-red-600", icon: "!" },
  { href: "/stocks/transfers", label: "Kirim Stok ke Cabang", color: "bg-violet-600", icon: "→" },
  { href: "/stocks/opname", label: "Hitung Stok", color: "bg-teal-600", icon: "✓" },
];

export default function DashboardPage() {
  const { user } = useSession();
  if (user.role === "Employee") return <CashierDashboard />;
  if (user.role === "Admin") return <ManagerDashboard />;
  return <OwnerDashboard />;
}

function ManagerDashboard() {
  const { user } = useSession();

  return (
    <section className="space-y-5">
      <nav aria-label="Navigasi inventori" className="sticky top-0 z-20 -mx-1 overflow-x-auto rounded-xl border border-stone-200 bg-white p-2 shadow-sm">
        <div className="flex min-w-max gap-2">
          {managerInventoryActions.map((action) => (
            <Link key={action.href} href={action.href} className="whitespace-nowrap rounded-lg px-3 py-2 text-sm font-semibold text-stone-700 transition hover:bg-orange-50 hover:text-orange-800">
              {action.label}
            </Link>
          ))}
        </div>
      </nav>

      <header className="rounded-xl border border-stone-200 bg-white p-5">
        <p className="text-sm text-stone-500">Dashboard Manajer</p>
        <h1 className="mt-1 text-xl font-bold text-stone-900">Halo, {user.fullName}</h1>
        <p className="mt-1 text-sm text-stone-600">Pilih pekerjaan inventori yang ingin dilakukan.</p>
      </header>

      <nav aria-label="Fitur inventori" className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-5">
        {managerInventoryActions.map((action) => (
          <Link key={action.href} href={action.href} className="flex min-h-32 flex-col items-center justify-center gap-3 rounded-xl border border-stone-200 bg-white p-4 text-center transition hover:border-stone-300 hover:shadow-sm">
            <span className={`grid h-12 w-12 place-items-center rounded-2xl text-2xl font-bold text-white ${action.color}`}>{action.icon}</span>
            <span className="text-sm font-semibold leading-tight text-stone-700">{action.label}</span>
          </Link>
        ))}
      </nav>
    </section>
  );
}

function OwnerDashboard() {
  const { user } = useSession();
  const canViewAll = user.role === "Owner";
  const visibleQuickActions = quickActions;
  const { branches, error: branchesError } = useOperationalBranches(canViewAll);
  const [branchId, setBranchId] = useState(user.branchId ?? "");
  const [startDate, setStartDate] = useState(getMonthStartInputValue());
  const [endDate, setEndDate] = useState(getLocalDateInputValue());
  const [report, setReport] = useState<DashboardReport | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    let active = true;
    const params: Record<string, string> = { startDate, endDate };
    if (branchId) params.branchId = branchId;
    api.get<DashboardReport>("/reports/dashboard", { params })
      .then(({ data }) => {
        if (active) {
          setReport(data);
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
  }, [branchId, endDate, startDate]);

  const chartData = useMemo(() => makeRevenueDays(report?.dailyRevenueTrend ?? []), [report]);
  const maxRevenue = Math.max(1, ...chartData.map((day) => day.total));

  return (
    <section className="space-y-5">
      <div className="flex items-center gap-3 rounded-xl border border-stone-200 bg-white p-4">
        <span className="grid h-12 w-12 shrink-0 place-items-center rounded-xl bg-red-50 text-2xl text-[#bf111b]">♨</span>
        <div className="min-w-0">
          <p className="text-xs text-stone-500">Selamat datang,</p>
          <h2 className="truncate text-base font-bold text-stone-900">{user.fullName}</h2>
          <p className="mt-0.5 text-xs text-stone-500">{canViewAll ? "Razen Food · Kelola operasional hari ini" : `Ringkasan operasional · ${user.branchName ?? "Cabang Anda"}`}</p>
        </div>
      </div>

      <nav aria-label="Akses cepat laporan" className="grid grid-cols-3 gap-2 sm:gap-4">
        {visibleQuickActions.map((action) => (
          <Link key={action.href} href={action.href} className="flex flex-col items-center gap-1.5 rounded-xl bg-white px-1 py-3 text-center transition hover:shadow-sm">
            <span className={`grid h-12 w-12 place-items-center rounded-2xl text-2xl font-bold text-white ${action.color}`}>{action.icon}</span>
            <span className="text-[10px] font-semibold leading-tight text-stone-700 sm:text-xs">{action.label}</span>
          </Link>
        ))}
      </nav>

      <div className="flex items-center justify-between gap-2">
        <h2 className="text-base font-bold text-stone-900">Ringkasan Hari Ini</h2>
        <details className="relative">
          <summary className="cursor-pointer list-none rounded-lg border border-stone-200 bg-white px-3 py-2 text-xs font-semibold text-stone-600">Filter tanggal⌄</summary>
          <div className="absolute right-0 z-20 mt-2 grid w-[min(88vw,340px)] gap-3 rounded-xl border border-stone-200 bg-white p-4 shadow-xl">
            {canViewAll && <BranchSelect branches={branches} value={branchId} onChange={setBranchId} allowAll />}
            <label className="text-xs font-medium text-stone-700">Dari tanggal<input type="date" value={startDate} max={endDate} onChange={(event) => setStartDate(event.target.value)} className={operationInputClass} /></label>
            <label className="text-xs font-medium text-stone-700">Sampai tanggal<input type="date" value={endDate} min={startDate} onChange={(event) => setEndDate(event.target.value)} className={operationInputClass} /></label>
          </div>
        </details>
      </div>

      {(branchesError || error) && <Notice error>{branchesError || error}</Notice>}
      {report && (
        <p className="-mt-4 text-[11px] text-stone-500">Periode {formatReportDate(report.startDate)} – {formatReportDate(report.endDate)}</p>
      )}

      {loading && !report ? (
        <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
          {Array.from({ length: 4 }, (_, index) => <div key={index} className="h-24 animate-pulse rounded-xl bg-white" />)}
        </div>
      ) : report ? (
        <>
          {report.uncostedOrderCount > 0 && <Notice error>{report.uncostedOrderCount} transaksi memiliki produk tanpa resep. HPP dan laba belum lengkap sampai resep produk dilengkapi.</Notice>}
          <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
            <KpiCard title="Omzet" value={formatCurrency(report.todayGrossRevenue)} tone="blue" />
            <KpiCard title={report.canViewFinancials ? "Pendapatan Bersih" : "Sif Aktif"} value={report.canViewFinancials ? formatCurrency(report.todayNetProfit ?? 0) : report.activeOpenShifts.toLocaleString("id-ID")} tone="green" />
            <KpiCard title="Total Penjualan" value={report.totalOrders.toLocaleString("id-ID")} tone="red" />
            <KpiCard title="HPP Periode" value={report.canViewFinancials ? formatCurrency(report.periodCogs ?? 0) : "—"} tone="amber" />
          </div>

          <p className="-mt-3 text-[10px] text-stone-400">Omzet periode ini {formatCurrency(report.periodGrossRevenue)} · {report.activeOpenShifts} sif aktif</p>

          <div className="mt-6 grid gap-5 xl:grid-cols-[minmax(0,1.5fr)_minmax(320px,1fr)]">
            <section className="rounded-xl border border-stone-200 bg-white p-5">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <h2 className="font-semibold">Grafik Penjualan 7 Hari Terakhir</h2>
                  <p className="mt-1 text-xs text-stone-500">Omzet pesanan selesai setelah diskon.</p>
                </div>
              </div>
              <div className="mt-5 flex h-44 items-end justify-between gap-2 border-b border-stone-200 px-1">
                {chartData.length === 0 ? <p className="w-full py-12 text-center text-sm text-stone-500">Belum ada omzet pada periode ini.</p> : chartData.slice(-7).map((day) => (
                  <div key={day.date} className="flex h-full min-w-0 flex-1 flex-col items-center justify-end gap-2">
                    <div className="flex w-full flex-1 items-end justify-center">
                      <div title={formatCurrency(day.total)} className="w-[65%] min-w-3 rounded-t bg-blue-500" style={{ height: `${Math.max(8, day.total / maxRevenue * 100)}%` }} />
                    </div>
                    <span className="pb-2 text-[9px] text-stone-500">{formatReportDate(day.date).slice(0, 5)}</span>
                  </div>
                ))}
              </div>
            </section>

            {report.canViewFinancials ? (
              <>
                <section className="rounded-xl border border-stone-200 bg-white p-5">
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <h2 className="font-semibold">Peringatan stok menipis</h2>
                      <p className="mt-1 text-xs text-stone-500">{report.lowStockAlerts.length} bahan berada di bawah minimum.</p>
                    </div>
                    <span className="shrink-0 text-xs font-semibold text-stone-500">Tindak lanjut: Manajer Inventori</span>
                  </div>
                  <div className="mt-4 max-h-80 divide-y divide-stone-100 overflow-y-auto">
                    {report.lowStockAlerts.length === 0 ? <p className="py-8 text-center text-sm text-stone-500">Tidak ada peringatan stok.</p> : report.lowStockAlerts.map((alert) => (
                      <div key={`${alert.branchId}:${alert.rawMaterialId}`} className="flex items-center justify-between gap-3 py-3">
                        <div className="min-w-0">
                          <p className="truncate text-sm font-medium">{alert.rawMaterialName}</p>
                          {canViewAll && <p className="mt-0.5 truncate text-xs text-stone-500">{alert.branchName}</p>}
                        </div>
                        <span className="shrink-0 rounded-full bg-amber-100 px-2.5 py-1 text-xs font-semibold text-amber-900">
                          {formatQuantity(alert.currentStock)} / {formatQuantity(alert.minimumStock)} {alert.unitName}
                        </span>
                      </div>
                    ))}
                  </div>
                </section>
                <section className="rounded-xl border border-stone-200 bg-white p-5 xl:col-start-2">
                  <h2 className="font-semibold">5 produk terlaris</h2>
                  <div className="mt-4 overflow-x-auto">
                    <table className="w-full min-w-[400px] text-left text-sm">
                      <thead className="text-xs uppercase text-stone-500"><tr><th className="pb-2">Produk</th><th className="pb-2 text-right">Terjual</th><th className="pb-2 text-right">Omzet</th></tr></thead>
                      <tbody className="divide-y divide-stone-100">
                        {report.topProducts.length === 0 ? <tr><td colSpan={3} className="py-7 text-center text-stone-500">Belum ada penjualan produk.</td></tr> : report.topProducts.map((product) => (
                          <tr key={product.productId}><td className="py-3 font-medium">{product.productName}</td><td className="py-3 text-right">{product.quantitySold}</td><td className="py-3 text-right">{formatCurrency(product.revenue)}</td></tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </section>
              </>
            ) : (
              <section className="rounded-xl border border-stone-200 bg-white p-5">
                <h2 className="font-semibold">Ringkasan sif</h2>
                <p className="mt-2 text-sm leading-6 text-stone-500">
                  Ringkasan accounting untuk laporan usaha, laba rugi, dan pengeluaran.
                </p>
                <Link href="/shifts" className="mt-4 inline-flex rounded-lg bg-orange-700 px-4 py-2 text-sm font-semibold text-white">Lihat sif kasir</Link>
              </section>
            )}
          </div>
        </>
      ) : !loading ? (
        <div className="mt-6 rounded-xl border border-stone-200 bg-white p-10 text-center text-sm text-stone-500">Laporan belum dapat dimuat.</div>
      ) : null}
    </section>
  );
}

function KpiCard({
  title,
  value,
  tone,
}: {
  title: string;
  value: string;
  tone: "blue" | "green" | "red" | "amber";
}) {
  const styles = {
    blue: "border-blue-200 bg-blue-50 text-blue-800",
    green: "border-green-200 bg-green-50 text-green-800",
    red: "border-red-200 bg-red-50 text-red-800",
    amber: "border-amber-200 bg-amber-50 text-amber-900",
  };
  return (
    <div className={`min-w-0 rounded-xl border p-3 sm:p-5 ${styles[tone]}`}>
      <p className="truncate text-[10px] font-semibold sm:text-sm">{title}</p>
      <p className="mt-2 break-words text-base font-bold sm:text-2xl">{value}</p>
    </div>
  );
}

function makeRevenueDays(trend: DailyRevenueTrend[]): RevenueDay[] {
  const byDate = new Map<string, RevenueDay>();
  for (const item of trend) {
    const day = byDate.get(item.date) ?? { date: item.date, total: 0, branches: new Map() };
    day.total += item.revenue;
    day.branches.set(item.branchName, {
      name: item.branchName,
      revenue: (day.branches.get(item.branchName)?.revenue ?? 0) + item.revenue,
    });
    byDate.set(item.date, day);
  }
  return Array.from(byDate.values());
}
