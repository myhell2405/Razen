"use client";

import MasterDataPage, { type FormField, type TableColumn } from "@/components/MasterDataPage";

const fields: FormField[] = [
  { name: "name", label: "Nama satuan", placeholder: "Contoh: kg, gram, pcs, ekor, ml" },
];

const columns: TableColumn[] = [{ key: "name", label: "Satuan" }];

export default function UnitsPage() {
  return (
    <MasterDataPage
      title="Satuan Bahan"
      description="Atur satuan pengukuran yang digunakan pada bahan baku."
      endpoint="/units"
      columns={columns}
      fields={fields}
    />
  );
}
