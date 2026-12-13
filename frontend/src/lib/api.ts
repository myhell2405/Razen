import axios from "axios";
import { AUTH_EXPIRED_EVENT, clearSession, getAccessToken } from "@/lib/auth";
import { API_ERROR_EVENT, type ApiErrorNotice } from "@/components/ErrorPopupProvider";

const handledApiErrors = new WeakSet<object>();

function describeApiError(error: unknown): ApiErrorNotice {
  if (!axios.isAxiosError(error)) {
    return { title: "Permintaan gagal", message: "Terjadi kendala saat memproses permintaan." };
  }

  const status = error.response?.status;
  const data = error.response?.data as {
    detail?: string;
    message?: string;
    errors?: Record<string, string[]>;
  } | undefined;
  const validation = data?.errors
    ? Object.values(data.errors).flat().join(" ")
    : "";
  const detail = validation || data?.detail || data?.message;

  if (error.code === "ECONNABORTED" || error.code === "ETIMEDOUT") {
    return {
      title: "Server lambat merespons",
      message: "Permintaan melewati batas waktu. Coba lagi beberapa saat.",
    };
  }

  if (!error.response) {
    return {
      title: "Server tidak terhubung",
      message: "Tidak dapat menghubungi server. Periksa koneksi atau coba lagi nanti.",
    };
  }

  if (status === 401) {
    return {
      title: "Sesi login berakhir",
      message: "Silakan masuk kembali untuk melanjutkan.",
    };
  }
  if (status === 403) {
    return {
      title: "Akses ditolak",
      message: detail || "Akun Anda tidak memiliki izin untuk melakukan tindakan ini.",
    };
  }
  if (status === 404) {
    return {
      title: "Data tidak ditemukan",
      message: detail || "Data yang diminta tidak ditemukan atau sudah dihapus.",
    };
  }
  if (status === 409) {
    return {
      title: "Data belum dapat disimpan",
      message: detail || "Data berubah atau bertentangan. Muat ulang halaman, lalu coba lagi.",
    };
  }
  if (status === 413) {
    return {
      title: "Berkas terlalu besar",
      message: detail || "Pilih berkas yang lebih kecil, lalu coba lagi.",
    };
  }
  if (status === 408 || status === 504) {
    return {
      title: "Server lambat merespons",
      message: "Permintaan melewati batas waktu. Coba lagi beberapa saat.",
    };
  }
  if (status === 429) {
    return {
      title: "Terlalu banyak permintaan",
      message: "Tunggu sebentar sebelum mencoba lagi.",
    };
  }
  if (status !== undefined && status >= 500) {
    return {
      title: "Server mengalami gangguan",
      message: "Permintaan belum berhasil diproses. Coba lagi beberapa saat.",
    };
  }
  if (status === 400 && validation) {
    return {
      title: "Periksa kembali data",
      message: validation,
    };
  }

  return {
    title: "Permintaan belum berhasil",
    message: detail || "Periksa kembali data, lalu coba lagi.",
  };
}

export function getApiErrorMessage(error: unknown): string {
  markApiErrorHandled(error);
  if (!axios.isAxiosError(error) && error instanceof Error) return error.message;
  return describeApiError(error).message;
}

export function markApiErrorHandled(error: unknown): void {
  if (axios.isAxiosError(error)) handledApiErrors.add(error);
}

const api = axios.create({
  baseURL: process.env.NEXT_PUBLIC_API_URL,
  headers: { "Content-Type": "application/json" },
  timeout: 15000,
});

api.interceptors.request.use((config) => {
  if (typeof window !== "undefined") {
    if (config.data instanceof FormData) {
      config.headers.delete("Content-Type");
    }
    const token = getAccessToken();
    if (token) config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

api.interceptors.response.use(
  (response) => response,
  (error: unknown) => {
    if (typeof window !== "undefined" && axios.isAxiosError(error)) {
      const status = error.response?.status;
      if (status !== 401) {
        window.setTimeout(() => {
          if (!handledApiErrors.has(error)) {
            window.dispatchEvent(
              new CustomEvent<ApiErrorNotice>(API_ERROR_EVENT, {
                detail: describeApiError(error),
              }),
            );
          }
        }, 0);
      }
    }

    if (
      axios.isAxiosError(error) &&
      error.response?.status === 401 &&
      typeof window !== "undefined" &&
      window.location.pathname !== "/login"
    ) {
      clearSession();
      window.dispatchEvent(new Event(AUTH_EXPIRED_EVENT));
    }
    return Promise.reject(error);
  },
);

export default api;
