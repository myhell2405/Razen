"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { useSession } from "@/app/(protected)/layout";
import {
  BranchSelect,
  Notice,
  formatCurrency,
  formatDate,
  formatQuantity,
  getInventoryError,
} from "@/components/InventoryCommon";
import { getLocalDateInputValue, operationInputClass, useOperationalBranches } from "@/components/OperationsCommon";
import {
  formatReportDate,
  getMonthStartInputValue,
  type DiscrepanciesReport,
} from "@/lib/reports";
import api from "@/lib/api";

export default function ReportAuditPage() {
  const { user } = useSession();
  const router = useRouter();
  const canViewFinancials = user.role === "Owner" || user.role === "Admin";
  const { branches } = useOperationalBranches(canViewFinancials);
  const [branchId, setBranchId] = useState(user.branchId ?? "");
  const [startDate, setStartDate] = useState(getMonthStartInputValue());
  const [endDate, setEndDate] = useState(getLocalDateInputValue());
  const [report, setReport] = useState<DiscrepanciesReport | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!canViewFinancials) {
      router.replace("/dashboard");
      return;
    }
    let active = true;
    const params: Record<string, string> = { startDate, endDate };
    if (branchId) params.branchId = branchId;
    api.get<DiscrepanciesReport>("/reports/discrepancies", { params })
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

  if (!canViewFinancials) {
    return <Notice error>Audit selisih hanya tersedia untuk Owner dan Admin.</Notice>;
  }

  return (
    <section>
      <header>
        <p className="text-sm font-medium text-orange-800">Laporan &amp; Analitik</p>
        <h1 className="mt-1 text-2xl font-bold">Audit Selisih</h1>
        <p className="mt-2 max-w-2xl text-sm text-stone-500">Tinjau selisih kas saat penutupan shift serta selisih fisik dan sistem dari stok opname.</p>
      </header>
      {error && <Notice error>{error}</Notice>}
      <div className="mt-6 grid gap-3 rounded-xl border border-stone-200 bg-white p-4 sm:grid-cols-3 sm:items-end">
        <BranchSelect branches={branches} value={branchId} onChange={setBranchId} allowAll />
        <label className="text-sm font-medium text-stone-700">Dari tanggal
          <input type="date" value={startDate} max={endDate} onChange={(event) => setStartDate(event.target.value)} className={operationInputClass} />
        </label>
        <label className="text-sm font-medium text-stone-700">Sampai tanggal
          <input type="date" value={endDate} min={startDate} onChange={(event) => setEndDate(event.target.value)} className={operationInputClass} />
        </label>
      </div>
      {report && <p className="mt-4 text-xs text-stone-500">Periode {formatReportDate(report.startDate)} – {formatReportDate(report.endDate)}</p>}

      <section className="mt-6">
        <div className="flex items-end justify-between gap-3">
          <div><h2 className="text-lg font-semibold">Selisih kas shift</h2><p className="mt-1 text-sm text-stone-500">Shift tertutup dengan kas aktual yang berbeda dari kas harapan.</p></div>
          <span className="rounded-full bg-amber-100 px-3 py-1 text-sm font-semibold text-amber-900">{report?.shiftCashDiscrepancies.length ?? 0}</span>
        </div>
        <div className="mt-3 overflow-hidden rounded-xl border border-stone-200 bg-white">
          {loading && !report ? <p className="px-5 py-10 text-center text-sm text-stone-500">Memuat audit...</p> : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[900px] text-left text-sm">
                <thead className="bg-stone-50 text-xs uppercase text-stone-500"><tr>{!branchId && <th className="px-4 py-3">Cabang</th>}<th className="px-4 py-3">Waktu tutup</th><th className="px-4 py-3">Kasir</th><th className="px-4 py-3 text-right">Harapan</th><th className="px-4 py-3 text-right">Aktual</th><th className="px-4 py-3 text-right">Selisih</th><th className="px-4 py-3">Catatan</th></tr></thead>
                <tbody className="divide-y divide-stone-100">
                  {!report || report.shiftCashDiscrepancies.length === 0 ? <tr><td colSpan={!branchId ? 7 : 6} className="px-4 py-10 text-center text-stone-500">Tidak ada selisih kas pada periode ini.</td></tr> : report.shiftCashDiscrepancies.map((item) => (
                    <tr key={item.shiftId}>
                      {!branchId && <td className="px-4 py-3">{item.branchName}</td>}
                      <td className="whitespace-nowrap px-4 py-3">{formatDate(item.closedAt)}</td>
                      <td className="px-4 py-3">{item.closedByUserName ?? item.openedByUserName}</td>
                      <td className="px-4 py-3 text-right">{formatCurrency(item.expectedCash)}</td>
                      <td className="px-4 py-3 text-right">{formatCurrency(item.actualCash)}</td>
                      <td className={`px-4 py-3 text-right font-semibold ${item.cashDifference < 0 ? "text-red-700" : "text-amber-800"}`}>{formatCurrency(item.cashDifference)}</td>
                      <td className="px-4 py-3">{item.notes ?? "—"}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </section>

      <section className="mt-8">
        <div className="flex items-end justify-between gap-3">
          <div><h2 className="text-lg font-semibold">Selisih stok opname</h2><p className="mt-1 text-sm text-stone-500">Bahan dengan perbedaan antara saldo sistem dan hasil hitung fisik.</p></div>
          <span className="rounded-full bg-amber-100 px-3 py-1 text-sm font-semibold text-amber-900">{report?.stockOpnameDiscrepancies.length ?? 0}</span>
        </div>
        <div className="mt-3 overflow-hidden rounded-xl border border-stone-200 bg-white">
          {loading && !report ? <p className="px-5 py-10 text-center text-sm text-stone-500">Memuat audit...</p> : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[1050px] text-left text-sm">
                <thead className="bg-stone-50 text-xs uppercase text-stone-500"><tr>{!branchId && <th className="px-4 py-3">Cabang</th>}<th className="px-4 py-3">Tanggal</th><th className="px-4 py-3">Bahan baku</th><th className="px-4 py-3 text-right">Sistem</th><th className="px-4 py-3 text-right">Fisik</th><th className="px-4 py-3 text-right">Selisih</th><th className="px-4 py-3">Alasan</th><th className="px-4 py-3">Pencatat</th></tr></thead>
                <tbody className="divide-y divide-stone-100">
                  {!report || report.stockOpnameDiscrepancies.length === 0 ? <tr><td colSpan={!branchId ? 8 : 7} className="px-4 py-10 text-center text-stone-500">Tidak ada selisih stok opname pada periode ini.</td></tr> : report.stockOpnameDiscrepancies.map((item, index) => (
                    <tr key={`${item.stockOpnameId}:${item.rawMaterialId}:${index}`}>
                      {!branchId && <td className="px-4 py-3">{item.branchName}</td>}
                      <td className="whitespace-nowrap px-4 py-3">{formatDate(item.opnameDate)}</td>
                      <td className="px-4 py-3 font-medium">{item.rawMaterialName}</td>
                      <td className="px-4 py-3 text-right">{formatQuantity(item.systemStock)} {item.unitName}</td>
                      <td className="px-4 py-3 text-right">{formatQuantity(item.physicalStock)} {item.unitName}</td>
                      <td className={`px-4 py-3 text-right font-semibold ${item.difference < 0 ? "text-red-700" : "text-amber-800"}`}>{item.difference > 0 ? "+" : ""}{formatQuantity(item.difference)} {item.unitName}</td>
                      <td className="px-4 py-3">{item.reason}</td>
                      <td className="px-4 py-3">{item.userName}</td>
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
