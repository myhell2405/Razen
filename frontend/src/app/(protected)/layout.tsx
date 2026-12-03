"use client";

import Link from "next/link";
import Image from "next/image";
import { useRouter, usePathname } from "next/navigation";
import { Suspense, createContext, useContext, useEffect, useMemo, useState, useSyncExternalStore } from "react";
import {
  AUTH_EXPIRED_EVENT,
  clearSession,
  SESSION_CHANGED_EVENT,
  type AuthenticatedUser,
} from "@/lib/auth";

interface SessionContextValue {
  user: AuthenticatedUser;
  logout: () => void;
}

const SessionContext = createContext<SessionContextValue | null>(null);

function subscribeToSession(callback: () => void) {
  window.addEventListener("storage", callback);
  window.addEventListener(SESSION_CHANGED_EVENT, callback);
  return () => {
    window.removeEventListener("storage", callback);
    window.removeEventListener(SESSION_CHANGED_EVENT, callback);
  };
}

function getStoredUser(): string | null {
  return localStorage.getItem("razen.authenticatedUser");
}

function getServerUser(): null {
  return null;
}

export function useSession(): SessionContextValue {
  const context = useContext(SessionContext);
  if (!context) throw new Error("useSession must be used inside the protected layout.");
  return context;
}

type NavigationLink = { href: string; label: string };
type NavigationGroup = { label: string; links: NavigationLink[] };

const managementLinks: NavigationLink[] = [
  { href: "/branches", label: "Cabang" },
  { href: "/users", label: "Pengguna" },
];

const navigationGroups: NavigationGroup[] = [
  {
    label: "Dashboard",
    links: [{ href: "/dashboard", label: "Dashboard" }],
  },
  {
    label: "Operasional",
    links: [
      { href: "/pos", label: "Kasir POS" },
      { href: "/orders", label: "Transaksi penjualan" },
      { href: "/shifts", label: "Shift kasir" },
      { href: "/expenses", label: "Pengeluaran" },
    ],
  },
  {
    label: "Inventori",
    links: [
      { href: "/stocks", label: "Monitoring stok" },
      { href: "/purchases", label: "Pembelian" },
      { href: "/stocks/opname", label: "Stok opname" },
      { href: "/stocks/waste", label: "Barang rusak / konsumsi" },
      { href: "/stocks/transfers", label: "Transfer antarcabang" },
    ],
  },
  {
    label: "Data master",
    links: [
      { href: "/products", label: "Master produk" },
      { href: "/categories", label: "Kategori produk" },
      { href: "/raw-materials", label: "Bahan baku" },
      { href: "/units", label: "Satuan" },
    ],
  },
  {
    label: "Laporan",
    links: [
      { href: "/reports", label: "Ringkasan laporan" },
      { href: "/reports/profit-loss", label: "Laporan laba rugi" },
      { href: "/reports/audit", label: "Audit selisih" },
    ],
  },
];

