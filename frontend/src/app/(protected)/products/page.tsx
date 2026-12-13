"use client";

import Link from "next/link";
import MasterDataPage, { type FormField, type TableColumn } from "@/components/MasterDataPage";

const fields: FormField[] = [
  { name: "name", label: "Nama produk" },
  { name: "categoryId", label: "Kategori", type: "select", optionsEndpoint: "/categories" },
  { name: "price", label: "Harga (Rp)", type: "number" },
  { name: "isActive", label: "Produk aktif", type: "checkbox", defaultValue: true },
];

const columns: TableColumn[] = [
  { key: "name", label: "Nama produk" },
  { key: "categoryName", label: "Kategori" },
  {
    key: "price",
    label: "Harga",
    format: (value) => typeof value === "number"
      ? new Intl.NumberFormat("id-ID", { style: "currency", currency: "IDR", maximumFractionDigits: 0 }).format(value)
      : "—",
  },
  { key: "isActive", label: "Status", format: (value) => value ? "Aktif" : "Nonaktif" },
  { key: "hasRecipe", label: "Resep", format: (value) => value ? "Siap dijual" : "Belum disetel" },
];

export default function ProductsPage() {
  return (
    <MasterDataPage
      title="Master Produk"
      description="Kelola menu, harga, kategori, dan komposisi resep."
      endpoint="/products"
      columns={columns}
      fields={fields}
      filterName="categoryId"
      filterEndpoint="/categories"
      filterLabel="kategori"
      rowAction={(row) => (
        <Link href={`/products/${row.id}/recipes`} className="font-medium text-stone-700 hover:text-orange-800 hover:underline">
          Resep
        </Link>
      )}
    />
  );
}
