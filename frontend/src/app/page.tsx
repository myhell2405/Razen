"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { getHomePath, readSession } from "@/lib/auth";

export default function Home() {
  const router = useRouter();

  useEffect(() => {
    const session = readSession();
    router.replace(session ? getHomePath(session.user.role) : "/login");
  }, [router]);

  return <main className="grid min-h-screen place-items-center text-stone-500">Memuat...</main>;
}
