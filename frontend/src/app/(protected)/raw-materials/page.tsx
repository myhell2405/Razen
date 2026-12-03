"use client";

import MasterDataPage, { type FormField, type TableColumn } from "@/components/MasterDataPage";

const fields: FormField[] = [
  { name: "name", label: "Nama bahan baku" },
  { name: "unitId", label: "Satuan", type: "select", optionsEndpoint: "/units" },
  { name: "minimumStock", label: "Batas minimum stok", type: "number" },
];

const columns: TableColumn[] = [
  { key: "name", label: "Bahan baku" },
  { key: "unitName", label: "Satuan" },
  { key: "minimumStock", label: "Minimum stok" },
];

export default function RawMaterialsPage() {
  return (
    <MasterDataPage
      title="Bahan Baku"
      description="Kelola bahan baku dan ambang batas peringatan stok minimum."
      endpoint="/raw-materials"
      columns={columns}
      fields={fields}
    />
  );
}
