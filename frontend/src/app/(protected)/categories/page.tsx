"use client";

import MasterDataPage, { type FormField, type TableColumn } from "@/components/MasterDataPage";

const fields: FormField[] = [
  { name: "name", label: "Nama kategori" },
  { name: "imageUrl", label: "Gambar kategori", type: "image" },
  { name: "isActive", label: "Kategori aktif", type: "checkbox", defaultValue: true },
];

const apiOrigin = (process.env.NEXT_PUBLIC_API_URL ?? "").replace(/\/api\/v1\/?$/, "");

function formatCategoryImage(value: unknown) {
  if (typeof value !== "string" || !value) return "Belum ada gambar";
  const src = value.startsWith("/") ? `${apiOrigin}${value}` : value;
  return <img src={src} alt="" className="h-10 w-10 rounded-md object-cover" />;
}

const columns: TableColumn[] = [
  { key: "imageUrl", label: "Gambar", format: formatCategoryImage },
  { key: "name", label: "Nama kategori" },
  { key: "isActive", label: "Status", format: (value) => value ? "Aktif" : "Nonaktif" },
  {
    key: "createdAt",
    label: "Dibuat",
    format: (value) => value ? new Date(String(value)).toLocaleDateString("id-ID") : "—",
  },
];

export default function CategoriesPage() {
  return (
    <MasterDataPage
      title="Kategori Produk"
      description="Kelola kategori menu; penghapusan dilakukan secara soft-delete."
      endpoint="/categories"
      columns={columns}
      fields={fields}
    />
  );
}
