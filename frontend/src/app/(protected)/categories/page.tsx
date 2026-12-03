"use client";

import MasterDataPage, { type FormField, type TableColumn } from "@/components/MasterDataPage";

const fields: FormField[] = [
  { name: "name", label: "Nama kategori" },
  { name: "isActive", label: "Kategori aktif", type: "checkbox", defaultValue: true },
];

const columns: TableColumn[] = [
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
