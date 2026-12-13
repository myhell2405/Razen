"use client";

import { useEffect, useRef, useState } from "react";

export const API_ERROR_EVENT = "razen.api-error";
export interface ApiErrorNotice {
  title: string;
  message: string;
}

type ErrorNotice = ApiErrorNotice & { id: number };

export default function ErrorPopupProvider({ children }: { children: React.ReactNode }) {
  const [notice, setNotice] = useState<ErrorNotice | null>(null);
  const timeout = useRef<number | null>(null);
  const lastNotice = useRef<{ key: string; time: number } | null>(null);

  useEffect(() => {
    const showError = (event: Event) => {
      const { title, message } = (event as CustomEvent<ApiErrorNotice>).detail ?? {};
      if (!title || !message) return;

      const key = `${title}:${message}`;
      const now = Date.now();
      if (lastNotice.current?.key === key && now - lastNotice.current.time < 2500) return;
      lastNotice.current = { key, time: now };

      if (timeout.current !== null) window.clearTimeout(timeout.current);
      setNotice({ id: now, title, message });
      timeout.current = window.setTimeout(() => {
        setNotice(null);
        timeout.current = null;
      }, 6500);
    };

    window.addEventListener(API_ERROR_EVENT, showError);
    return () => {
      window.removeEventListener(API_ERROR_EVENT, showError);
      if (timeout.current !== null) window.clearTimeout(timeout.current);
    };
  }, []);

  return (
    <>
      {children}
      <div
        aria-live="polite"
        aria-atomic="true"
        className="fixed bottom-4 left-3 right-3 z-[100] sm:left-auto sm:right-4 sm:w-[min(92vw,24rem)]"
      >
        {notice && (
          <div
            key={notice.id}
            role="status"
            className="rounded-lg border border-red-200 border-l-4 border-l-red-600 bg-white px-4 py-3 text-sm text-stone-800 shadow-lg"
          >
            <div className="flex items-start justify-between gap-3">
              <div>
                <p className="font-semibold text-red-900">{notice.title}</p>
                <p className="mt-1 leading-relaxed">{notice.message}</p>
              </div>
              <button
                type="button"
                aria-label="Tutup notifikasi"
                onClick={() => {
                  setNotice(null);
                  if (timeout.current !== null) window.clearTimeout(timeout.current);
                  timeout.current = null;
                }}
                className="shrink-0 rounded px-1 text-lg leading-none text-stone-500 hover:bg-stone-100 hover:text-stone-900"
              >
                ×
              </button>
            </div>
          </div>
        )}
      </div>
    </>
  );
}
