"use client";

import { useEffect, useState, type ReactNode } from "react";
import api, { getApiErrorMessage } from "@/lib/api";

export interface BranchOption {
  id: string;
  name: string;
  isActive: boolean;
}

export interface RawMaterialOption {
  id: string;
  name: string;
  unitId: string;
  unitName: string;
  minimumStock: number;
}

export function getInventoryError(error: unknown): string {
  return getApiErrorMessage(error);
}

export function useInventoryOptions() {
  const [branches, setBranches] = useState<BranchOption[]>([]);
  const [materials, setMaterials] = useState<RawMaterialOption[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    let active = true;
    Promise.all([
      api.get<BranchOption[]>("/branches"),
      api.get<RawMaterialOption[]>("/raw-materials"),
    ])
      .then(([branchResponse, materialResponse]) => {
        if (active) {
          setBranches(branchResponse.data.filter((branch) => branch.isActive));
          setMaterials(materialResponse.data);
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
  }, []);

  return { branches, materials, loading, error };
}

export function useStockTransferBranches() {
  const [branches, setBranches] = useState<BranchOption[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    let active = true;
    api.get<BranchOption[]>("/branches/transfer-targets")
      .then(({ data }) => {
        if (active) setBranches(data.filter((branch) => branch.isActive));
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
  }, []);

  return { branches, loading, error };
}

export function PageHeader({
  title,
  description,
  children,
}: {
  title: string;
  description: string;
  children?: ReactNode;
}) {
  return (
    <header className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
      <div>
        <p className="text-sm font-medium text-orange-800">Inventori &amp; Stok</p>
        <h1 className="mt-1 text-2xl font-bold text-stone-900">{title}</h1>
        <p className="mt-2 max-w-2xl text-sm leading-6 text-stone-500">{description}</p>
      </div>
      {children}
    </header>
  );
}

export function Notice({ children, error = false }: { children: ReactNode; error?: boolean }) {
  return (
    <p
      role={error ? "alert" : "status"}
      className={`mt-5 rounded-lg px-4 py-3 text-sm ${
        error ? "bg-red-50 text-red-800" : "bg-green-50 text-green-800"
      }`}
    >
      {children}
    </p>
  );
}

export function BranchSelect({
  branches,
  value,
  onChange,
  allowAll = false,
  disabled = false,
  label = "Cabang",
}: {
  branches: BranchOption[];
  value: string;
  onChange: (value: string) => void;
  allowAll?: boolean;
  disabled?: boolean;
  label?: string;
}) {
  return (
    <label className="block text-sm font-medium text-stone-700">
      {label}
      <select
        required={!allowAll}
        disabled={disabled}
        value={value}
        onChange={(event) => onChange(event.target.value)}
        className="mt-1.5 block w-full rounded-lg border border-stone-300 bg-white px-3 py-2.5 font-normal disabled:bg-stone-100"
      >
        {allowAll && <option value="">Semua cabang</option>}
        {!allowAll && <option value="">Pilih cabang</option>}
        {branches.map((branch) => (
          <option key={branch.id} value={branch.id}>{branch.name}</option>
        ))}
      </select>
    </label>
  );
}

export function formatQuantity(value: number): string {
  return new Intl.NumberFormat("id-ID", { maximumFractionDigits: 3 }).format(value);
}

export function formatCurrency(value: number): string {
  return new Intl.NumberFormat("id-ID", {
    style: "currency",
    currency: "IDR",
    maximumFractionDigits: 0,
  }).format(value);
}

export function formatDate(value: string): string {
  return new Intl.DateTimeFormat("id-ID", {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}

export const inputClass =
  "mt-1.5 block w-full rounded-lg border border-stone-300 bg-white px-3 py-2.5 text-sm outline-none focus:border-orange-600 focus:ring-2 focus:ring-orange-100";

export const primaryButtonClass =
  "rounded-lg bg-orange-700 px-4 py-2.5 text-sm font-semibold text-white hover:bg-orange-800 disabled:cursor-not-allowed disabled:opacity-50";