export default function ProtectedLayout({ children }: LayoutProps<"/">) {
  const serializedUser = useSyncExternalStore(subscribeToSession, getStoredUser, getServerUser);
  const router = useRouter();
  const pathname = usePathname();
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const user = useMemo(() => {
    if (!serializedUser) return null;
    try {
      return JSON.parse(serializedUser) as AuthenticatedUser;
    } catch {
      return null;
    }
  }, [serializedUser]);

  useEffect(() => {
    if (!user) {
      router.replace("/login");
    }
  }, [router, user]);

  useEffect(() => {
    const expireSession = () => {
      clearSession();
      router.replace("/login");
    };
    window.addEventListener(AUTH_EXPIRED_EVENT, expireSession);
    return () => window.removeEventListener(AUTH_EXPIRED_EVENT, expireSession);
  }, [router]);

  useEffect(() => setMobileMenuOpen(false), [pathname]);

  const logout = () => {
    clearSession();
    router.replace("/login");
  };
  const canManage = user?.role === "Owner" || user?.role === "Admin";
  const visibleGroups = navigationGroups
    .map((group) => ({
      ...group,
      links: group.links.filter((link) =>
        canManage || !link.href.startsWith("/reports/") || link.href === "/dashboard",
      ),
    }))
    .filter((group) => group.links.length > 0);
  const pathSegments = pathname.split("/").filter(Boolean);
  const pageTitle = pathname === "/dashboard" ? "Beranda"
    : pathname === "/pos" ? "Penjualan"
      : pathname === "/orders" ? "Transaksi"
        : pathname === "/reports" ? "Laporan"
          : pathname.startsWith("/reports/profit-loss") ? "Laporan Keuangan"
              : pathname === "/expenses" ? "Biaya"
                : pathname.startsWith("/stocks") ? "Laporan Stok"
                  : pathname === "/shifts" ? "Shift Kasir"
                    : pathname === "/purchases" ? "Pembelian"
                      : pathSegments[pathSegments.length - 1]?.replaceAll("-", " ").replace(/\b\w/g, (letter) => letter.toUpperCase()) ?? "Razen";

  if (!user) {
    return (
      <main className="grid min-h-screen place-items-center bg-[#f7f7f8] text-sm text-stone-500">
        Memeriksa sesi...
      </main>
    );
  }

  return (
    <SessionContext.Provider value={{ user, logout }}>
      <div className="min-h-screen bg-[#f7f7f8] text-stone-900">
        <aside className="fixed inset-y-0 left-0 z-20 hidden w-[17rem] flex-col border-r border-stone-200 bg-white lg:flex">
          <Link href="/dashboard" className="flex items-center gap-3 border-b border-stone-100 px-6 py-5">
            <span className="grid h-11 w-11 place-items-center rounded-2xl bg-[#bf111b] text-xl font-black text-white shadow-sm shadow-red-900/20">R</span>
            <span>
              <span className="block text-lg font-black tracking-tight text-stone-900">RAZEN</span>
              <span className="block text-[10px] font-semibold uppercase tracking-[0.16em] text-stone-400">Manajemen restoran</span>
            </span>
          </Link>
          <Suspense fallback={<nav aria-label="Navigasi utama" className="flex-1" />}>
            <DesktopNavigation groups={visibleGroups} managementLinks={managementLinks} canManage={canManage} />
          </Suspense>
          <div className="border-t border-stone-100 p-4">
            <div className="flex items-center gap-3 rounded-xl bg-stone-50 p-3">
              <span className="grid h-10 w-10 shrink-0 place-items-center rounded-full bg-[#ffe4e6] text-sm font-bold text-[#a90f19]">
                {user.fullName.slice(0, 1).toUpperCase()}
              </span>
              <div className="min-w-0 flex-1">
                <p className="truncate text-sm font-semibold">{user.fullName}</p>
                <p className="mt-0.5 text-xs text-stone-500">{user.role}</p>
              </div>
            </div>
            <button
              type="button"
              onClick={logout}
              className="mt-3 w-full rounded-xl border border-stone-200 px-3 py-2.5 text-sm font-semibold text-stone-600 transition hover:border-red-200 hover:bg-red-50 hover:text-red-800"
            >
              Keluar
            </button>
          </div>
        </aside>

        <div className="lg:pl-[17rem]">
          <header className="sticky top-0 z-10 border-b border-stone-200/80 bg-white/95 shadow-sm shadow-stone-900/[0.02] backdrop-blur lg:bg-white">
            <div className="hidden h-[4.25rem] items-center justify-between px-4 sm:px-7 lg:flex">
              <div className="hidden text-sm font-medium text-stone-500 lg:block">Sistem Operasional <span className="mx-1.5 text-stone-300">/</span><span className="text-stone-800">Ayam Geprek Razen</span></div>
              <div className="ml-auto flex items-center gap-3">
                <div className="text-right">
                  <p className="text-sm font-semibold text-stone-800">{user.fullName}</p>
                  <p className="text-xs text-stone-500">{user.role}</p>
                </div>
              </div>
            </div>
            <div className="relative flex h-14 items-center justify-between bg-[#bf111b] px-4 text-white lg:hidden">
              <button type="button" onClick={() => setMobileMenuOpen((open) => !open)} aria-label={mobileMenuOpen ? "Tutup navigasi" : "Buka navigasi"} aria-expanded={mobileMenuOpen} className="grid h-10 w-10 place-items-center rounded-lg hover:bg-white/10">
                <MenuGlyph open={mobileMenuOpen} />
              </button>
              {pathname === "/dashboard" ? (
                <Image src="/razen-logo-header.png" alt="Ayam Geprek Razen" width={180} height={48} className="h-10 w-[150px] object-contain" priority />
              ) : (
                <h1 className="truncate text-lg font-bold capitalize">{pageTitle}</h1>
              )}
              <span className="grid h-9 w-9 place-items-center rounded-full bg-white/15 text-sm font-bold">{user.fullName.slice(0, 1).toUpperCase()}</span>
            </div>
          </header>
          {mobileMenuOpen && (
            <div className="fixed inset-0 z-40 lg:hidden" onClick={() => setMobileMenuOpen(false)}>
              <div role="region" aria-label="Menu navigasi" className="absolute left-3 top-[4.5rem] max-h-[calc(100dvh-6rem)] w-[min(94vw,420px)] overflow-y-auto rounded-2xl border border-stone-200 bg-white p-4 shadow-2xl" onClick={(event) => event.stopPropagation()}>
                <div className="mb-4 flex items-center justify-between border-b border-stone-100 pb-3">
                  <div><p className="font-black text-[#bf111b]">AYAM GEPREK RAZEN</p><p className="mt-1 text-xs text-stone-500">{user.fullName} | {user.role}</p></div>
                  <button type="button" onClick={() => setMobileMenuOpen(false)} aria-label="Tutup navigasi" className="grid h-9 w-9 place-items-center rounded-lg text-stone-500 hover:bg-stone-100"><MenuGlyph open /></button>
                </div>
                <GroupedNavigation groups={[...visibleGroups, ...(canManage ? [{ label: "Pengaturan", links: managementLinks }] : [])]} pathname={pathname} onNavigate={() => setMobileMenuOpen(false)} mobile />
                <button type="button" onClick={logout} className="mt-4 w-full rounded-lg border border-stone-200 px-3 py-2.5 text-left text-sm font-semibold text-stone-700">Keluar</button>
              </div>
            </div>
          )}
          <main className="mx-auto max-w-[1500px] p-4 pb-6 sm:px-7 sm:py-7 lg:px-9 lg:pb-7">{children}</main>
        </div>
      </div>
    </SessionContext.Provider>
  );
}

