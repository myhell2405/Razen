"use client";

import Link from "next/link";
import Image from "next/image";
import { useEffect, useMemo, useState } from "react";
import { useSession } from "@/app/(protected)/layout";
import {
  BranchSelect,
  Notice,
  formatCurrency,
  getInventoryError,
} from "@/components/InventoryCommon";
import { operationButtonClass, operationInputClass, useOperationalBranches } from "@/components/OperationsCommon";
import api from "@/lib/api";

interface Product {
  id: string;
  categoryId: string;
  categoryName: string;
  name: string;
  price: number;
  isActive: boolean;
}

interface Category {
  id: string;
  name: string;
  isActive: boolean;
}

interface DailyShift {
  id: string;
  status: "OPEN" | "CLOSED";
}

interface OrderItem {
  productId: string;
  productName: string;
  quantity: number;
  unitPrice: number;
  subtotal: number;
}

interface Order {
  id: string;
  orderNumber: string;
  orderType: string;
  paymentMethod: string;
  subtotal: number;
  discountAmount: number;
  totalAmount: number;
  paidAmount: number;
  changeAmount: number;
  hasStockWarning: boolean;
  items: OrderItem[];
  createdAt: string;
}

const orderTypes = ["DINE_IN", "TAKE_AWAY", "GOFOOD", "GRABFOOD", "SHOPEEFOOD"];
const paymentMethods = [
  { value: "CASH", label: "Tunai", icon: "▣" },
  { value: "QRIS", label: "QRIS", icon: "▦" },
  { value: "ONLINE_PLATFORM", label: "Transfer / online", icon: "▤" },
];

function getProductImage(productName: string): string {
  const name = productName.toLocaleLowerCase();
  if (name.includes("teh")) return "/menu-es-teh.jpg";
  if (name.includes("bbq")) return "/menu-ayam-bbq.jpg";
  if (name.includes("keju")) return "/menu-ayam-keju.jpg";
  if (name.includes("sambal")) return "/menu-ayam-sambal-merah.jpg";
  return "/menu-ayam-original.jpg";
}

function isNotFound(error: unknown): boolean {
  return typeof error === "object"
    && error !== null
    && "response" in error
    && typeof error.response === "object"
    && error.response !== null
    && "status" in error.response
    && error.response.status === 404;
}

