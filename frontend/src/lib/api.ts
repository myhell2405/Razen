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
  const normalizedDetail = detail?.toLocaleLowerCase() ?? "";

  function getFriendlyConflictMessage(): string | null {
    if (normalizedDetail.includes("already has an open cashier shift")) {
      return "Sif di cabang ini sudah dibuka. Silakan lanjutkan sif yang sedang berjalan.";
    }
    if (normalizedDetail.includes("only an open cashier shift can be closed")) {
      return "Sif ini sudah ditutup. Muat ulang halaman untuk melihat status terbaru.";
    }
    if (normalizedDetail.includes("open a cashier shift before creating an order")) {
      return "Buka sif kasir terlebih dahulu sebelum menerima pesanan.";
    }
    if (normalizedDetail.includes("does not have enough stock")) {
      return "Stok bahan tidak cukup untuk jumlah yang diminta. Periksa stok lalu coba lagi.";
    }
    if (normalizedDetail.includes("selected branch is inactive")) {
      return "Cabang ini sedang tidak aktif. Pilih cabang yang aktif.";
    }
    if (normalizedDetail.includes("only pending transfers can be received")) {
      return "Pengiriman ini sudah diproses dan tidak menunggu konfirmasi lagi.";
    }
    if (normalizedDetail.includes("username is already in use")) {
      return "Nama pengguna sudah dipakai. Gunakan nama pengguna lain.";
    }
    if (normalizedDetail.includes("assigned users or inventory history cannot be deleted")) {
      return "Cabang masih memiliki pengguna atau riwayat stok, jadi belum bisa dihapus. Nonaktifkan cabang jika sudah tidak digunakan.";
    }
    return null;
  }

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
      message: "Akun Anda belum memiliki izin untuk melakukan tindakan ini. Hubungi Owner jika perlu akses.",
    };
  }
  if (status === 404) {
    return {
      title: "Data belum tersedia",
      message: "Data yang diminta sudah tidak tersedia. Muat ulang halaman untuk melihat data terbaru.",
    };
  }
  if (status === 409) {
    return {
      title: "Belum bisa diproses",
      message: getFriendlyConflictMessage() ?? "Periksa stok atau status data, lalu coba lagi.",
    };
  }
  if (status === 413) {
    return {
      title: "Berkas terlalu besar",
      message: "Berkas terlalu besar. Pilih berkas yang lebih kecil, lalu coba lagi.",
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
      message: "Ada isian yang belum sesuai. Periksa kembali kolom yang wajib diisi, lalu coba lagi.",
    };
  }

  return {
    title: "Permintaan belum berhasil",
    message: status === 400
      ? "Data belum sesuai. Periksa kembali isian, lalu coba lagi."
      : "Tindakan belum berhasil. Coba lagi; jika masih terjadi, hubungi Owner.",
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
