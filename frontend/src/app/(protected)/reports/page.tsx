"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { useSession } from "@/app/(protected)/layout";
import { BranchSelect, Notice, formatCurrency, getInventoryError } from "@/components/InventoryCommon";
import { getLocalDateInputValue, operationInputClass, useOperationalBranches } from "@/components/OperationsCommon";
import api from "@/lib/api";
import type { DashboardReport, ProfitLossReport } from "@/lib/reports";

const reportTabs = [
  { href: "/reports", label: "Ringkasan" },
  { href: "/expenses", label: "Biaya" },
  { href: "/reports/profit-loss", label: "Laba Rugi" },
  { href: "/reports/audit", label: "Audit" },
];

export default function ReportsPage() {
  const { user } = useSession();
  const canViewFinancials = user.role === "Owner";
  const { branches, error: branchesError } = useOperationalBranches(user.role === "Owner");
  const [branchId, setBranchId] = useState(user.branchId ?? "");
  const [date, setDate] = useState(getLocalDateInputValue());
  const [dashboard, setDashboard] = useState<DashboardReport | null>(null);
  const [financials, setFinancials] = useState<ProfitLossReport | null>(null);
  const [loadedRequestKey, setLoadedRequestKey] = useState("");
  const [error, setError] = useState("");

  const rangeStart = useMemo(() => {
    const start = new Date(`${date}T00:00:00`);
    start.setDate(start.getDate() - 6);
    return getLocalDateInputValue(start);
  }, [date]);
  const requestKey = `${branchId}|${rangeStart}|${date}`;
  const loading = loadedRequestKey !== requestKey;

  useEffect(() => {
    let active = true;
    const params: Record<string, string> = { startDate: rangeStart, endDate: date };
    if (branchId) params.branchId = branchId;
    const dashboardRequest = api.get<DashboardReport>("/reports/dashboard", { params });
    const financialRequest = canViewFinancials
      ? api.get<ProfitLossReport>("/reports/profit-loss", { params: { ...params, startDate: date } })
      : Promise.resolve(null);

    Promise.all([dashboardRequest, financialRequest])
      .then(([dashboardResponse, financialResponse]) => {
        if (!active) return;
        setDashboard(dashboardResponse.data);
        setFinancials(financialResponse?.data ?? null);
        setError("");
        setLoadedRequestKey(requestKey);
      })
      .catch((requestError: unknown) => {
        if (active) {
          setError(getInventoryError(requestError));
          setLoadedRequestKey(requestKey);
        }
      });
    return () => { active = false; };
  }, [branchId, canViewFinancials, date, rangeStart, requestKey]);

  const days = useMemo(() => {
    const totals = new Map<string, number>();
    for (const row of dashboard?.dailyRevenueTrend ?? []) {
      totals.set(row.date, (totals.get(row.date) ?? 0) + row.revenue);
    }
    return Array.from({ length: 7 }, (_, index) => {
      const day = new Date(`${rangeStart}T00:00:00`);
      day.setDate(day.getDate() + index);
      const key = getLocalDateInputValue(day);
      return { date: key, revenue: totals.get(key) ?? 0 };
    });
  }, [dashboard, rangeStart]);
  const maxRevenue = Math.max(1, ...days.map((day) => day.revenue));
  const selectedDayRevenue = days.find((day) => day.date === date)?.revenue ?? 0;
  const totalExpenses = financials
    ? financials.totalCogs + financials.operatingExpenses + financials.wasteAndStaffMealCost
    : null;

  return (
    <section className="space-y-4">
      <nav aria-label="Jenis laporan" className="grid grid-cols-4 gap-1 rounded-xl bg-white p-1">
        {reportTabs.map((tab) => (
          <Link key={tab.href} href={tab.href} aria-current={tab.href === "/reports" ? "page" : undefined} className={`rounded-lg px-2 py-2.5 text-center text-[10px] font-semibold sm:text-xs ${tab.href === "/reports" ? "bg-[#bf111b] text-white" : "text-stone-600 hover:bg-stone-100"}`}>
            {tab.label}
          </Link>
        ))}
      </nav>

      <div className="flex items-center justify-between gap-3">
        <h2 className="text-sm font-bold">Ringkasan Keuangan Hari Ini</h2>
        <label className="sr-only" htmlFor="report-date">Tanggal laporan</label>
        <input id="report-date" type="date" value={date} onChange={(event) => setDate(event.target.value)} className={`${operationInputClass} mt-0 w-auto min-w-0 px-2 py-2 text-xs`} />
      </div>
      {user.role === "Owner" && <BranchSelect branches={branches} value={branchId} onChange={setBranchId} allowAll />}
      {(branchesError || error) && <Notice error>{branchesError || error}</Notice>}

      <div className="grid grid-cols-3 gap-2">
        <ReportMetric label="Omzet" value={loading && !dashboard ? "…" : formatCurrency(selectedDayRevenue)} tone="blue" />
        {canViewFinancials ? (
          <>
            <ReportMetric label="Total Biaya" value={loading && !financials ? "…" : formatCurrency(totalExpenses ?? 0)} tone="red" />
            <ReportMetric label="Pendapatan Bersih" value={loading && !financials ? "…" : formatCurrency(financials?.netProfit ?? 0)} tone="green" />
          </>
        ) : <ReportMetric label="Transaksi" value={dashboard?.totalOrders.toLocaleString("id-ID") ?? "…"} tone="green" />}
      </div>

      <section className="rounded-xl border border-stone-200 bg-white p-4">
        <h2 className="text-sm font-bold">Grafik Penjualan 7 Hari Terakhir</h2>
        <div className="mt-4 flex h-40 items-end justify-between gap-2 border-b border-stone-200 px-1">
          {days.map((day) => (
            <div key={day.date} className="flex h-full min-w-0 flex-1 flex-col items-center justify-end gap-1.5">
              <div className="flex w-full flex-1 items-end justify-center">
                <div title={formatCurrency(day.revenue)} className={`w-[70%] rounded-t ${day.date === date ? "bg-[#bf111b]" : "bg-blue-500"}`} style={{ height: `${Math.max(day.revenue ? 7 : 0, day.revenue / maxRevenue * 100)}%` }} />
              </div>
              <span className="pb-2 text-[9px] text-stone-500">{new Date(`${day.date}T00:00:00`).toLocaleDateString("id-ID", { day: "2-digit", month: "2-digit" })}</span>
            </div>
          ))}
        </div>
        {loading && !dashboard && <p className="mt-3 text-center text-xs text-stone-400">Memuat laporan…</p>}
      </section>
    </section>
  );
}

function ReportMetric({ label, value, tone }: { label: string; value: string; tone: "blue" | "red" | "green" }) {
  const tones = {
    blue: "border-blue-200 bg-blue-50 text-blue-800",
    red: "border-red-200 bg-red-50 text-red-800",
    green: "border-green-200 bg-green-50 text-green-800",
  };
  return <div className={`min-w-0 rounded-xl border p-2.5 sm:p-4 ${tones[tone]}`}><p className="text-[9px] font-semibold sm:text-xs">{label}</p><p className="mt-2 break-words text-xs font-bold sm:text-base">{value}</p></div>;
}
