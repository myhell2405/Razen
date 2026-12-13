# SIM Ayam Geprek Razen

Aplikasi manajemen operasional Ayam Geprek Razen untuk kasir, inventori, cabang, dan pelaporan. Repositori ini berisi backend API, frontend web, dokumen analisis, serta referensi desain layar.

## Fitur

- Autentikasi JWT dengan peran Owner, Admin, dan Employee serta pembatasan data berdasarkan cabang.
- Pengelolaan cabang, pengguna, kategori, produk, resep, bahan baku, dan satuan.
- POS untuk membuat transaksi, mencatat pembayaran, dan membatalkan transaksi dengan alasan.
- Pengelolaan shift kasir dan biaya operasional.
- Inventori: pembelian, saldo dan kartu stok, peringatan stok minimum, pemakaian resep, stok opname, barang rusak/konsumsi, dan transfer antarcabang.
- Dashboard operasional, laporan laba rugi, audit selisih, serta ekspor laba rugi ke CSV.
- Antarmuka responsif untuk desktop dan ponsel.

## Teknologi

- **Backend:** .NET 8, ASP.NET Core Minimal API, Clean Architecture, Entity Framework Core, PostgreSQL, Npgsql.
- **Frontend:** Next.js App Router, React, TypeScript, Tailwind CSS.
- **Autentikasi:** JWT bearer token; password disimpan menggunakan BCrypt.

## Struktur proyek

```text
backend/
  SIM.GeprekRazen.Api/            HTTP API, autentikasi, konfigurasi
  SIM.GeprekRazen.Application/    DTO, kontrak layanan, validasi
  SIM.GeprekRazen.Domain/         Entitas dan enum domain
  SIM.GeprekRazen.Infrastructure/ EF Core, PostgreSQL, implementasi layanan
frontend/
  src/app/                        Halaman dan routing Next.js
  src/components/                 Komponen bersama
  src/lib/                        Klien API, sesi, dan tipe laporan
  public/                         Logo, latar, dan aset gambar menu
razen_desain_per_layar/           Referensi desain layar
```

Dokumen SRS, spesifikasi Sprint 1, dan panduan arsitektur tersedia di root repositori.

## Persyaratan lokal

- .NET SDK 8
- PostgreSQL
- Node.js 20.9 atau lebih baru dan npm
- `dotnet-ef` versi 8 untuk menjalankan migrasi

## Menjalankan di Windows / PowerShell

### 1. Siapkan konfigurasi backend

Buat database PostgreSQL `db_geprek_razen`, lalu isi konfigurasi lokal. Gunakan environment variable atau file `backend/SIM.GeprekRazen.Api/appsettings.Development.json` yang **tidak boleh di-commit**.

Contoh melalui environment variable PowerShell:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=db_geprek_razen;Username=postgres;Password=GANTI_PASSWORD_DATABASE"
$env:JwtSettings__Issuer = "Razen"
$env:JwtSettings__Audience = "RazenClient"
$env:JwtSettings__SecretKey = "GANTI_DENGAN_SECRET_RANDOM_MINIMAL_32_BYTE"
$env:JwtSettings__ExpirationMinutes = "60"
```

`JwtSettings:SecretKey` harus memiliki panjang minimal 32 byte. Jangan masukkan password atau secret produksi ke Git.

### 2. Terapkan migrasi dan siapkan akun awal

Dari root repositori, jalankan migrasi:

```powershell
dotnet tool install --global dotnet-ef --version 8.0.11
dotnet ef database update --project backend/SIM.GeprekRazen.Infrastructure/SIM.GeprekRazen.Infrastructure.csproj --startup-project backend/SIM.GeprekRazen.Api/SIM.GeprekRazen.Api.csproj -- --environment Development
```

Jika `dotnet-ef` versi 8 sudah tersedia, lewati perintah instalasi. Saat tabel pengguna masih kosong, API memerlukan password awal Owner untuk membuat akun Owner. Setelah masuk, Owner dapat membuat akun Admin dan Employee beserta cabangnya dari menu Pengguna:

```powershell
$env:BootstrapUsers__OwnerPassword = "GANTI_PASSWORD_OWNER"
```

Atur password sebelum menjalankan API pertama kali. Seeder tidak membuat akun demo atau password default dan akan gagal dengan pesan yang jelas jika database belum memiliki pengguna maupun password bootstrap. Simpan password ini dengan aman. Akun demo yang mungkin sudah dibuat oleh versi lama tidak dihapus otomatis; ubah password akun tersebut dari menu Pengguna.

### 3. Jalankan backend

```powershell
dotnet run --project backend/SIM.GeprekRazen.Api/SIM.GeprekRazen.Api.csproj
```

Swagger tersedia di <http://localhost:5033/swagger> pada environment Development. Untuk menjalankan migrasi, koneksi database juga perlu tersedia melalui konfigurasi lokal yang sama.

### 4. Jalankan frontend

Di terminal lain:

```powershell
Copy-Item frontend/.env.example frontend/.env.local
Set-Location frontend
npm ci
npm run dev
```

Frontend tersedia di <http://localhost:3000>. `NEXT_PUBLIC_API_URL` pada `frontend/.env.local` diarahkan ke `http://localhost:5033/api/v1` secara default.

