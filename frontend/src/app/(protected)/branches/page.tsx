"use client";

import MasterDataPage, { type FormField, type TableColumn } from "@/components/MasterDataPage";

const fields: FormField[] = [
  { name: "name", label: "Nama cabang" },
  { name: "address", label: "Alamat" },
  { name: "isActive", label: "Cabang aktif", type: "checkbox", defaultValue: true },
];

const columns: TableColumn[] = [
  { key: "name", label: "Cabang" },
  { key: "address", label: "Alamat" },
  {
    key: "isActive",
    label: "Status",
    format: (value) => value ? "Aktif" : "Nonaktif",
  },
];

export default function BranchesPage() {
  return (
    <MasterDataPage
      title="Manajemen Cabang"
      description="Kelola lokasi outlet dan status operasional cabang."
      endpoint="/branches"
      columns={columns}
      fields={fields}
    />
  );
}
