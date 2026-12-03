"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { readSession } from "@/lib/auth";

export default function Home() {
  const router = useRouter();

  useEffect(() => {
    router.replace(readSession() ? "/dashboard" : "/login");
  }, [router]);

  return <main className="grid min-h-screen place-items-center text-stone-500">Memuat...</main>;
}
