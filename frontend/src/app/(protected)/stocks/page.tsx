"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";
import { useSession } from "@/app/(protected)/layout";
import {
  BranchSelect,
  Notice,
  PageHeader,
  formatCurrency,
  formatDate,
  formatQuantity,
  getInventoryError,
  useInventoryOptions,
} from "@/components/InventoryCommon";
import api from "@/lib/api";
import { useBranchSelection } from "@/components/OperationsCommon";

interface BranchStock {
  id: string | null;
  branchId: string;
  branchName: string;
  rawMaterialId: string;
  rawMaterialName: string;
  unitName: string;
  currentStock: number;
  minimumStock: number;
  averageCost: number;
  isLowStock: boolean;
  updatedAt: string | null;
}

interface StockMovement {
  id: string;
  branchId: string;
  rawMaterialId: string;
  branchName: string;
  rawMaterialName: string;
  unitName: string;
  userName: string;
  movementType: string;
  quantity: number;
  unitCost: number;
  notes: string | null;
  createdAt: string;
}

type StockTab = "balances" | "low-stock" | "movements" | "production";

interface ProductOption {
  id: string;
  name: string;
  isActive: boolean;
}

interface ProductionConsumption {
  referenceId: string;
  branchId: string;
  productId: string;
  productName: string;
  productQuantity: number;
  movements: StockMovement[];
}

