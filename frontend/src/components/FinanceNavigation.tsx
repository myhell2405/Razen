"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

const financePages = [
  { href: "/reports", label: "Laporan Penjualan" },
  { href: "/expenses", label: "Laporan Pengeluaran" },
  { href: "/reports/profit-loss", label: "Laba Rugi" },
];

export default function FinanceNavigation() {
  const pathname = usePathname();

  return (
    <nav aria-label="Menu Keuangan" className="grid grid-cols-3 gap-1 rounded-xl bg-white p-1">
      {financePages.map((page) => {
        const active = pathname === page.href;
        return (
          <Link
            key={page.href}
            href={page.href}
            aria-current={active ? "page" : undefined}
            className={`rounded-lg px-2 py-2.5 text-center text-[10px] font-semibold transition sm:text-xs ${active ? "bg-[#bf111b] text-white" : "text-stone-600 hover:bg-stone-100"}`}
          >
            {page.label}
          </Link>
        );
      })}
    </nav>
  );
}
