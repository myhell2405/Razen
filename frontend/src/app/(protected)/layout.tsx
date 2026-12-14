"use client";

import Link from "next/link";
import Image from "next/image";
import { useRouter, usePathname } from "next/navigation";
import { Suspense, createContext, useContext, useEffect, useMemo, useState, useSyncExternalStore } from "react";
import {
  AUTH_EXPIRED_EVENT,
  ACTIVE_BRANCH_CHANGED_EVENT,
  clearSession,
  getActiveBranchId,
  getHomePath,
  getRoleLabel,
  getSerializedUserSnapshot,
  readSession,
  setActiveBranchId,
  SESSION_CHANGED_EVENT,
  type AuthenticatedUser,
  type UserRole,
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

function getServerUser(): null {
  return null;
}

export function useSession(): SessionContextValue {
  const context = useContext(SessionContext);
  if (!context) throw new Error("useSession must be used inside the protected layout.");
  return context;
}

type NavigationLink = { href: string; label: string; roles?: readonly UserRole[] };
type NavigationGroup = { label: string; links: NavigationLink[] };

const cashierRoles: readonly UserRole[] = ["Employee"];
const managerRoles: readonly UserRole[] = ["Admin"];
const ownerRoles: readonly UserRole[] = ["Owner"];
const inventoryDataRoles: readonly UserRole[] = ["Admin"];
const managementLinks: NavigationLink[] = [
  { href: "/users", label: "Pengguna", roles: ownerRoles },
  { href: "/branches", label: "Cabang", roles: ownerRoles },
  { href: "/products", label: "Menu", roles: managerRoles },
  { href: "/categories", label: "Kategori", roles: managerRoles },
];

const ownerNavigationGroups: NavigationGroup[] = [
  {
    label: "Dashboard",
    links: [{ href: "/dashboard", label: "Dashboard", roles: ownerRoles }],
  },
  {
    label: "Keuangan",
    links: [
      { href: "/reports", label: "Laporan Penjualan", roles: ownerRoles },
      { href: "/expenses", label: "Laporan Pengeluaran", roles: ownerRoles },
      { href: "/reports/profit-loss", label: "Laba Rugi", roles: ownerRoles },
    ],
  },
];

const navigationGroups: NavigationGroup[] = [
  {
    label: "Dashboard",
    links: [
      { href: "/dashboard", label: "Dashboard Kasir", roles: cashierRoles },
      { href: "/dashboard", label: "Dashboard Manajer", roles: managerRoles },
      { href: "/dashboard", label: "Ringkasan usaha", roles: ownerRoles },
    ],
  },
  {
    label: "Kasir",
    links: [
      { href: "/pos", label: "Mulai transaksi", roles: cashierRoles },
      { href: "/orders", label: "Riwayat penjualan", roles: cashierRoles },
      { href: "/shifts", label: "Sif kasir", roles: cashierRoles },
    ],
  },
  {
    label: "Inventori",
    links: [
      { href: "/stocks", label: "Lihat stok bahan", roles: managerRoles },
      { href: "/purchases", label: "Catat pembelian", roles: managerRoles },
      { href: "/stocks/waste", label: "Catat bahan rusak atau terpakai", roles: managerRoles },
      { href: "/stocks/transfers", label: "Kirim stok ke cabang lain", roles: managerRoles },
      { href: "/raw-materials", label: "Bahan baku", roles: inventoryDataRoles },
      { href: "/units", label: "Satuan", roles: inventoryDataRoles },
      { href: "/stocks/opname", label: "Hitung stok", roles: managerRoles },
    ],
  },
  {
    label: "Accounting",
    links: [
      { href: "/expenses", label: "Pengeluaran", roles: ownerRoles },
      { href: "/reports", label: "Ringkasan accounting", roles: ownerRoles },
      { href: "/reports/profit-loss", label: "Laba rugi", roles: ownerRoles },
      { href: "/reports/audit", label: "Audit selisih", roles: ownerRoles },
    ],
  },
];

const roleRoutes: Record<UserRole, readonly string[]> = {
  Employee: ["/dashboard", "/pos", "/orders", "/shifts"],
  Admin: ["/dashboard", "/stocks", "/purchases", "/stocks/opname", "/stocks/waste", "/stocks/transfers", "/raw-materials", "/units", "/products", "/categories"],
  Owner: ["/dashboard", "/expenses", "/reports", "/branches", "/users", "/products", "/categories"],
};

function hasPageAccess(role: UserRole, branchId: string | null, pathname: string): boolean {
  if (role !== "Owner" && !branchId) return false;
  return roleRoutes[role].some((route) =>
    pathname === route || pathname.startsWith(`${route}/`),
  );
}

function ProtectedLayoutContent({ children }: { children: React.ReactNode }) {
  const serializedUser = useSyncExternalStore(subscribeToSession, getSerializedUserSnapshot, getServerUser);
  const router = useRouter();
  const pathname = usePathname();
  const [mobileMenu, setMobileMenu] = useState({ open: false, path: "" });
  const mobileMenuOpen = mobileMenu.open && mobileMenu.path === pathname;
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
    if (!serializedUser) return;
    const session = readSession();
    if (!session) {
      router.replace("/login");
      return;
    }
    const remainingMs = Date.parse(session.expiresAt) - Date.now();
    const timeout = window.setTimeout(() => {
      clearSession();
      router.replace("/login");
    }, Math.max(0, remainingMs));
    return () => window.clearTimeout(timeout);
  }, [router, serializedUser]);

  useEffect(() => {
    if (user && !hasPageAccess(user.role, user.branchId, pathname)) {
      router.replace(getHomePath(user.role));
    }
  }, [pathname, router, user]);

  useEffect(() => {
    const expireSession = () => {
      clearSession();
      router.replace("/login");
    };
    window.addEventListener(AUTH_EXPIRED_EVENT, expireSession);
    return () => window.removeEventListener(AUTH_EXPIRED_EVENT, expireSession);
  }, [router]);

  const logout = () => {
    clearSession();
    router.replace("/login");
  };
  const groupsForRole = user?.role === "Owner" ? ownerNavigationGroups : navigationGroups;
  const visibleGroups = groupsForRole
    .map((group) => ({
      ...group,
      links: group.links.filter((link) =>
        Boolean(user && link.roles?.includes(user.role)),
      ),
    }))
    .filter((group) => group.links.length > 0);
  const visibleManagementLinks = managementLinks.filter((link) =>
    Boolean(user && link.roles?.includes(user.role)),
  );
  const managementGroupLabel = user?.role === "Admin" ? "Produk" : "Pengaturan";
  const pathSegments = pathname.split("/").filter(Boolean);
  const pageTitle = pathname === "/dashboard" ? "Beranda"
    : pathname === "/pos" ? "Penjualan"
      : pathname === "/orders" ? "Transaksi"
        : pathname === "/reports" ? "Laporan"
          : pathname.startsWith("/reports/profit-loss") ? "Laporan Keuangan"
              : pathname === "/expenses" ? "Biaya"
        : pathname.startsWith("/stocks") ? "Persediaan"
                  : pathname.startsWith("/raw-materials") ? "Bahan baku"
                    : pathname === "/units" ? "Satuan"
                  : pathname === "/shifts" ? "Sif Kasir"
                    : pathname === "/purchases" ? "Pembelian"
                      : pathSegments[pathSegments.length - 1]?.replaceAll("-", " ").replace(/\b\w/g, (letter) => letter.toUpperCase()) ?? "Razen";

  if (!user) {
    return (
      <main className="grid min-h-screen place-items-center bg-[#f7f7f8] text-sm text-stone-500">
        Memeriksa sesi...
      </main>
    );
  }

  if (!user.branchId && user.role !== "Owner") {
    return (
      <main className="grid min-h-screen place-items-center bg-[#f7f7f8] p-6 text-center">
        <div>
          <h1 className="text-xl font-bold text-stone-900">Cabang belum ditetapkan</h1>
          <p className="mt-2 text-sm text-stone-600">Hubungi Owner untuk menetapkan cabang pada akun Anda.</p>
        </div>
      </main>
    );
  }

  if (!hasPageAccess(user.role, user.branchId, pathname)) {
    return (
      <main className="grid min-h-screen place-items-center bg-[#f7f7f8] p-6 text-center">
        <div>
          <h1 className="text-xl font-bold text-stone-900">Halaman ini tidak tersedia untuk akun {getRoleLabel(user.role)}</h1>
          <p className="mt-2 text-sm text-stone-600">Gunakan menu yang tersedia untuk membuka fitur akun Anda.</p>
          <Link href={getHomePath(user.role)} className="mt-5 inline-flex rounded-lg bg-orange-700 px-4 py-2 text-sm font-semibold text-white">
            Kembali ke halaman utama
          </Link>
        </div>
      </main>
    );
  }

  return (
    <SessionContext.Provider value={{ user, logout }}>
      <div className="min-h-screen bg-[#f7f7f8] text-stone-900">
        <aside className="fixed inset-y-0 left-0 z-20 hidden w-[17rem] flex-col border-r border-stone-200 bg-white lg:flex">
          <Link href={getHomePath(user.role)} className="flex items-center gap-3 border-b border-stone-100 px-6 py-5">
            <span className="grid h-11 w-11 place-items-center rounded-2xl bg-[#bf111b] text-xl font-black text-white shadow-sm shadow-red-900/20">R</span>
            <span>
              <span className="block text-lg font-black tracking-tight text-stone-900">RAZEN</span>
              <span className="block text-[10px] font-semibold uppercase tracking-[0.16em] text-stone-400">Manajemen restoran</span>
            </span>
          </Link>
          <Suspense fallback={<nav aria-label="Navigasi utama" className="flex-1" />}>
            <DesktopNavigation groups={visibleGroups} managementLinks={visibleManagementLinks} managementGroupLabel={managementGroupLabel} canManage={visibleManagementLinks.length > 0} />
          </Suspense>
          <div className="border-t border-stone-100 p-4">
            <div className="flex items-center gap-3 rounded-xl bg-stone-50 p-3">
              <span className="grid h-10 w-10 shrink-0 place-items-center rounded-full bg-[#ffe4e6] text-sm font-bold text-[#a90f19]">
                {user.fullName.slice(0, 1).toUpperCase()}
              </span>
              <div className="min-w-0 flex-1">
                <p className="truncate text-sm font-semibold">{user.fullName}</p>
                <p className="mt-0.5 text-xs text-stone-500">{getRoleLabel(user.role)}</p>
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
              <div className="hidden text-sm font-medium text-stone-500 lg:block">Sistem Operasional <span className="mx-1.5 text-stone-300">/</span>{user.role === "Owner" ? <span className="text-stone-800">Semua cabang</span> : user.role === "Admin" && (user.branchIds?.length ?? 0) > 1 ? <ManagerBranchSwitcher user={user} /> : <span className="text-stone-800">{user.branchName ?? "Cabang ditetapkan"}</span>}</div>
              <div className="ml-auto flex items-center gap-3">
                <div className="text-right">
                  <p className="text-sm font-semibold text-stone-800">{user.fullName}</p>
                <p className="text-xs text-stone-500">{getRoleLabel(user.role)}</p>
                </div>
              </div>
            </div>
            <div className="relative flex h-14 items-center justify-between bg-[#bf111b] px-4 text-white lg:hidden">
              <button type="button" onClick={() => setMobileMenu({ open: !mobileMenuOpen, path: pathname })} aria-label={mobileMenuOpen ? "Tutup navigasi" : "Buka navigasi"} aria-expanded={mobileMenuOpen} className="grid h-10 w-10 place-items-center rounded-lg hover:bg-white/10">
                <MenuGlyph open={mobileMenuOpen} />
              </button>
              {pathname === getHomePath(user.role) ? (
                <Image src="/razen-logo-header.png" alt="Ayam Geprek Razen" width={180} height={48} className="h-10 w-[150px] object-contain" priority />
              ) : (
                <div className="min-w-0 text-center">
                  <h1 className="truncate text-lg font-bold capitalize">{pageTitle}</h1>
                  {user.role === "Admin" && (user.branchIds?.length ?? 0) > 1
                    ? <ManagerActiveBranchName user={user} />
                    : user.role !== "Owner" && <p className="truncate text-[10px] leading-tight text-white/80">{user.branchName ?? "Cabang ditetapkan"}</p>}
                </div>
              )}
              <span className="grid h-9 w-9 place-items-center rounded-full bg-white/15 text-sm font-bold">{user.fullName.slice(0, 1).toUpperCase()}</span>
            </div>
          </header>
          {mobileMenuOpen && (
            <div className="fixed inset-0 z-40 lg:hidden" onClick={() => setMobileMenu({ open: false, path: pathname })}>
              <div role="region" aria-label="Menu navigasi" className="absolute left-3 top-[4.5rem] max-h-[calc(100dvh-6rem)] w-[min(94vw,420px)] overflow-y-auto rounded-2xl border border-stone-200 bg-white p-4 shadow-2xl" onClick={(event) => event.stopPropagation()}>
                <div className="mb-4 flex items-center justify-between border-b border-stone-100 pb-3">
                  <div><p className="font-black text-[#bf111b]">AYAM GEPREK RAZEN</p><p className="mt-1 text-xs text-stone-500">{user.fullName} | {getRoleLabel(user.role)}</p></div>
                  <button type="button" onClick={() => setMobileMenu({ open: false, path: pathname })} aria-label="Tutup navigasi" className="grid h-9 w-9 place-items-center rounded-lg text-stone-500 hover:bg-stone-100"><MenuGlyph open /></button>
                </div>
                {user.role === "Admin" && (user.branchIds?.length ?? 0) > 1 && <ManagerBranchSwitcher user={user} compact />}
                <GroupedNavigation groups={[...visibleGroups, ...(visibleManagementLinks.length > 0 ? [{ label: managementGroupLabel, links: visibleManagementLinks }] : [])]} pathname={pathname} onNavigate={() => setMobileMenu({ open: false, path: pathname })} mobile />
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

export default function ProtectedLayout({ children }: { children: React.ReactNode }) {
  return (
    <Suspense fallback={
      <main className="grid min-h-screen place-items-center bg-[#f7f7f8] text-sm text-stone-500">
        Memuat halaman...
      </main>
    }>
      <ProtectedLayoutContent>{children}</ProtectedLayoutContent>
    </Suspense>
  );
}

function subscribeToActiveBranch(callback: () => void) {
  window.addEventListener(ACTIVE_BRANCH_CHANGED_EVENT, callback);
  window.addEventListener("storage", callback);
  return () => {
    window.removeEventListener(ACTIVE_BRANCH_CHANGED_EVENT, callback);
    window.removeEventListener("storage", callback);
  };
}

function ManagerBranchSwitcher({ user, compact = false }: { user: AuthenticatedUser; compact?: boolean }) {
  const branchIds = user.branchIds?.length ? user.branchIds : user.branchId ? [user.branchId] : [];
  const branchNames = user.branchNames?.length ? user.branchNames : user.branchName ? [user.branchName] : [];
  const branchId = useSyncExternalStore(
    subscribeToActiveBranch,
    () => getActiveBranchId(user),
    () => user.branchId ?? "",
  );
  return (
    <label className={`inline-flex items-center gap-2 ${compact ? "mb-4 w-full rounded-lg bg-stone-50 px-3 py-2 text-xs font-semibold text-stone-700" : "text-stone-800"}`}>
      <span className={compact ? "shrink-0" : ""}>Cabang aktif</span>
      <select value={branchId} onChange={(event) => setActiveBranchId(user, event.target.value)} aria-label="Pilih cabang aktif" className={`rounded-md border border-stone-200 bg-white px-2 py-1.5 text-sm font-semibold ${compact ? "min-w-0 flex-1" : "max-w-56"}`}>
        {branchIds.map((id, index) => <option key={id} value={id}>{branchNames[index] ?? `Cabang ${index + 1}`}</option>)}
      </select>
    </label>
  );
}

function ManagerActiveBranchName({ user }: { user: AuthenticatedUser }) {
  const branchId = useSyncExternalStore(
    subscribeToActiveBranch,
    () => getActiveBranchId(user),
    () => user.branchId ?? "",
  );
  const branchIds = user.branchIds?.length ? user.branchIds : user.branchId ? [user.branchId] : [];
  const branchNames = user.branchNames?.length ? user.branchNames : user.branchName ? [user.branchName] : [];
  const activeIndex = branchIds.indexOf(branchId);
  return <p className="truncate text-[10px] leading-tight text-white/80">{branchNames[activeIndex] ?? "Cabang ditetapkan"}</p>;
}

function DesktopNavigation({
  groups,
  managementLinks: settingsLinks,
  managementGroupLabel,
  canManage,
}: {
  groups: NavigationGroup[];
  managementLinks: NavigationLink[];
  managementGroupLabel: string;
  canManage: boolean;
}) {
  const pathname = usePathname();
  return (
    <div className="flex-1 overflow-y-auto px-4 py-6">
      <GroupedNavigation groups={[...groups, ...(canManage ? [{ label: managementGroupLabel, links: settingsLinks }] : [])]} pathname={pathname} />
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