function DesktopNavigation({
  groups,
  managementLinks: settingsLinks,
  canManage,
}: {
  groups: NavigationGroup[];
  managementLinks: NavigationLink[];
  canManage: boolean;
}) {
  const pathname = usePathname();
  return (
    <div className="flex-1 overflow-y-auto px-4 py-6">
      <GroupedNavigation groups={[...groups, ...(canManage ? [{ label: "Pengaturan", links: settingsLinks }] : [])]} pathname={pathname} />
    </div>
  );
}

function GroupedNavigation({ groups, pathname, onNavigate, mobile = false }: { groups: NavigationGroup[]; pathname: string; onNavigate?: () => void; mobile?: boolean }) {
  const [expanded, setExpanded] = useState<Record<string, boolean>>({});
  const isActive = (href: string) => pathname === href || (href !== "/dashboard" && pathname.startsWith(`${href}/`));
  const linkClass = mobile
    ? "block rounded-lg px-3 py-2 text-xs font-medium transition"
    : "flex items-center gap-3 rounded-xl px-3 py-2.5 text-[13px] font-medium transition";

  return (
    <nav aria-label="Navigasi utama" className={mobile ? "flex flex-col gap-1" : "flex flex-col gap-2"}>
      {groups.map((group) => {
        const activeGroup = group.links.some((link) => isActive(link.href));
        const isOpen = expanded[group.label] ?? activeGroup;
        if (group.links.length === 1) {
          const link = group.links[0];
          const active = isActive(link.href);
          return <Link key={group.label} href={link.href} onClick={onNavigate} aria-current={active ? "page" : undefined} className={`${linkClass} ${mobile ? "font-semibold" : ""} ${active ? "bg-[#fff1f2] text-[#a90f19]" : "text-stone-700 hover:bg-stone-50"}`}>{group.label}</Link>;
        }
        return (
          <section key={group.label}>
            <button type="button" onClick={() => setExpanded((current) => ({ ...current, [group.label]: !isOpen }))} aria-expanded={isOpen} className={`flex w-full items-center justify-between rounded-lg text-left font-semibold transition hover:bg-stone-50 ${mobile ? "px-3 py-2.5 text-sm text-stone-800" : "px-3 py-2 text-[10px] uppercase tracking-[0.16em] text-stone-500"}`}>
              <span>{group.label}</span>
              <ChevronGlyph open={isOpen} />
            </button>
            {isOpen && <div className={`flex flex-col ${mobile ? "ml-2 border-l border-stone-200 pl-2" : "mt-1 gap-1 pl-2"}`}>
              {group.links.map((link) => {
                const active = isActive(link.href);
                return <Link key={link.href} href={link.href} onClick={onNavigate} aria-current={active ? "page" : undefined} className={`${linkClass} ${active ? "bg-[#fff1f2] text-[#a90f19]" : "text-stone-600 hover:bg-stone-50 hover:text-stone-950"}`}>{link.label}</Link>;
              })}
            </div>}
          </section>
        );
      })}
    </nav>
  );
}

function MenuGlyph({ open }: { open: boolean }) {
  return <svg aria-hidden="true" viewBox="0 0 24 24" className="h-6 w-6" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round"><path d={open ? "m6 6 12 12M18 6 6 18" : "M4 6h16M4 12h16M4 18h16"} /></svg>;
}

function ChevronGlyph({ open }: { open: boolean }) {
  return <svg aria-hidden="true" viewBox="0 0 20 20" className={`h-4 w-4 transition-transform ${open ? "rotate-180" : ""}`} fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round"><path d="m5 7.5 5 5 5-5" /></svg>;
}
