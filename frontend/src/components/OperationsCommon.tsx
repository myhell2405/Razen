"use client";

import { useEffect, useState } from "react";
import api from "@/lib/api";
import { getInventoryError, type BranchOption } from "@/components/InventoryCommon";

export function useOperationalBranches(canViewAll: boolean) {
  const [branches, setBranches] = useState<BranchOption[]>([]);
  const [loading, setLoading] = useState(canViewAll);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!canViewAll) {
      return;
    }
    let active = true;
    api.get<BranchOption[]>("/branches")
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
  }, [canViewAll]);

  return { branches, loading, error };
}

export const operationInputClass =
  "mt-1.5 block w-full rounded-lg border border-stone-300 bg-white px-3 py-2.5 text-sm outline-none focus:border-orange-600 focus:ring-2 focus:ring-orange-100";

export const operationButtonClass =
  "rounded-lg bg-orange-700 px-4 py-2.5 text-sm font-semibold text-white hover:bg-orange-800 disabled:cursor-not-allowed disabled:opacity-50";

export const secondaryButtonClass =
  "rounded-lg border border-stone-300 bg-white px-4 py-2.5 text-sm font-semibold text-stone-700 hover:bg-stone-50 disabled:opacity-50";

export function getLocalDateInputValue(date = new Date()): string {
  const localDate = new Date(date.getTime() - date.getTimezoneOffset() * 60_000);
  return localDate.toISOString().slice(0, 10);
}
