"use client";

import MasterDataPage, { type FormField, type TableColumn } from "@/components/MasterDataPage";

const fields: FormField[] = [
  { name: "fullName", label: "Nama lengkap" },
  { name: "username", label: "Username" },
  {
    name: "password",
    label: "Password",
    type: "password",
    requiredOnCreate: true,
    placeholder: "Kosongkan saat edit untuk mempertahankan password",
  },
  {
    name: "role",
    label: "Role",
    type: "select",
    defaultValue: "Employee",
    options: [
      { value: "Owner", label: "Owner" },
      { value: "Admin", label: "Admin" },
      { value: "Employee", label: "Employee" },
    ],
  },
  {
    name: "branchId",
    label: "Cabang (wajib untuk Employee)",
    type: "select",
    required: false,
    optionsEndpoint: "/branches",
  },
  { name: "isActive", label: "Akun aktif", type: "checkbox", defaultValue: true },
];

const columns: TableColumn[] = [
  { key: "fullName", label: "Nama lengkap" },
  { key: "username", label: "Username" },
  { key: "role", label: "Role" },
  { key: "branchName", label: "Cabang" },
  { key: "isActive", label: "Status", format: (value) => value ? "Aktif" : "Nonaktif" },
];

export default function UsersPage() {
  return (
    <MasterDataPage
      title="Manajemen Pengguna"
      description="Atur akun, role akses, dan penempatan karyawan."
      endpoint="/users"
      columns={columns}
      fields={fields}
    />
  );
}