export default function PosPage() {
  const { user } = useSession();
  const canViewAll = user.role === "Owner" || user.role === "Admin";
  const { branches } = useOperationalBranches(canViewAll);
  const [branchId, setBranchId] = useState(user.branchId ?? "");
  const [products, setProducts] = useState<Product[]>([]);
  const [categories, setCategories] = useState<Category[]>([]);
  const [activeCategory, setActiveCategory] = useState("");
  const [search, setSearch] = useState("");
  const [shift, setShift] = useState<DailyShift | null>(null);
  const [shiftForBranch, setShiftForBranch] = useState("");
  const [shiftLoading, setShiftLoading] = useState(true);
  const [cart, setCart] = useState<Record<string, number>>({});
  const [orderType, setOrderType] = useState("DINE_IN");
  const [paymentMethod, setPaymentMethod] = useState("CASH");
  const [discount, setDiscount] = useState("0");
  const [paidAmount, setPaidAmount] = useState("");
  const [saving, setSaving] = useState(false);
  const [checkoutOpen, setCheckoutOpen] = useState(false);
  const [loadingData, setLoadingData] = useState(true);
  const [error, setError] = useState("");
  const [order, setOrder] = useState<Order | null>(null);

  useEffect(() => {
    let active = true;
    Promise.all([
      api.get<Product[]>("/products"),
      api.get<Category[]>("/categories"),
    ])
      .then(([productResponse, categoryResponse]) => {
        if (active) {
          setProducts(productResponse.data.filter((product) => product.isActive));
          setCategories(categoryResponse.data.filter((category) => category.isActive));
        }
      })
      .catch((requestError: unknown) => {
        if (active) setError(getInventoryError(requestError));
      })
      .finally(() => {
        if (active) setLoadingData(false);
      });
    return () => {
      active = false;
    };
  }, []);

  useEffect(() => {
    let active = true;
    if (!branchId) {
      return () => {
        active = false;
      };
    }
    api.get<DailyShift>("/shifts/current", { params: { branchId } })
      .then(({ data }) => {
        if (active) {
          setShift(data);
          setShiftForBranch(branchId);
        }
      })
      .catch((requestError: unknown) => {
        if (active) {
          if (!isNotFound(requestError)) setError(getInventoryError(requestError));
          else setShift(null);
          setShiftForBranch(branchId);
        }
      })
      .finally(() => {
        if (active) setShiftLoading(false);
      });
    return () => {
      active = false;
    };
  }, [branchId]);

  const visibleProducts = useMemo(() => {
    const query = search.trim().toLocaleLowerCase();
    return products.filter((product) =>
      (!activeCategory || product.categoryId === activeCategory)
      && (!query || product.name.toLocaleLowerCase().includes(query) || product.categoryName.toLocaleLowerCase().includes(query)),
    );
  }, [activeCategory, products, search]);

  const cartItems = useMemo(() => Object.entries(cart)
    .map(([productId, quantity]) => {
      const product = products.find((item) => item.id === productId);
      return product ? { product, quantity, subtotal: product.price * quantity } : null;
    })
    .filter((item): item is { product: Product; quantity: number; subtotal: number } => item !== null),
  [cart, products]);
  const subtotal = cartItems.reduce((sum, item) => sum + item.subtotal, 0);
  const discountAmount = Math.min(Math.max(0, Number(discount) || 0), subtotal);
  const total = subtotal - discountAmount;
  const change = paymentMethod === "CASH" ? Math.max(0, (Number(paidAmount) || 0) - total) : 0;
  const activeShift = shiftForBranch === branchId ? shift : null;
  const isShiftLoading = Boolean(branchId) && (shiftLoading || shiftForBranch !== branchId);

  function adjustItem(productId: string, delta: number) {
    setCart((current) => {
      const next = { ...current };
      const quantity = (next[productId] ?? 0) + delta;
      if (quantity <= 0) delete next[productId];
      else next[productId] = quantity;
      return next;
    });
  }

  async function submitOrder() {
    if (!branchId || !shift || cartItems.length === 0) return;
    setSaving(true);
    setError("");
    try {
      const { data } = await api.post<Order>("/orders", {
        branchId,
        orderType,
        paymentMethod,
        discountAmount,
        paidAmount: paymentMethod === "CASH" ? Number(paidAmount) : total,
        items: cartItems.map(({ product, quantity }) => ({ productId: product.id, quantity })),
      });
      setOrder(data);
      setCheckoutOpen(false);
      setCart({});
      setDiscount("0");
      setPaidAmount("");
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setSaving(false);
    }
  }

  return (
    <section className="space-y-4">
      <header className="flex items-center justify-between gap-3 lg:hidden">
        <p className="text-xs text-stone-500">Pilih menu untuk ditambahkan ke pesanan.</p>
        {canViewAll && <div className="w-36"><BranchSelect branches={branches} value={branchId} onChange={setBranchId} /></div>}
      </header>
      <header className="hidden flex-col gap-4 sm:flex-row sm:items-end sm:justify-between lg:flex">
        <div><p className="text-sm font-medium text-orange-800">Operasional &amp; Kasir</p><h1 className="mt-1 text-2xl font-bold">Kasir POS</h1><p className="mt-2 text-sm text-stone-500">Pilih menu, atur pesanan, lalu selesaikan pembayaran.</p></div>
        {canViewAll && <div className="w-full sm:w-64"><BranchSelect branches={branches} value={branchId} onChange={setBranchId} /></div>}
      </header>
      {error && <Notice error>{error}</Notice>}
      {!branchId && <Notice error>{canViewAll ? "Pilih cabang untuk memulai transaksi." : "Akun Employee belum ditetapkan ke cabang."}</Notice>}
      {branchId && !isShiftLoading && !activeShift && (
        <div className="mt-5 rounded-xl border border-amber-200 bg-amber-50 p-5">
          <h2 className="font-semibold text-amber-900">Belum ada shift kasir aktif</h2>
          <p className="mt-1 text-sm text-amber-800">Buka shift sebelum menerima pesanan POS.</p>
          <Link href="/shifts" className="mt-3 inline-block rounded-lg bg-amber-800 px-4 py-2 text-sm font-semibold text-white">Buka halaman shift</Link>
        </div>
      )}

      {activeShift && (
        <div className="mt-5 grid gap-4 lg:grid-cols-[minmax(0,1fr)_380px]">
          <section className="min-w-0">
            <div className="mb-3 flex flex-col gap-2">
              <input type="search" value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Cari menu..." className={`${operationInputClass} mt-0 flex-1`} />
              <div className="flex gap-2 overflow-x-auto pb-1">
                <button type="button" onClick={() => setActiveCategory("")} className={`shrink-0 rounded-lg px-4 py-2 text-xs font-semibold ${activeCategory === "" ? "bg-[#bf111b] text-white" : "bg-white text-stone-700"}`}>Semua</button>
                {categories.map((category) => <button key={category.id} type="button" onClick={() => setActiveCategory(category.id)} className={`shrink-0 rounded-lg px-4 py-2 text-xs font-semibold ${activeCategory === category.id ? "bg-[#bf111b] text-white" : "bg-white text-stone-700"}`}>{category.name}</button>)}
              </div>
            </div>
            {loadingData ? <p className="rounded-xl bg-white p-10 text-center text-sm text-stone-500">Memuat menu...</p> : visibleProducts.length === 0 ? (
              <p className="rounded-xl bg-white p-10 text-center text-sm text-stone-500">Tidak ada produk untuk pencarian ini.</p>
            ) : (
              <div className="grid grid-cols-2 gap-2 sm:gap-3 xl:grid-cols-3">
                {visibleProducts.map((product) => (
                  <button key={product.id} type="button" onClick={() => adjustItem(product.id, 1)} className="flex min-w-0 items-center gap-2 rounded-xl border border-stone-200 bg-white p-2 text-left transition hover:border-orange-400 hover:shadow-sm sm:gap-3 sm:p-3">
                    <Image src={getProductImage(product.name)} alt="" width={72} height={72} className="h-14 w-14 shrink-0 rounded-lg object-cover sm:h-16 sm:w-16" />
                    <span className="min-w-0">
                      <span className="block text-[9px] font-medium text-stone-400 sm:text-[10px]">{product.categoryName}</span>
                      <span className="mt-1 line-clamp-2 block text-[11px] font-semibold leading-tight text-stone-900 sm:text-sm">{product.name}</span>
                      <span className="mt-1.5 block text-[10px] font-bold text-[#bf111b] sm:text-xs">{formatCurrency(product.price)}</span>
                      {cart[product.id] && <span className="mt-1 inline-block rounded-full bg-red-50 px-1.5 py-0.5 text-[9px] font-bold text-[#bf111b]">{cart[product.id]} di keranjang</span>}
                    </span>
                  </button>
                ))}
              </div>
            )}
          </section>

          <aside className="h-fit rounded-xl border border-stone-200 bg-white p-4 sm:p-5 lg:sticky lg:top-24">
            <div className="flex items-center justify-between">
              <h2 className="text-sm font-bold sm:text-lg">Daftar Pesanan</h2>
              <span className="rounded-full bg-green-100 px-2.5 py-1 text-xs font-semibold text-green-800">Shift aktif</span>
            </div>
            <div className="mt-3 max-h-52 space-y-2 overflow-y-auto sm:mt-4 sm:max-h-72 sm:space-y-3">
              {cartItems.length === 0 ? <p className="py-8 text-center text-sm text-stone-400">Keranjang masih kosong.</p> : cartItems.map(({ product, quantity, subtotal: lineSubtotal }) => (
                <div key={product.id} className="flex items-center justify-between gap-3 border-b border-stone-100 pb-3">
                  <div className="min-w-0">
                    <p className="truncate text-sm font-medium">{product.name}</p>
                    <p className="mt-1 text-xs text-stone-500">{formatCurrency(product.price)} · {formatCurrency(lineSubtotal)}</p>
                  </div>
                  <div className="flex shrink-0 items-center gap-2">
                    <button type="button" onClick={() => adjustItem(product.id, -1)} aria-label={`Kurangi ${product.name}`} className="grid h-8 w-8 place-items-center rounded-lg border border-stone-200">−</button>
                    <span className="w-5 text-center text-sm font-semibold">{quantity}</span>
                    <button type="button" onClick={() => adjustItem(product.id, 1)} aria-label={`Tambah ${product.name}`} className="grid h-8 w-8 place-items-center rounded-lg border border-stone-200">+</button>
                  </div>
                </div>
              ))}
            </div>
            <details className="mt-3 rounded-lg bg-stone-50 px-3 py-2">
              <summary className="cursor-pointer text-xs font-semibold text-stone-600">Rincian pesanan</summary>
              <div className="mt-3 grid gap-3">
                <label className="text-xs font-medium text-stone-700">Jenis pesanan<select value={orderType} onChange={(event) => setOrderType(event.target.value)} className={operationInputClass}>{orderTypes.map((type) => <option key={type} value={type}>{type.replaceAll("_", " ")}</option>)}</select></label>
                <label className="text-xs font-medium text-stone-700">Diskon (Rp)<input min="0" step="0.01" type="number" value={discount} onChange={(event) => setDiscount(event.target.value)} className={operationInputClass} /></label>
              </div>
            </details>
            <div className="mt-3 space-y-2 border-t border-stone-100 pt-3 text-sm sm:mt-5 sm:pt-4">
              <MoneyLine label="Subtotal" amount={subtotal} />
              <MoneyLine label="Diskon" amount={discountAmount} />
              <MoneyLine label="Total" amount={total} strong />
            </div>
            <button type="button" onClick={() => setCheckoutOpen(true)} disabled={cartItems.length === 0 || !branchId || !activeShift} className={`${operationButtonClass} mt-4 w-full bg-[#bf111b] hover:bg-[#a90f19] sm:mt-5`}>
              Bayar
            </button>
          </aside>
        </div>
      )}

      {checkoutOpen && (
        <div className="fixed inset-0 z-40 overflow-y-auto bg-white" role="dialog" aria-modal="true" aria-labelledby="payment-title">
          <div className="mx-auto flex min-h-[100dvh] w-full max-w-xl flex-col">
            <header className="flex h-14 shrink-0 items-center gap-3 bg-[#bf111b] px-4 text-white">
              <button type="button" onClick={() => setCheckoutOpen(false)} aria-label="Kembali ke penjualan" className="text-2xl">←</button>
              <h2 id="payment-title" className="text-lg font-bold">Pembayaran</h2>
            </header>
            <div className="flex-1 space-y-5 p-4 sm:p-6">
              <div className="rounded-xl bg-slate-50 p-4 text-center">
                <p className="text-xs text-stone-600">Total Belanja</p>
                <p className="mt-1 text-2xl font-extrabold text-stone-900">{formatCurrency(total)}</p>
              </div>
              <fieldset>
                <legend className="mb-2 text-sm font-bold">Metode Pembayaran</legend>
                <div className="grid grid-cols-3 gap-2">
                  {paymentMethods.map((method) => (
                    <button key={method.value} type="button" onClick={() => { setPaymentMethod(method.value); if (method.value !== "CASH") setPaidAmount(String(total)); }} aria-pressed={paymentMethod === method.value} className={`flex min-h-20 flex-col items-center justify-center gap-1 rounded-xl border px-2 py-3 text-center text-[10px] font-semibold sm:text-xs ${paymentMethod === method.value ? "border-[#bf111b] bg-red-50 text-[#bf111b]" : "border-stone-200 bg-white text-stone-700"}`}>
                      <span className="text-xl">{method.icon}</span>{method.label}
                    </button>
                  ))}
                </div>
              </fieldset>
              {paymentMethod === "CASH" ? (
                <label className="block text-sm font-bold">Nominal Bayar
                  <input min={total} step="1" type="number" inputMode="numeric" value={paidAmount} onChange={(event) => setPaidAmount(event.target.value)} placeholder="Masukkan jumlah pembayaran" className="mt-2 block w-full rounded-xl border border-stone-200 bg-white px-4 py-3 text-base font-normal outline-none focus:border-[#bf111b] focus:ring-2 focus:ring-red-100" />
                </label>
              ) : (
                <div className="rounded-xl border border-stone-200 p-4 text-sm text-stone-600">Pembayaran melalui {paymentMethods.find((item) => item.value === paymentMethod)?.label}. Nominal: <strong className="text-stone-900">{formatCurrency(total)}</strong></div>
              )}
              {paymentMethod === "CASH" && <div className="rounded-xl bg-green-50 p-4"><p className="text-xs text-green-900">Kembalian</p><p className="mt-1 text-lg font-bold text-green-900">{formatCurrency(change)}</p></div>}
            </div>
            <footer className="sticky bottom-0 border-t border-stone-100 bg-white p-4">
              <button type="button" onClick={() => void submitOrder()} disabled={saving || !branchId || !activeShift || cartItems.length === 0 || (paymentMethod === "CASH" && Number(paidAmount) < total)} className="w-full rounded-xl bg-[#bf111b] px-4 py-3.5 text-sm font-bold text-white shadow-lg shadow-red-900/15 disabled:cursor-not-allowed disabled:opacity-50">
                {saving ? "Memproses..." : "Selesaikan Transaksi"}
              </button>
            </footer>
          </div>
        </div>
      )}

      {order && (
        <div className="fixed inset-0 z-30 grid place-items-center bg-black/50 p-4" role="dialog" aria-modal="true" aria-labelledby="receipt-title">
          <div className="max-h-[90vh] w-full max-w-md overflow-y-auto rounded-2xl bg-white p-6 shadow-xl">
            <div className="text-center">
              <p className="text-xs font-semibold uppercase tracking-wide text-orange-800">Razen</p>
              <h2 id="receipt-title" className="mt-1 text-xl font-bold">Transaksi berhasil</h2>
              <p className="mt-1 text-sm text-stone-500">{order.orderNumber}</p>
            </div>
            <div className="mt-5 space-y-3 border-y border-dashed border-stone-300 py-4">
              {order.items.map((item) => <div key={item.productId} className="flex justify-between gap-3 text-sm"><span>{item.quantity} × {item.productName}</span><span>{formatCurrency(item.subtotal)}</span></div>)}
            </div>
            <div className="mt-4 space-y-2 text-sm">
              <MoneyLine label="Subtotal" amount={order.subtotal} />
              <MoneyLine label="Diskon" amount={order.discountAmount} />
              <MoneyLine label="Total" amount={order.totalAmount} strong />
              <MoneyLine label="Dibayar" amount={order.paidAmount} />
              <MoneyLine label="Kembalian" amount={order.changeAmount} />
            </div>
            {order.hasStockWarning && <p className="mt-4 rounded-lg bg-amber-50 p-3 text-sm text-amber-800">Peringatan: stok bahan tidak mencukupi dan saldo stok menjadi negatif.</p>}
            <button type="button" onClick={() => setOrder(null)} className={`${operationButtonClass} mt-5 w-full`}>Transaksi berikutnya</button>
          </div>
        </div>
      )}
    </section>
  );
}

function MoneyLine({ label, amount, strong = false }: { label: string; amount: number; strong?: boolean }) {
  return <div className={`flex justify-between ${strong ? "font-bold text-stone-900" : "text-stone-600"}`}><span>{label}</span><span>{formatCurrency(amount)}</span></div>;
}
