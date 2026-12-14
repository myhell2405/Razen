"use client";

import Link from "next/link";
import { useSession } from "@/app/(protected)/layout";
import MasterDataPage, { type FormField, type TableColumn } from "@/components/MasterDataPage";

const fields: FormField[] = [
  { name: "name", label: "Nama produk" },
  { name: "categoryId", label: "Kategori", type: "select", optionsEndpoint: "/categories" },
  { name: "price", label: "Harga (Rp)", type: "number" },
  { name: "imageUrl", label: "Gambar menu", type: "image" },
  { name: "isActive", label: "Produk aktif", type: "checkbox", defaultValue: true },
];

const apiOrigin = (process.env.NEXT_PUBLIC_API_URL ?? "").replace(/\/api\/v1\/?$/, "");

function formatProductImage(value: unknown) {
  if (typeof value !== "string" || !value) return "Belum ada gambar";
  const src = value.startsWith("/") ? `${apiOrigin}${value}` : value;
  return <img src={src} alt="" className="h-10 w-10 rounded-md object-cover" />;
}

const columns: TableColumn[] = [
  { key: "imageUrl", label: "Gambar", format: formatProductImage },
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
  const { user } = useSession();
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
      rowAction={user.role === "Owner" ? (row) => (
        <Link href={`/products/${row.id}/recipes`} className="font-medium text-stone-700 hover:text-orange-800 hover:underline">
          Resep
        </Link>
      ) : undefined}
    />
  );
}
