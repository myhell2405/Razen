"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { useSession } from "@/app/(protected)/layout";
import FinanceNavigation from "@/components/FinanceNavigation";
import {
  BranchSelect,
  Notice,
  formatCurrency,
  getInventoryError,
} from "@/components/InventoryCommon";
import {
  getMonthStartInputValue,
  type ProfitLossReport,
  formatReportDate,
} from "@/lib/reports";
import { operationButtonClass, operationInputClass, useOperationalBranches } from "@/components/OperationsCommon";
import { getLocalDateInputValue } from "@/components/OperationsCommon";
import api from "@/lib/api";

export default function ProfitLossPage() {
  const { user } = useSession();
  const router = useRouter();
  const canViewFinancials = user.role === "Owner";
  const { branches } = useOperationalBranches(user.role === "Owner");
  const [branchId, setBranchId] = useState(user.branchId ?? "");
  const [startDate, setStartDate] = useState(getMonthStartInputValue());
  const [endDate, setEndDate] = useState(getLocalDateInputValue());
  const [report, setReport] = useState<ProfitLossReport | null>(null);
  const [loading, setLoading] = useState(true);
  const [exporting, setExporting] = useState(false);
  const [error, setError] = useState("");

  function selectMonth(value: string) {
    if (!value) return;
    const [yearText, monthText] = value.split("-");
    const year = Number(yearText);
    const month = Number(monthText);
    const lastDay = new Date(year, month, 0).getDate();
    setStartDate(`${value}-01`);
    setEndDate(`${value}-${String(lastDay).padStart(2, "0")}`);
  }

  useEffect(() => {
    if (!canViewFinancials) {
      router.replace("/dashboard");
      return;
    }
    let active = true;
    const params: Record<string, string> = { startDate, endDate };
    if (branchId) params.branchId = branchId;
    api.get<ProfitLossReport>("/reports/profit-loss", { params })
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
  }, [branchId, canViewFinancials, endDate, router, startDate]);

  async function exportCsv() {
    setExporting(true);
    setError("");
    try {
      const params: Record<string, string> = { startDate, endDate };
      if (branchId) params.branchId = branchId;
      const response = await api.get<Blob>("/reports/profit-loss/export", {
        params,
        responseType: "blob",
      });
      const url = URL.createObjectURL(response.data);
      const anchor = document.createElement("a");
      anchor.href = url;
      anchor.download = `profit-loss-${startDate}-${endDate}.csv`;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      URL.revokeObjectURL(url);
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setExporting(false);
    }
  }

  if (!canViewFinancials) {
    return <Notice error>Laporan laba rugi hanya tersedia untuk Owner.</Notice>;
  }

  return (
    <section>
      <div className="mb-5"><FinanceNavigation /></div>
      <header className="hidden flex-col gap-4 lg:flex-row lg:items-end lg:justify-between lg:flex">
        <div>
          <p className="text-sm font-medium text-orange-800">Laporan &amp; Analitik</p>
          <h1 className="mt-1 text-2xl font-bold">Laporan Laba Rugi</h1>
          <p className="mt-2 text-sm text-stone-500">Ringkasan pendapatan, HPP, biaya operasional, dan biaya waste/staff meal.</p>
        </div>
        <button type="button" onClick={() => void exportCsv()} disabled={exporting || !report} className={operationButtonClass}>
          {exporting ? "Menyiapkan CSV..." : "Export CSV"}
        </button>
      </header>

      {error && <Notice error>{error}</Notice>}
      <div className="mt-3 grid gap-3 rounded-xl border border-stone-200 bg-white p-3 sm:grid-cols-2 sm:items-end sm:p-4 lg:mt-6">
        {user.role === "Owner" && <BranchSelect branches={branches} value={branchId} onChange={setBranchId} allowAll />}
        <label className="text-xs font-semibold text-stone-700 sm:text-sm">Periode laporan
          <input type="month" value={startDate.slice(0, 7)} onChange={(event) => selectMonth(event.target.value)} className={operationInputClass} />
        </label>
      </div>

      {loading && !report ? <div className="mt-6 h-64 animate-pulse rounded-xl bg-white" /> : report ? (
        <>
          {report.uncostedOrderCount > 0 && <Notice error>{report.uncostedOrderCount} transaksi memakai produk tanpa resep. HPP dan laba pada periode ini belum lengkap; lengkapi resep produk untuk pencatatan stok dan HPP berikutnya.</Notice>}
          <div className="mt-4 flex flex-wrap items-center justify-between gap-2 text-sm text-stone-500">
            <span>Periode: {formatReportDate(report.startDate)} – {formatReportDate(report.endDate)}</span>
            <span>{report.branchId ? "Cabang terpilih" : "Konsolidasi semua cabang"}</span>
          </div>
          <div className="mt-4 grid grid-cols-2 gap-2 sm:gap-3 xl:grid-cols-4">
            <SummaryCard label="Pendapatan" value={report.revenue} />
            <SummaryCard label="Laba kotor" value={report.grossProfit} />
            <SummaryCard label="Laba bersih" value={report.netProfit} emphasis />
            <SummaryCard label="Margin kotor" value={report.grossMarginPercentage} suffix="%" />
          </div>

          <div className="mt-6 overflow-hidden rounded-xl border border-stone-200 bg-white">
            <h2 className="border-b border-stone-100 px-5 py-4 font-semibold">Ringkasan laba rugi</h2>
            <div className="divide-y divide-stone-100">
              <FinancialLine label="Pendapatan bersih (pesanan selesai)" value={report.revenue} />
              <FinancialLine label="HPP (COGS)" value={-report.totalCogs} />
              <FinancialLine label="Laba kotor" value={report.grossProfit} strong />
              <FinancialLine label="Biaya operasional" value={-report.operatingExpenses} />
              <FinancialLine label="Waste / Staff Meal" value={-report.wasteAndStaffMealCost} />
              <FinancialLine label="Laba bersih" value={report.netProfit} strong emphasis />
            </div>
          </div>

          <div className="mt-6 grid gap-5 lg:grid-cols-2">
            <BreakdownTable
              title="Pendapatan per channel"
              columns={["Channel", "Transaksi", "Pendapatan"]}
              rows={report.revenueByOrderType.map((item) => [item.orderType.replaceAll("_", " "), String(item.orderCount), formatCurrency(item.revenue)])}
            />
            <BreakdownTable
              title="Pendapatan per metode pembayaran"
              columns={["Metode", "Transaksi", "Pendapatan"]}
              rows={report.revenueByPaymentMethod.map((item) => [item.paymentMethod.replaceAll("_", " "), String(item.orderCount), formatCurrency(item.revenue)])}
            />
            <BreakdownTable
              title="Biaya operasional per kategori"
              columns={["Kategori", "Jumlah"]}
              rows={report.expensesByCategory.map((item) => [item.category, formatCurrency(item.amount)])}
            />
            <BreakdownTable
              title="Biaya waste / staff meal"
              columns={["Jenis mutasi", "Jumlah"]}
              rows={report.stockCostsByMovementType.map((item) => [item.movementType.replaceAll("_", " "), formatCurrency(item.cost)])}
            />
          </div>

          <section className="mt-6 overflow-hidden rounded-xl border border-stone-200 bg-white">
            <h2 className="px-5 py-4 font-semibold">Ringkasan penjualan harian per cabang</h2>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[650px] text-left text-sm">
                <thead className="bg-stone-50 text-xs uppercase text-stone-500"><tr><th className="px-4 py-3">Tanggal</th><th className="px-4 py-3">Cabang</th><th className="px-4 py-3 text-right">Transaksi</th><th className="px-4 py-3 text-right">Omzet</th></tr></thead>
                <tbody className="divide-y divide-stone-100">
                  {report.dailySalesSummary.length === 0 ? <tr><td colSpan={4} className="px-4 py-10 text-center text-stone-500">Tidak ada transaksi pada periode ini.</td></tr> : report.dailySalesSummary.map((item) => (
                    <tr key={`${item.date}:${item.branchId}`}><td className="px-4 py-3">{formatReportDate(item.date)}</td><td className="px-4 py-3">{item.branchName}</td><td className="px-4 py-3 text-right">{item.orderCount}</td><td className="px-4 py-3 text-right font-medium">{formatCurrency(item.revenue)}</td></tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </>
      ) : !loading ? (
        <p className="mt-6 rounded-xl bg-white p-10 text-center text-sm text-stone-500">Laporan belum dapat dimuat.</p>
      ) : null}
    </section>
  );
}

function SummaryCard({
  label,
  value,
  suffix = "",
  emphasis = false,
}: {
  label: string;
  value: number;
  suffix?: string;
  emphasis?: boolean;
}) {
  const formatted = suffix === "%"
    ? `${value.toLocaleString("id-ID", { maximumFractionDigits: 2 })}${suffix}`
    : formatCurrency(value);
  return <div className={`rounded-xl border p-5 ${emphasis ? "border-green-200 bg-green-50" : "border-stone-200 bg-white"}`}><p className="text-sm text-stone-500">{label}</p><p className={`mt-2 text-2xl font-bold ${emphasis ? "text-green-900" : ""}`}>{formatted}</p></div>;
}

function FinancialLine({ label, value, strong = false, emphasis = false }: { label: string; value: number; strong?: boolean; emphasis?: boolean }) {
  return <div className={`flex justify-between gap-4 px-5 py-3 text-sm ${strong ? "font-bold" : ""} ${emphasis ? "bg-green-50 text-green-900" : ""}`}><span>{label}</span><span>{formatCurrency(value)}</span></div>;
}

function BreakdownTable({ title, columns, rows }: { title: string; columns: string[]; rows: string[][] }) {
  return (
    <section className="overflow-hidden rounded-xl border border-stone-200 bg-white">
      <h2 className="px-5 py-4 font-semibold">{title}</h2>
      <div className="overflow-x-auto">
        <table className="w-full min-w-[360px] text-left text-sm">
          <thead className="bg-stone-50 text-xs uppercase text-stone-500"><tr>{columns.map((column, index) => <th key={column} className={`px-4 py-3 ${index > 0 ? "text-right" : ""}`}>{column}</th>)}</tr></thead>
          <tbody className="divide-y divide-stone-100">
            {rows.map((row) => <tr key={row[0]}>{row.map((cell, index) => <td key={`${row[0]}-${index}`} className={`px-4 py-3 ${index === 0 ? "font-medium" : "text-right"}`}>{cell}</td>)}</tr>)}
          </tbody>
        </table>
      </div>
    </section>
  );
}