## Akses dan data

- Semua endpoint aplikasi berada di bawah `/api/v1`.
- Employee dibatasi ke cabang yang ditetapkan. Owner/Admin dapat memilih cabang sesuai hak akses.
- Laporan laba rugi, audit selisih, dan ekspor CSV tersedia untuk Owner/Admin.
- Bukti pembelian yang diunggah disimpan lokal di `backend/SIM.GeprekRazen.Api/wwwroot/uploads/receipts/`; folder tersebut diabaikan Git.
- Produk dan kategori dinonaktifkan secara lunak agar riwayat transaksi tetap terjaga.
- Sebelum transaksi pertama, Owner perlu mengisi resep produk. POS menandai dan menonaktifkan menu yang resepnya belum disetel agar stok dan HPP tidak tercatat keliru.

## Demo gratis di Render

`render.yaml` menyiapkan frontend Next.js, API .NET, dan PostgreSQL untuk demo. Paket gratis Render menidurkan web service setelah 15 menit tanpa trafik (permintaan pertama setelah tidur bisa lambat). Database gratis berakhir setelah 30 hari, dan berkas unggahan di server dapat hilang saat restart atau deploy. Jangan gunakan konfigurasi demo ini untuk data usaha sungguhan.

1. Commit dan push perubahan proyek serta file deploy ini ke repositori GitHub yang terhubung ke Render. Pastikan repositori tidak berisi file `.env.local`, `appsettings.Development.json`, atau secret.
2. Di Render, buat **Blueprint** dari repositori tersebut dan pilih `render.yaml`.
3. Saat Render meminta `BootstrapUsers__OwnerPassword`, isi dengan password Owner kuat yang belum pernah dipakai. Simpan password itu; API perlu nilai tersebut saat pertama kali menginisialisasi database kosong.
4. Deploy blueprint. URL frontend demo akan berbentuk `https://razen-demo-web.onrender.com`.

Blueprint mengatur CORS untuk URL frontend tersebut. Jika Render memberi nama layanan/URL berbeda karena nama itu sudah dipakai, sesuaikan `AllowedOrigins__0` pada layanan API dan `NEXT_PUBLIC_API_URL` pada frontend di dashboard Render, lalu deploy ulang.

## Dokumen

- `SRS_Ayam_Geprek_Razen_v1_HelTech.pdf` dan `.docx`
- `Sprint_1_Specification_SIM_Ayam_Geprek_Razen.docx`
- `Panduan Arsitektur & Struktur Proyek - SIM Ayam Geprek Razen.pdf`
- Gambar referensi layar di `razen_desain_per_layar/`

## Kontributor

**HelTech** — analisis, desain, dan pengembangan SIM Ayam Geprek Razen.
