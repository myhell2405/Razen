"use client";

import MasterDataPage, { type FormField, type TableColumn } from "@/components/MasterDataPage";
import { useSession } from "@/app/(protected)/layout";

const fields: FormField[] = [
  { name: "fullName", label: "Nama lengkap" },
  { name: "username", label: "Username" },
  {
    name: "password",
    label: "Password",
    type: "password",
    requiredOnCreate: true,
    minLength: 8,
    description: "Password wajib minimal 8 karakter saat membuat akun. Saat mengubah akun, isi hanya jika ingin mengganti password.",
    placeholder: "Kosongkan saat edit untuk mempertahankan password",
  },
  {
    name: "role",
    label: "Akses akun",
    type: "select",
    defaultValue: "Employee",
    options: [
      { value: "Owner", label: "Owner" },
      { value: "Admin", label: "Manajer inventori" },
      { value: "Employee", label: "Kasir" },
    ],
  },
  {
    name: "branchIds",
    label: "Akses cabang",
    type: "checkboxes",
    required: false,
    optionsEndpoint: "/branches",
    hiddenWhen: { fieldName: "role", equals: "Owner" },
    description: "Centang cabang yang boleh dikelola atau digunakan akun ini.",
    selectionRules: {
      roleField: "role",
      byRole: {
        Admin: { min: 1, max: 2, instruction: "Manajer wajib memilih minimal 1 dan maksimal 2 cabang." },
        Employee: { min: 1, max: 1, instruction: "Kasir wajib memilih tepat 1 cabang." },
      },
    },
  },
  { name: "isActive", label: "Akun aktif", type: "checkbox", defaultValue: true },
];

const columns: TableColumn[] = [
  { key: "fullName", label: "Nama lengkap" },
  { key: "username", label: "Username" },
  { key: "role", label: "Akses akun", format: (value) => value === "Admin" ? "Manajer inventori" : value === "Employee" ? "Kasir" : "Owner" },
  { key: "branchNames", label: "Cabang", format: (value) => Array.isArray(value) && value.length ? value.join(", ") : "—" },
  { key: "isActive", label: "Status", format: (value) => value ? "Aktif" : "Nonaktif" },
];

export default function UsersPage() {
  const { user } = useSession();
  const visibleFields = user.role === "Owner"
    ? fields
    : fields.map((field) => {
      if (field.name === "role") {
        return { ...field, options: [{ value: "Employee", label: "Kasir" }] };
      }
      return field;
    });

  return (
    <MasterDataPage
      title="Manajemen Pengguna"
      description="Password baru minimal 8 karakter. Manajer boleh memilih 1–2 cabang; Kasir wajib memilih tepat 1 cabang. Owner tidak memerlukan cabang."
      endpoint="/users"
      columns={columns}
      fields={visibleFields}
    />
  );
}