export default function StocksPage() {
  const { user } = useSession();
  const { branches, loading: optionsLoading, error: optionsError } = useInventoryOptions();
  const canViewAll = user.role === "Owner";
  const [branchId, setBranchId] = useBranchSelection(user);
  const [tab, setTab] = useState<StockTab>("balances");
  const [stocks, setStocks] = useState<BranchStock[]>([]);
  const [movements, setMovements] = useState<StockMovement[]>([]);
  const [products, setProducts] = useState<ProductOption[]>([]);
  const [productId, setProductId] = useState("");
  const [productQuantity, setProductQuantity] = useState("1");
  const [productionNotes, setProductionNotes] = useState("");
  const [search, setSearch] = useState("");
  const [loading, setLoading] = useState(true);
  const [productsLoading, setProductsLoading] = useState(true);
  const [savingProduction, setSavingProduction] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  useEffect(() => {
    let active = true;
    api.get<ProductOption[]>("/products")
      .then(({ data }) => {
        if (active) setProducts(data.filter((product) => product.isActive));
      })
      .catch((requestError: unknown) => {
        if (active) setError(getInventoryError(requestError));
      })
      .finally(() => {
        if (active) setProductsLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  useEffect(() => {
    let active = true;
    const params = branchId ? { branchId } : undefined;
    Promise.all([
      api.get<BranchStock[]>("/stocks", { params }),
      api.get<StockMovement[]>("/stocks/movements", { params }),
    ])
      .then(([stockResponse, movementResponse]) => {
        if (active) {
          setStocks(stockResponse.data);
          setMovements(movementResponse.data);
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
  }, [branchId]);

  const visibleStocks = useMemo(() => {
    const query = search.trim().toLocaleLowerCase();
    return stocks.filter((stock) =>
      !query
      || stock.rawMaterialName.toLocaleLowerCase().includes(query)
      || stock.branchName.toLocaleLowerCase().includes(query),
    );
  }, [search, stocks]);
  const visibleMovements = useMemo(() => {
    const query = search.trim().toLocaleLowerCase();
    return movements.filter((movement) =>
      !query
      || movement.rawMaterialName.toLocaleLowerCase().includes(query)
      || movement.movementType.toLocaleLowerCase().includes(query)
      || (movement.notes ?? "").toLocaleLowerCase().includes(query),
    );
  }, [movements, search]);
  const balanceRows = tab === "low-stock" ? visibleStocks.filter((stock) => stock.isLowStock) : visibleStocks;
  const lowStockCount = stocks.filter((stock) => stock.isLowStock).length;

  async function submitProduction(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError("");
    setNotice("");
    if (!branchId) {
      setError("Pilih cabang untuk mencatat pemakaian produksi.");
      return;
    }

    setSavingProduction(true);
    try {
      const { data } = await api.post<ProductionConsumption>("/stocks/consumptions", {
        branchId,
        productId,
        productQuantity: Number(productQuantity),
        notes: productionNotes.trim() || null,
      });
      setMovements((current) => [...data.movements, ...current]);
      setStocks((current) => current.map((stock) => {
        const movement = data.movements.find((item) => item.rawMaterialId === stock.rawMaterialId);
        return movement ? { ...stock, currentStock: stock.currentStock + movement.quantity } : stock;
      }));
      setNotice(
        `Pemakaian ${data.productQuantity} ${data.productName} berhasil dicatat berdasarkan resep.`,
      );
      setProductQuantity("1");
      setProductionNotes("");
    } catch (requestError: unknown) {
      setError(getInventoryError(requestError));
    } finally {
      setSavingProduction(false);
    }
  }

  return (
    <section>
      <div className="hidden lg:block"><PageHeader
        title="Lihat Stok Bahan"
        description="Lihat jumlah bahan yang tersedia di cabang. Bagian “Hampir habis” menunjukkan bahan yang perlu segera dibeli."
      >
        {canViewAll && (
          <div className="w-full sm:w-64">
            <BranchSelect
              branches={branches}
              value={branchId}
              onChange={setBranchId}
              allowAll
            />
          </div>
        )}
      </PageHeader></div>
      {canViewAll && <div className="lg:hidden"><BranchSelect branches={branches} value={branchId} onChange={setBranchId} allowAll /></div>}

      {(optionsError || error) && <Notice error>{optionsError || error}</Notice>}
      {notice && <Notice>{notice}</Notice>}
      {!canViewAll && !user.branchId && (
        <Notice error>Akun Manajer belum ditetapkan ke cabang.</Notice>
      )}

      <div className="mt-6 hidden gap-3 sm:grid sm:grid-cols-2">
        <div className="rounded-xl border border-stone-200 bg-white p-4">
          <p className="text-sm text-stone-500">Jumlah jenis bahan</p>
          <p className="mt-2 text-2xl font-bold">{stocks.length}</p>
        </div>
        <div className={`rounded-xl border p-4 ${lowStockCount ? "border-amber-200 bg-amber-50" : "border-stone-200 bg-white"}`}>
          <p className="text-sm text-stone-500">Bahan hampir habis</p>
          <p className={`mt-2 text-2xl font-bold ${lowStockCount ? "text-amber-800" : "text-stone-900"}`}>
            {lowStockCount}
          </p>
        </div>
      </div>

      <div className="mt-3 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between lg:mt-6">
        <div className="grid w-full grid-cols-2 gap-1 rounded-xl bg-white p-1 sm:flex sm:w-fit">
          <button
            type="button"
            onClick={() => setTab("balances")}
            className={`rounded-lg px-3 py-2 text-xs font-semibold sm:px-4 sm:text-sm ${tab === "balances" ? "bg-[#bf111b] text-white" : "text-stone-600"}`}
          >
            Semua stok
          </button>
          <button
            type="button"
            onClick={() => setTab("low-stock")}
            className={`rounded-lg px-3 py-2 text-xs font-semibold sm:px-4 sm:text-sm ${tab === "low-stock" ? "bg-[#bf111b] text-white" : "text-stone-600"}`}
          >
            Hampir habis
          </button>
          <button type="button" onClick={() => setTab("movements")} className={`rounded-lg px-3 py-2 text-xs font-semibold sm:px-4 sm:text-sm ${tab === "movements" ? "bg-[#bf111b] text-white" : "text-stone-600"}`}>Riwayat perubahan stok</button>
          <button
            type="button"
            onClick={() => setTab("production")}
            className={`rounded-lg px-3 py-2 text-xs font-semibold sm:px-4 sm:text-sm ${tab === "production" ? "bg-[#bf111b] text-white" : "text-stone-600"}`}
          >
            Catat bahan terpakai
          </button>
        </div>
        <input
          type="search"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
          placeholder="Cari nama bahan"
          className="w-full rounded-lg border border-stone-300 bg-white px-3 py-2.5 text-sm sm:max-w-xs"
        />
      </div>

      <div className="mt-4 overflow-hidden rounded-xl border border-stone-200 bg-white">
        {tab === "production" ? (
          <form onSubmit={(event) => void submitProduction(event)} className="grid gap-4 p-5 sm:grid-cols-2 lg:grid-cols-4">
            {canViewAll && !branchId && (
              <BranchSelect branches={branches} value={branchId} onChange={setBranchId} />
            )}
            <label className="block text-sm font-medium text-stone-700">
              Produk
              <select required value={productId} onChange={(event) => setProductId(event.target.value)} className="mt-1.5 block w-full rounded-lg border border-stone-300 bg-white px-3 py-2.5 font-normal">
                <option value="">Pilih produk</option>
                {products.map((product) => (
                  <option key={product.id} value={product.id}>{product.name}</option>
                ))}
              </select>
            </label>
            <label className="block text-sm font-medium text-stone-700">
              Jumlah produk dibuat / terjual
              <input required type="number" min="1" step="1" value={productQuantity} onChange={(event) => setProductQuantity(event.target.value)} className="mt-1.5 block w-full rounded-lg border border-stone-300 px-3 py-2.5 font-normal" />
            </label>
            <label className="block text-sm font-medium text-stone-700">
              Catatan (opsional)
              <input value={productionNotes} onChange={(event) => setProductionNotes(event.target.value)} maxLength={1000} className="mt-1.5 block w-full rounded-lg border border-stone-300 px-3 py-2.5 font-normal" />
            </label>
            <div className="flex items-end">
              <button type="submit" disabled={savingProduction || optionsLoading || productsLoading || !branchId} className="w-full rounded-lg bg-orange-700 px-4 py-2.5 text-sm font-semibold text-white hover:bg-orange-800 disabled:cursor-not-allowed disabled:opacity-50">
                {savingProduction ? "Mencatat pemakaian..." : "Catat pemakaian resep"}
              </button>
            </div>
            <p className="text-xs leading-5 text-stone-500 sm:col-span-2 lg:col-span-4">
              Saat pesanan dibuat, bahan yang dipakai akan dikurangi dari stok. Jika stok tidak cukup, pesanan tidak bisa diproses. Hubungi Owner jika pemakaian bahan perlu diubah.
            </p>
          </form>
        ) : loading || optionsLoading ? (
          <p className="px-5 py-12 text-center text-sm text-stone-500">Memuat data stok...</p>
        ) : tab === "balances" || tab === "low-stock" ? (
          <>
          <div className="divide-y divide-stone-100 sm:hidden">
            {balanceRows.length === 0 ? <p className="px-4 py-10 text-center text-sm text-stone-500">{tab === "low-stock" ? "Tidak ada stok yang menipis." : "Belum ada saldo stok untuk filter ini."}</p> : balanceRows.map((stock, index) => (
              <div key={`${stock.branchId}:${stock.rawMaterialId}`} className="flex items-center gap-3 px-4 py-3">
                <span className={`grid h-9 w-9 shrink-0 place-items-center rounded-full text-sm font-bold ${stock.isLowStock ? "bg-red-50 text-red-700" : "bg-amber-50 text-amber-800"}`}>{stock.rawMaterialName.slice(0, 1).toUpperCase()}</span>
                <div className="min-w-0 flex-1"><p className="truncate text-xs font-semibold text-stone-900">{stock.rawMaterialName}</p>{canViewAll && <p className="truncate text-[10px] text-stone-500">{stock.branchName}</p>}</div>
                <div className="shrink-0 text-right"><p className={`text-xs font-bold ${stock.isLowStock ? "text-red-700" : "text-stone-900"}`}>{formatQuantity(stock.currentStock)} <span className="font-normal text-stone-500">{stock.unitName}</span></p><p className="mt-0.5 text-[9px] text-stone-400">Min. {formatQuantity(stock.minimumStock)}</p></div>
                <span className="sr-only">Baris {index + 1}</span>
              </div>
            ))}
          </div>
          <div className="hidden overflow-x-auto sm:block">
            <table className="w-full min-w-[760px] text-left text-sm">
              <thead className="bg-stone-50 text-xs uppercase tracking-wide text-stone-500">
                <tr>
                  {canViewAll && <th className="px-4 py-3 font-semibold">Cabang</th>}
                  <th className="px-4 py-3 font-semibold">Nama bahan</th>
                  <th className="px-4 py-3 font-semibold">Jumlah stok</th>
                  <th className="px-4 py-3 font-semibold">Batas stok</th>
                  <th className="px-4 py-3 font-semibold">Harga rata-rata</th>
                  <th className="px-4 py-3 font-semibold">Status</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-stone-100">
                {balanceRows.length === 0 ? (
                  <tr><td colSpan={canViewAll ? 6 : 5} className="px-4 py-10 text-center text-stone-500">Belum ada saldo stok untuk filter ini.</td></tr>
                ) : balanceRows.map((stock) => (
                  <tr key={`${stock.branchId}:${stock.rawMaterialId}`}>
                    {canViewAll && <td className="px-4 py-3">{stock.branchName}</td>}
                    <td className="px-4 py-3 font-medium">{stock.rawMaterialName}</td>
                    <td className="px-4 py-3">{formatQuantity(stock.currentStock)} {stock.unitName}</td>
                    <td className="px-4 py-3">{formatQuantity(stock.minimumStock)} {stock.unitName}</td>
                    <td className="px-4 py-3">{formatCurrency(stock.averageCost)}</td>
                    <td className="px-4 py-3">
                      <span className={`rounded-full px-2.5 py-1 text-xs font-semibold ${stock.isLowStock ? "bg-amber-100 text-amber-800" : "bg-green-100 text-green-800"}`}>
                        {stock.isLowStock ? "Hampir habis" : "Cukup"}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          </>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[850px] text-left text-sm">
              <thead className="bg-stone-50 text-xs uppercase tracking-wide text-stone-500">
                <tr>
                  <th className="px-4 py-3 font-semibold">Waktu</th>
                  {canViewAll && <th className="px-4 py-3 font-semibold">Cabang</th>}
                  <th className="px-4 py-3 font-semibold">Bahan</th>
                  <th className="px-4 py-3 font-semibold">Perubahan stok</th>
                  <th className="px-4 py-3 font-semibold">Jumlah</th>
                  <th className="px-4 py-3 font-semibold">Harga per satuan</th>
                  <th className="px-4 py-3 font-semibold">Pencatat</th>
                  <th className="px-4 py-3 font-semibold">Catatan</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-stone-100">
                {visibleMovements.length === 0 ? (
                  <tr><td colSpan={canViewAll ? 8 : 7} className="px-4 py-10 text-center text-stone-500">Belum ada mutasi stok.</td></tr>
                ) : visibleMovements.map((movement) => (
                  <tr key={movement.id}>
                    <td className="whitespace-nowrap px-4 py-3">{formatDate(movement.createdAt)}</td>
                    {canViewAll && <td className="px-4 py-3">{movement.branchName}</td>}
                    <td className="px-4 py-3 font-medium">{movement.rawMaterialName}</td>
                    <td className="px-4 py-3">{{ PURCHASE_IN: "Bahan dibeli", SALE_OUT: "Dipakai untuk pesanan", WASTE_SPOILAGE: "Rusak atau sisa", STAFF_MEAL: "Dipakai karyawan", OPNAME_ADJUST: "Jumlah stok diperbarui", TRANSFER_IN: "Diterima dari cabang", TRANSFER_OUT: "Dikirim ke cabang" }[movement.movementType] ?? movement.movementType}</td>
                    <td className={`px-4 py-3 font-semibold ${movement.quantity < 0 ? "text-red-700" : "text-green-700"}`}>
                      {movement.quantity > 0 ? "+" : ""}{formatQuantity(movement.quantity)} {movement.unitName}
                    </td>
                    <td className="px-4 py-3">{formatCurrency(movement.unitCost)}</td>
                    <td className="px-4 py-3">{movement.userName}</td>
                    <td className="px-4 py-3">{movement.notes ?? "—"}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </section>
  );
}
