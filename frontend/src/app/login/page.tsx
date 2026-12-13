"use client";

import { FormEvent, useState } from "react";
import Image from "next/image";
import { useRouter } from "next/navigation";
import axios from "axios";
import api, { getApiErrorMessage } from "@/lib/api";
import { getHomePath, saveSession, type LoginResponse } from "@/lib/auth";

export default function LoginPage() {
  const router = useRouter();
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [error, setError] = useState("");
  const [submitting, setSubmitting] = useState(false);

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError("");
    setSubmitting(true);
    try {
      const { data } = await api.post<LoginResponse>("/auth/login", { username, password });
      saveSession(data);
      router.replace(getHomePath(data.user.role));
    } catch (requestError: unknown) {
      if (axios.isAxiosError(requestError) && requestError.response?.status === 401) {
        setError("Username atau password tidak sesuai.");
      } else {
        setError(getApiErrorMessage(requestError));
      }
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <main
      style={{
        position: "relative",
        display: "grid",
        width: "100%",
        height: "100dvh",
        minHeight: 0,
        placeItems: "center",
        overflow: "hidden",
        isolation: "isolate",
        boxSizing: "border-box",
        padding: 20,
        backgroundColor: "#1d120d",
      }}
    >
      <div
        aria-hidden="true"
        style={{
          position: "absolute",
          zIndex: -2,
          inset: -8,
          backgroundImage: "url('/razen-background.png')",
          backgroundPosition: "center",
          backgroundSize: "cover",
          filter: "blur(3px)",
          transform: "scale(1.02)",
        }}
      />
      <div
        aria-hidden="true"
        style={{ position: "absolute", zIndex: -1, inset: 0, background: "rgba(24, 13, 7, 0.42)" }}
      />
      <section
        style={{
          position: "relative",
          width: "min(100%, 420px)",
          overflow: "hidden",
          border: "1px solid rgba(255,255,255,.5)",
          borderRadius: 28,
          background: "#fff",
          boxShadow: "0 28px 90px rgba(0,0,0,.38)",
        }}
      >
        <div style={{ padding: "clamp(24px, 5vw, 34px)" }}>
          <div className="mx-auto w-full max-w-sm">
            <div className="relative mx-auto mb-4 h-[126px] w-full max-w-[320px] overflow-hidden">
              <Image
                src="/razen-logo.png"
                alt="Logo Ayam Geprek Razen"
                width={2400}
                height={1792}
                sizes="320px"
                priority
                style={{ width: "100%", height: "100%", objectFit: "cover", objectPosition: "center 50%" }}
              />
            </div>
            <form onSubmit={handleSubmit} className="space-y-4">
              <label className="block text-sm font-semibold text-stone-700">
                Username
                <input
                  autoComplete="username"
                  required
                  value={username}
                  onChange={(event) => setUsername(event.target.value)}
                  placeholder="Masukkan username"
                  className="mt-2 w-full rounded-xl border border-stone-200 bg-stone-50/60 px-4 py-3 text-sm outline-none transition placeholder:text-stone-400 focus:border-orange-600 focus:bg-white focus:ring-4 focus:ring-orange-100"
                />
              </label>
              <label className="block text-sm font-semibold text-stone-700">
                Password
                <span className="relative mt-2 block">
                <input
                  type={showPassword ? "text" : "password"}
                  autoComplete="current-password"
                  required
                  value={password}
                  onChange={(event) => setPassword(event.target.value)}
                  placeholder="Masukkan password"
                  className="w-full rounded-xl border border-stone-200 bg-stone-50/60 px-4 py-3 pr-12 text-sm outline-none transition placeholder:text-stone-400 focus:border-orange-600 focus:bg-white focus:ring-4 focus:ring-orange-100"
                />
                <button type="button" onClick={() => setShowPassword((current) => !current)} aria-label={showPassword ? "Sembunyikan password" : "Tampilkan password"} aria-pressed={showPassword} className="absolute inset-y-0 right-0 grid w-12 place-items-center rounded-r-xl text-stone-500 hover:bg-stone-100 hover:text-stone-800">
                  {showPassword ? (
                    <svg aria-hidden="true" viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8"><path d="M3 3l18 18M10.6 10.7a2 2 0 002.7 2.7"/><path d="M9.9 5.2A10.8 10.8 0 0112 5c5.2 0 8.8 4.4 9.5 6.1a2 2 0 010 1.8 12.4 12.4 0 01-3.2 3.9M6.2 6.3a12.6 12.6 0 00-3.7 4.8 2 2 0 000 1.8C3.2 14.6 6.8 19 12 19c1 0 2-.2 2.9-.5"/></svg>
                  ) : (
                    <svg aria-hidden="true" viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8"><path d="M2.5 12s3.3-6.5 9.5-6.5 9.5 6.5 9.5 6.5-3.3 6.5-9.5 6.5S2.5 12 2.5 12z"/><circle cx="12" cy="12" r="2.7"/></svg>
                  )}
                </button>
                </span>
              </label>
              {error && (
                <p role="alert" className="rounded-xl border border-red-100 bg-red-50 px-4 py-3 text-sm text-red-700">
                  {error}
                </p>
              )}
              <button
                type="submit"
                disabled={submitting}
                className="w-full rounded-xl bg-orange-700 px-4 py-3.5 text-sm font-bold text-white shadow-lg shadow-red-900/15 transition hover:bg-orange-800 disabled:cursor-not-allowed disabled:opacity-60"
              >
                {submitting ? "Memverifikasi..." : "Login"}
              </button>
            </form>
            <p className="mt-3 text-center text-xs leading-5 text-stone-500">
              Sesi kasir berlaku maksimal 12 jam. Refresh halaman aman; menutup tab akan mengakhiri sesi.
            </p>
            <p className="mt-5 text-center text-xs text-stone-500">
              © 2026{" "}
              <a
                href="https://hlmykrm.vercel.app"
                target="_blank"
                rel="noreferrer"
                className="font-semibold text-[#bf111b] underline-offset-4 hover:underline"
              >
                HelTech
              </a>
            </p>
          </div>
        </div>
      </section>
    </main>
  );
}
