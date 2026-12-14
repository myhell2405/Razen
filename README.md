# SIM Ayam Geprek Razen

Sistem POS dan manajemen operasional untuk Ayam Geprek Razen. Aplikasi mencakup kasir, shift, katalog menu, resep, persediaan per cabang, pembelian, biaya, dan laporan.

Dokumentasi ini mengikuti implementasi yang ada di repository. Contoh password dan secret selalu berupa placeholder; akun awal mengikuti konfigurasi lokal di `.env` dan tidak memiliki kredensial default yang ditanam di source code.

## Isi

- [Fitur dan hak akses](#fitur-dan-hak-akses)
- [Arsitektur dan tech stack](#arsitektur-dan-tech-stack)
- [Alur kerja fitur](#alur-kerja-fitur)
- [Instalasi dengan Docker](#instalasi-dengan-docker)
- [Deploy publik lewat Cloudflare Tunnel](DEPLOY_CLOUDFLARE.md)
- [Instalasi lokal](#instalasi-lokal-tanpa-docker)
- [Panduan operasional](#panduan-operasional)
- [Koneksi frontend, API, dan database](#koneksi-frontend-api-dan-database)
- [Dokumentasi API](#dokumentasi-api)
- [Validasi dan format API](#validasi-dan-format-api)
- [Peta direktori dan file penting](#peta-direktori-dan-file-penting)
- [Data awal, penyimpanan, dan pemecahan masalah](#data-awal-penyimpanan-dan-pemecahan-masalah)

## Fitur dan hak akses

| Peran | Hak akses utama |
|---|---|
| `Owner` | Lintas cabang; cabang dan pengguna; katalog menu; resep; dashboard, biaya, laporan keuangan dan audit. |
| `Admin` | Dashboard manajer dan operasional pada satu atau dua cabang yang ditugaskan; kategori/produk; bahan baku dan satuan; stok, pembelian, opname, serta transfer. Endpoint POS dan shift khusus role `Employee`. |
| `Employee` | Satu cabang; POS, riwayat transaksi, dan shift kasir. |

Nama peran di token/API adalah `Owner`, `Admin`, dan `Employee`. Policy `Manager` di backend berarti **Admin**, sedangkan policy `Cashier` berarti **Employee**. Hak akses cabang tetap diperiksa di endpoint, selain pemeriksaan role.

Fitur yang tersedia:

- Login dengan JWT dan password BCrypt.
- Dashboard kasir serta ringkasan usaha dan tren penjualan.
- Cabang, pengguna, kategori, produk, gambar katalog, dan resep per produk.
- POS untuk makan di tempat, bawa pulang, dan pesanan platform.
- Sif kasir, hitung kas yang diharapkan, selisih kas, dan riwayat transaksi.
- Bahan baku, satuan, saldo stok dan kartu pergerakan stok per cabang.
- Penerimaan pembelian, pemakaian resep, limbah/konsumsi staf, stok opname, dan transfer antarcabang.
- Pengeluaran operasional, laporan laba rugi, audit selisih, dan ekspor CSV.

## Arsitektur dan tech stack

```mermaid
flowchart LR
    Browser[Browser / Next.js] -->|HTTP JSON + Bearer JWT| API[ASP.NET Core Minimal API]
    API --> App[Application: DTO, validasi, kontrak]
    App --> Infra[Infrastructure: services dan EF Core]
    Infra -->|Npgsql| DB[(PostgreSQL)]
    API --> Files[(Upload lokal / Docker volume)]
```

### Frontend

- **Next.js 16.4.6** dengan App Router, **React 19.3.0**, dan **TypeScript 5**.
- **Tailwind CSS 4.3.3** dengan `@tailwindcss/turbopack` untuk aturan CSS Turbopack.
- **Axios** sebagai HTTP client; interceptor menambahkan bearer token, menangani sesi kedaluwarsa, serta memetakan pesan error.
- **ESLint 9** dan `eslint-config-next` untuk lint.
- Tidak ada library form atau state global tambahan di `package.json`; formulir dan state halaman menggunakan React.

### Backend

- **.NET 8 / ASP.NET Core Minimal API**; API disusun sebagai endpoint groups, bukan MVC controllers.
- **Entity Framework Core 8.0.11** dan **Npgsql.EntityFrameworkCore.PostgreSQL 8.0.11** untuk PostgreSQL dan migrasi.
- **FluentValidation 11.11.0** untuk validasi payload; dipanggil melalui endpoint filter.
- **BCrypt.Net-Next 4.0.3** untuk hash/verifikasi password.
- **Microsoft.AspNetCore.Authentication.JwtBearer 8.0.11** untuk autentikasi token.
- **Swashbuckle.AspNetCore 6.6.2** untuk Swagger/OpenAPI.
- Arsitektur berlapis: `Api` menangani HTTP/auth, `Application` berisi kontrak/DTO/validasi, `Domain` berisi entitas/aturan, `Infrastructure` berisi EF Core dan implementasi service.

### Database dan Docker

- **PostgreSQL 16 Alpine** dengan volume bernama agar data bertahan saat container dibuat ulang.
- Backend production memakai image **.NET ASP.NET 8.0**; build memakai **.NET SDK 8.0**.
- Frontend production dan development memakai **Node.js 20 Alpine**.
- **Docker Compose** menghubungkan `frontend`, `backend`, dan `db` pada network Compose. Backend menghubungi database lewat hostname internal `db:5432`.
- Port host: frontend `3000`, API `5033`, PostgreSQL `5433` secara default. Port PostgreSQL dapat diubah dengan `POSTGRES_PORT`.
- Compose development memakai bind mount source, `next dev`, `dotnet watch`, dan volume tersendiri untuk `node_modules` serta `.next`.

## Alur kerja fitur

### Login, sesi, dan otorisasi

1. Halaman `/login` mengirim `username` dan `password` ke `POST /api/v1/auth/login`.
2. Backend menormalisasi username menjadi huruf kecil, mencari akun aktif, dan memverifikasi hash BCrypt.
3. Backend mengembalikan access token JWT beserta identitas dan penugasan cabang. Token berisi `UserId`, `Username`, `FullName`, `Role`, dan klaim `BranchId`.
4. Axios mengirim token sebagai `Authorization: Bearer <token>` untuk request berikutnya. Frontend menyimpan sesi Owner/Admin di `localStorage`; sesi Employee berada di `sessionStorage` agar berakhir saat tab ditutup.
5. Saat token dipakai, backend memeriksa kembali status aktif, role, dan daftar cabang terbaru user di database. Token dengan penugasan yang sudah berubah ditolak.

Masa berlaku default JWT adalah 60 menit untuk Owner/Admin dan 12 jam untuk Employee. Nilai Owner/Admin dapat diatur melalui `JWT_EXPIRATION_MINUTES`.

### Dashboard

- `/dashboard` memilih tampilan sesuai peran. Dashboard Employee menampilkan transaksi dan status sif hari ini melalui `/orders` dan `/shifts/current`.
- Dashboard Owner menggunakan ringkasan laporan, grafik tren, produk terlaris, jumlah transaksi, sif terbuka, serta peringatan stok. Dashboard Admin menyediakan akses cepat operasional inventori. Data finansial hanya tersedia pada role yang diizinkan oleh backend.
- Laporan operasional dan akuntansi yang berada di `/reports/*` merupakan endpoint Owner.

### Menu, kategori, resep, dan gambar

- Halaman kategori dan produk menggunakan komponen bersama `MasterDataPage` untuk daftar, form, filter, serta operasi tambah/ubah/nonaktifkan.
- Produk memiliki kategori, harga, status aktif, URL gambar, dan indikator `hasRecipe`.
- Endpoint kategori/produk menggunakan soft delete agar data lama tetap dapat ditampilkan pada riwayat.
- Owner mengatur resep melalui `/products/{id}/recipes`. Setiap baris menyebut bahan baku dan jumlah yang dibutuhkan untuk satu produk. Resep diperlukan untuk menghitung HPP dan mengurangi stok saat penjualan.
- Upload gambar katalog menerima JPG, PNG, atau WebP sampai 5 MB. File disimpan di `wwwroot/uploads/catalog/`, lalu API mengembalikan URL relatif.
- Ketersediaan beberapa produk minuman dicocokkan ke nama cabang melalui aturan `ProductBranchAvailability`.

### POS dan transaksi

- Employee memilih cabang yang ditugaskan, membuka sif, memilih produk, jumlah, tipe pesanan, metode pembayaran, diskon, dan jumlah uang yang dibayar.
- `POST /orders` hanya dapat membuat penjualan saat cabang memiliki sif terbuka. Backend menghitung subtotal, diskon, total, pembayaran/kembalian, HPP, lalu menyimpan order dan item.
- Jika produk mempunyai resep, jumlah bahan dikurangi dari stok cabang dan dicatat sebagai pergerakan `SALE_OUT`. Stok dapat menjadi negatif; respons menandai `hasStockWarning`.
- Jika produk tidak mempunyai resep, order tetap mencatat `hasUncostedItems`; bahan dan HPP produk itu belum dapat dihitung. Lengkapi resep agar transaksi berikutnya tercatat dengan biaya yang benar.
- Order dapat dibatalkan lewat `/orders/{id}/void` dengan alasan wajib. Order berubah menjadi `VOIDED`, bahan terkait dipulihkan dan pergerakan pembalik dicatat.
- Riwayat `/orders` dapat difilter cabang, sif, rentang waktu, dan status.

### Stok, pembelian, dan transfer

- Saldo dicatat per pasangan cabang/bahan baku. Kartu stok menyimpan jenis pergerakan, kuantitas, biaya satuan, referensi transaksi, user, dan waktu.
- Pembelian berisi satu atau lebih bahan; penerimaan menambah stok dan memperbarui biaya rata-rata tertimbang. Bukti pembelian opsional berupa JPG/PNG/WebP maksimal 5 MB.
- Konsumsi produksi mengambil kebutuhan dari resep dan menulis pergerakan stok secara atomik.
- Penyesuaian hanya mendukung `WASTE_SPOILAGE` dan `STAFF_MEAL`, dengan alasan wajib.
- Stock opname menyimpan stok sistem dan fisik, menghitung selisih, memperbarui saldo, dan mencatat pergerakan penyesuaian.
- Transfer mengurangi stok cabang asal saat dikirim dengan status `PENDING`. Cabang tujuan mengonfirmasi penerimaan untuk menambah stok tujuan dan memperbarui status.
- Peringatan stok rendah muncul bila saldo saat ini kurang dari atau sama dengan batas minimum.

### Shift, kas, biaya, dan laporan

- Employee membuka satu sif aktif untuk satu cabang dengan saldo kas awal. Cabang tidak dapat memiliki lebih dari satu sif terbuka dalam waktu bersamaan.
- Saat sif ditutup, Employee memasukkan kas fisik. Backend menghitung:

  ```text
  kas yang diharapkan = kas awal + penjualan tunai - pengeluaran tunai - pembelian tunai
  selisih kas         = kas fisik - kas yang diharapkan
  ```

- Biaya operasional Owner menyimpan cabang, kategori, deskripsi, nominal, tanggal, dan tautan bukti opsional.
- Dashboard dan laba rugi menampilkan omzet, HPP, laba kotor, margin, biaya operasional, biaya limbah/konsumsi staf, laba bersih, serta penjualan per hari, metode pembayaran, dan tipe pesanan.
- Audit selisih merangkum selisih kas sif tertutup dan selisih stock opname.
- Ekspor laba rugi mengunduh CSV UTF-8.

## Instalasi dengan Docker

### Persiapan

Pasang Docker Desktop dan pastikan Docker Engine berjalan. Dari PowerShell pada direktori repository:

```powershell
Copy-Item .env.docker.example .env
notepad .env
```

Isi nilai untuk database, JWT, dan bootstrap Owner. Jangan commit `.env` atau mengirim isinya ke chat.

| Variabel | Fungsi | Nilai awal/template |
|---|---|---|
| `POSTGRES_DB` | Database PostgreSQL aplikasi | `db_geprek_razen` |
| `POSTGRES_USER` | User PostgreSQL dan backend | `postgres` di template; dapat diubah |
| `POSTGRES_PASSWORD` | Password role PostgreSQL | Wajib diganti sebelum penggunaan |
| `POSTGRES_PORT` | Port PostgreSQL di Windows/host | `5433` |
| `JWT_ISSUER`, `JWT_AUDIENCE` | Identitas token yang diterbitkan/diverifikasi | `Razen`, `RazenClient` |
| `JWT_SECRET_KEY` | Secret untuk tanda tangan JWT | Acak minimal 32 byte |
| `JWT_EXPIRATION_MINUTES` | Masa token Owner/Admin | `60` |
| `BOOTSTRAP_OWNER_USERNAME` | Username Owner awal | `owner` |
| `BOOTSTRAP_OWNER_FULL_NAME` | Nama tampilan Owner awal | `Owner Razen` |
| `BOOTSTRAP_OWNER_PASSWORD` | Password Owner awal | Wajib diisi; tidak ada password default |
| `NEXT_PUBLIC_API_URL` | Base URL API yang dipakai browser | `http://localhost:5033/api/v1` |

Untuk membuat secret acak 32 byte pada PowerShell:

```powershell
$bytes = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
[BitConverter]::ToString($bytes).Replace('-', '')
```

Salin hasil 64 karakter hex ke `JWT_SECRET_KEY`. Ubah juga password PostgreSQL dan Owner dengan nilai yang Anda pilih.

### Mode normal

```powershell
docker compose up --build -d
```

Atau hilangkan `-d` untuk melihat log di terminal. Compose menunggu PostgreSQL sehat, menjalankan migrasi otomatis dari backend, lalu membuka:

- Frontend: <http://localhost:3000>
- API: <http://localhost:5033>
- Swagger (Development): <http://localhost:5033/swagger>
- pgAdmin dari Windows: host `localhost`, port `5433`, database `POSTGRES_DB`, user `POSTGRES_USER`, password `POSTGRES_PASSWORD`.

Untuk pgAdmin desktop gunakan nilai database dari `.env`. Jika pgAdmin berjalan di container lain, sambungkan ke hostname Compose `db` dan port internal `5432`.

### Mode development dengan hot reload

```powershell
docker compose -f compose.yaml -f compose.dev.yaml up --build
```

Next.js memantau perubahan frontend dan `dotnet watch` memantau perubahan backend. Jalankan perintah dengan kedua file Compose tersebut setiap kali memulai mode development. Untuk menghentikan foreground process tekan `Ctrl+C`; untuk menghentikan container:

```powershell
docker compose -f compose.yaml -f compose.dev.yaml down
```

### Data dan volume

Data PostgreSQL disimpan pada volume `postgres_data`; upload bukti pembelian memakai `receipt_uploads`. `docker compose down` mempertahankan volume tersebut. Perintah `docker compose down -v` menghapus volume dan **menghapus data database serta upload secara permanen**; gunakan hanya jika memang ingin menginisialisasi ulang semuanya.

## Instalasi lokal tanpa Docker

Persyaratan: .NET SDK 8, PostgreSQL, Node.js 20.9+, npm, dan `dotnet-ef` 8 bila ingin menjalankan migrasi secara manual.

### Backend

1. Buat database PostgreSQL `db_geprek_razen`.
2. Atur environment variable di terminal backend. Contoh PowerShell:

   ```powershell
   $env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=db_geprek_razen;Username=postgres;Password=PASSWORD_DATABASE"
   $env:JwtSettings__Issuer = "Razen"
   $env:JwtSettings__Audience = "RazenClient"
   $env:JwtSettings__SecretKey = "SECRET_RANDOM_MINIMAL_32_BYTE"
   $env:JwtSettings__ExpirationMinutes = "60"
   $env:BootstrapUsers__OwnerUsername = "owner"
   $env:BootstrapUsers__OwnerFullName = "Owner Razen"
   $env:BootstrapUsers__OwnerPassword = "PASSWORD_OWNER_AWAL"
   ```

   Secret JWT harus sekurang-kurangnya 32 byte UTF-8. Bootstrap password hanya dipakai jika tabel pengguna masih kosong.
3. Jalankan API dari root repository:

   ```powershell
   dotnet run --project backend/SIM.GeprekRazen.Api/SIM.GeprekRazen.Api.csproj
   ```

   Saat mulai, API menerapkan migrasi dan menginisialisasi data awal. Environment Development menyediakan Swagger pada <http://localhost:5033/swagger>.
4. Jika memilih migrasi manual, pasang `dotnet-ef` versi 8 dan jalankan:

   ```powershell
   dotnet tool install --global dotnet-ef --version 8.0.11
   dotnet ef database update --project backend/SIM.GeprekRazen.Infrastructure/SIM.GeprekRazen.Infrastructure.csproj --startup-project backend/SIM.GeprekRazen.Api/SIM.GeprekRazen.Api.csproj -- --environment Development
   ```

### Frontend

Di terminal kedua:

```powershell
Copy-Item frontend/.env.example frontend/.env.local
Set-Location frontend
npm ci
npm run dev
```

`NEXT_PUBLIC_API_URL` pada `.env.local` diarahkan ke `http://localhost:5033/api/v1`. Buka <http://localhost:3000>.

## Panduan operasional

### Owner

1. Login menggunakan username/password yang dikonfigurasi pada bootstrap awal.
2. Pastikan cabang dan data katalog awal sesuai; data demo katalog dasar dapat disunting atau dinonaktifkan.
3. Buat atau perbarui kategori dan produk, harga, status aktif, serta gambar.
4. Atur resep setiap produk yang akan dijual. Resep yang belum lengkap menyebabkan HPP dan pengurangan stok tidak tercatat untuk produk itu.
5. Buat akun Admin/Employee melalui menu Pengguna dan tetapkan satu atau dua cabang untuk Admin, tepat satu cabang untuk Employee.
6. Pantau Dashboard, Laporan, Laba Rugi, Audit Selisih, dan biaya operasional.

### Admin / manajer cabang

1. Periksa penugasan cabang pada akun.
2. Kelola kategori/produk sesuai kebutuhan, bahan baku, satuan, dan batas stok minimum.
3. Catat pembelian agar stok dan biaya rata-rata bahan diperbarui.
4. Gunakan kartu stok untuk meninjau pergerakan; catat bahan rusak/konsumsi staf, lakukan opname, dan kelola transfer.
5. Role Admin memiliki endpoint inventori/manajer. Endpoint laporan keuangan dan biaya operasional tetap khusus Owner.

### Employee / kasir

1. Masuk dengan akun Employee yang memiliki satu cabang.
2. Buka sif dan masukkan kas awal.
3. Buat transaksi POS dengan tipe pesanan, metode pembayaran, diskon bila ada, dan nominal pembayaran.
4. Tinjau transaksi; jika pembatalan diperlukan, isi alasan void yang jelas.
5. Akhiri sif dengan menghitung kas fisik dan memasukkan jumlah aktual. Cocokkan selisih terhadap kas yang diharapkan.

## Koneksi frontend, API, dan database

- Browser mengakses frontend di port `3000`. Variabel build/runtime `NEXT_PUBLIC_API_URL` mengarahkan request Axios ke `http://localhost:5033/api/v1` pada setup Docker lokal.
- Backend mempublikasikan port container `8080` ke host `5033`. CORS dikonfigurasi untuk origin `http://localhost:3000`.
- Connection string dibaca dari `ConnectionStrings:DefaultConnection`; di Compose nilainya dibentuk dari environment `POSTGRES_DB`, `POSTGRES_USER`, dan `POSTGRES_PASSWORD`, dengan host internal `db` dan port `5432`.
- `appsettings.json` hanya menyimpan konfigurasi logging dan `AllowedHosts`; kredensial koneksi tidak disimpan di sana. Environment variable memiliki prioritas atas appsettings.
- pgAdmin di Windows memakai host port `5433` (mapping ke port container `5432`); backend tidak memakai port host itu.
- Environment variable .NET menggunakan pemisah `__`, misalnya `JwtSettings__SecretKey` menjadi `JwtSettings:SecretKey` dan `ConnectionStrings__DefaultConnection` menjadi `ConnectionStrings:DefaultConnection`.

Contoh login API:

```http
POST http://localhost:5033/api/v1/auth/login
Content-Type: application/json

{
  "username": "USERNAME_OWNER_DARI_ENV",
  "password": "PASSWORD_OWNER_DARI_ENV"
}
```

Gunakan kredensial dari `.env` lokal; tidak ada akun/password universal untuk semua instalasi. Jika akun sudah pernah dibuat, mengganti variabel bootstrap tidak mengubah akun itu karena seed hanya berjalan saat belum ada user.

## Dokumentasi API

Base URL lokal: `http://localhost:5033/api/v1`. Kecuali login, endpoint di tabel memerlukan header:

```http
Authorization: Bearer <accessToken>
Content-Type: application/json
```

`{id}` adalah UUID. Parameter di kolom filter dikirim sebagai query string, misalnya `?branchId=<uuid>`. Response JSON memakai nama properti camelCase dan enum berbentuk string.

### Daftar endpoint

| Method | URL | Role | Query/body utama → response |
|---|---|---|---|
| POST | `/auth/login` | Publik | `LoginRequest` → `LoginResponse`; 401 jika login gagal. |
| GET | `/branches` | Owner, Admin | — → daftar `BranchResponse`; Admin hanya cabang tugasnya. |
| GET | `/branches/{id}` | Owner, Admin | — → `BranchResponse`. |
| GET | `/branches/transfer-targets` | Admin | — → cabang aktif tujuan transfer. |
| POST | `/branches` | Owner | `CreateBranchRequest` → 201 `BranchResponse`. |
| PUT | `/branches/{id}` | Owner | `UpdateBranchRequest` → `BranchResponse`. |
| DELETE | `/branches/{id}` | Owner | — → 204; konflik bila cabang masih dipakai. |
| GET | `/users` | Owner | — → daftar `UserResponse`. |
| GET | `/users/{id}` | Owner | — → `UserResponse`. |
| POST | `/users` | Owner | `CreateUserRequest` → 201 `UserResponse`. |
| PUT | `/users/{id}` | Owner | `UpdateUserRequest` → `UserResponse`. |
| DELETE | `/users/{id}` | Owner | — → 204. |
| GET | `/categories` | Semua role login | — → daftar kategori aktif/nonaktif. |
| GET | `/categories/{id}` | Semua role login | — → `CategoryResponse`. |
| POST | `/categories` | Owner, Admin | `CreateCategoryRequest` → 201 `CategoryResponse`. |
| PUT | `/categories/{id}` | Owner, Admin | `UpdateCategoryRequest` → `CategoryResponse`. |
| DELETE | `/categories/{id}` | Owner, Admin | — → 204; soft delete. |
| GET | `/products?categoryId=&branchId=` | Semua role login | Filter opsional → daftar `ProductResponse`. |
| GET | `/products/{id}` | Semua role login | — → `ProductResponse`. |
| POST | `/products` | Owner, Admin | `CreateProductRequest` → 201 `ProductResponse`. |
| PUT | `/products/{id}` | Owner, Admin | `UpdateProductRequest` → `ProductResponse`. |
| DELETE | `/products/{id}` | Owner, Admin | — → 204; soft delete. |
| GET | `/products/{productId}/recipes` | Owner | — → daftar `RecipeResponse`. |
| PUT | `/products/{productId}/recipes` | Owner | `BatchUpsertRecipesRequest` → daftar resep hasil simpan. |
| POST | `/catalog-images` | Owner, Admin | multipart field `image` → `{ imageUrl }`; maksimum 5 MB. |
| GET | `/raw-materials` | Owner, Admin | — → daftar `RawMaterialResponse`. |
| GET | `/raw-materials/{id}` | Owner, Admin | — → `RawMaterialResponse`. |
| POST | `/raw-materials` | Admin | `CreateRawMaterialRequest` → 201 `RawMaterialResponse`. |
| PUT | `/raw-materials/{id}` | Admin | `UpdateRawMaterialRequest` → `RawMaterialResponse`. |
| DELETE | `/raw-materials/{id}` | Admin | — → 204; konflik jika masih direferensikan. |
| GET | `/units` | Admin | — → daftar `UnitResponse`. |
| GET | `/units/{id}` | Admin | — → `UnitResponse`. |
| POST | `/units` | Admin | `CreateUnitRequest` → 201 `UnitResponse`. |
| PUT | `/units/{id}` | Admin | `UpdateUnitRequest` → `UnitResponse`. |
| DELETE | `/units/{id}` | Admin | — → 204; konflik jika masih digunakan. |
| GET | `/stocks?branchId=` | Admin | Cabang opsional sesuai akses → daftar `BranchStockResponse`. |
| GET | `/stocks/movements?branchId=&rawMaterialId=&referenceId=` | Admin | Filter opsional → daftar `StockMovementResponse`. |
| GET | `/stocks/movements/{id}` | Admin | — → `StockMovementResponse`. |
| POST | `/stocks/consumptions` | Admin | `CreateProductionConsumptionRequest` → 201 `ProductionConsumptionResponse`. |
| POST | `/stocks/adjustments` | Admin | `CreateStockAdjustmentRequest` → 201 `StockAdjustmentResponse`. |
| GET | `/purchases?branchId=` | Admin | Cabang opsional sesuai akses → daftar `PurchaseResponse`. |
| GET | `/purchases/{id}` | Admin | — → `PurchaseResponse`. |
| POST | `/purchases` | Admin | multipart `request` JSON + `receipt` opsional → 201 `PurchaseResponse`. |
| GET | `/stock-opnames?branchId=` | Admin | Filter cabang → daftar `StockOpnameResponse`. |
| GET | `/stock-opnames/{id}` | Admin | — → `StockOpnameResponse`. |
| POST | `/stock-opnames` | Admin | `CreateStockOpnameRequest` → 201 `StockOpnameResponse`. |
| GET | `/stock-transfers?branchId=` | Admin | Filter cabang → daftar `StockTransferResponse`. |
| GET | `/stock-transfers/{id}?branchId=` | Admin | — → `StockTransferResponse`. |
| POST | `/stock-transfers` | Admin | `CreateStockTransferRequest` → 201 `StockTransferResponse`. |
| PUT | `/stock-transfers/{id}/receive?branchId=` | Admin | Tidak ada body → `StockTransferResponse` diterima. |
| GET | `/shifts?branchId=&from=&to=` | Employee | Filter opsional → daftar `DailyShiftResponse`. |
| GET | `/shifts/current?branchId=` | Employee | `branchId` diperlukan → `DailyShiftResponse` atau 404 bila tidak ada sif aktif. |
| POST | `/shifts/open` | Employee | `OpenDailyShiftRequest` → 201 `DailyShiftResponse`. |
| POST | `/shifts/{id}/close` | Employee | `CloseDailyShiftRequest` → `DailyShiftResponse`. |
| GET | `/orders?branchId=&shiftId=&from=&to=&status=` | Employee | Filter opsional → daftar `OrderResponse`. |
| GET | `/orders/{id}` | Employee | — → `OrderResponse`. |
| POST | `/orders` | Employee | `CreateOrderRequest` → 201 `OrderResponse`. |
| POST | `/orders/{id}/void` | Employee | `VoidOrderRequest` → `OrderResponse` berstatus void. |
| GET | `/expenses?branchId=&from=&to=` | Owner | Filter opsional → daftar `ExpenseResponse`. |
| GET | `/expenses/{id}` | Owner | — → `ExpenseResponse`. |
| POST | `/expenses` | Owner | `CreateExpenseRequest` → 201 `ExpenseResponse`. |
| PUT | `/expenses/{id}` | Owner | `UpdateExpenseRequest` → `ExpenseResponse`. |
| DELETE | `/expenses/{id}` | Owner | — → 204. |
| GET | `/reports/dashboard?branchId=&startDate=&endDate=` | Owner | Filter tanggal/cabang opsional → `DashboardReportResponse`. |
| GET | `/reports/profit-loss?branchId=&startDate=&endDate=` | Owner | Filter tanggal/cabang opsional → `ProfitLossReportResponse`. |
| GET | `/reports/discrepancies?branchId=&startDate=&endDate=` | Owner | Filter tanggal/cabang opsional → `DiscrepanciesReportResponse`. |
| GET | `/reports/profit-loss/export?branchId=&startDate=&endDate=` | Owner | Filter tanggal/cabang opsional → file CSV UTF-8. |

Endpoint branch-scoped menolak `branchId` yang bukan penugasan pemanggil. Owner dapat meminta lintas cabang pada endpoint yang memang mendukungnya. Endpoint Admin/Employee mengikuti role policy; menjadi Owner tidak otomatis memberi akses ke endpoint yang policy-nya khusus Admin atau Employee.

### Bentuk request utama

Semua contoh di bawah adalah JSON camelCase kecuali disebut multipart.

| DTO | Bentuk payload |
|---|---|
| `LoginRequest` | `{ "username": "...", "password": "..." }` |
| `CreateBranchRequest` | `{ "name": "...", "address": "..." }`; update menambahkan `isActive`. |
| `CreateUserRequest` | `{ "fullName": "...", "username": "...", "password": "...", "role": "Admin", "branchIds": ["<uuid>"] }`; Owner memakai `branchIds: []`, Employee tepat satu cabang, Admin satu atau dua. |
| `UpdateUserRequest` | `fullName`, `username`, `role`, `branchIds`, `isActive`, dan `password` opsional. Password kosong/tidak dikirim mempertahankan password lama. |
| `CreateCategoryRequest` | `{ "name": "...", "imageUrl": null }`; update menambahkan `isActive`. |
| `CreateProductRequest` | `{ "categoryId": "<uuid>", "name": "...", "price": 12000, "imageUrl": null }`; update menambahkan `isActive`. |
| `BatchUpsertRecipesRequest` | `{ "items": [{ "rawMaterialId": "<uuid>", "quantityRequired": 0.15 }] }`; item berarti kebutuhan untuk satu produk. |
| `CreateRawMaterialRequest` | `{ "unitId": "<uuid>", "name": "Ayam", "minimumStock": 2 }`. Update memakai bentuk yang sama. |
| `CreateUnitRequest` | `{ "name": "kg" }`; bentuk yang sama untuk update. |
| `CreatePurchaseRequest` | `{ "branchId": "<uuid>", "supplierName": "...", "purchaseDate": "2026-12-14T09:00:00Z", "paymentMethod": "CASH", "notes": null, "items": [{ "rawMaterialId": "<uuid>", "unitId": "<uuid>", "quantity": 5, "unitPrice": 30000 }] }`. Kirim JSON ini sebagai field form `request`; lampirkan file opsional di field `receipt`. |
| `CreateProductionConsumptionRequest` | `{ "branchId": "<uuid>", "productId": "<uuid>", "productQuantity": 5, "referenceId": null, "notes": null }`. |
| `CreateStockAdjustmentRequest` | `{ "branchId": "<uuid>", "rawMaterialId": "<uuid>", "movementType": "WASTE_SPOILAGE", "quantity": 0.5, "reason": "..." }`. Jenis yang diterima: `WASTE_SPOILAGE`, `STAFF_MEAL`. |
| `CreateStockOpnameRequest` | `{ "branchId": "<uuid>", "opnameDate": "2026-12-14T09:00:00Z", "notes": null, "items": [{ "rawMaterialId": "<uuid>", "physicalStock": 4.25, "reason": "..." }] }`. |
| `CreateStockTransferRequest` | `{ "fromBranchId": "<uuid>", "toBranchId": "<uuid>", "rawMaterialId": "<uuid>", "quantity": 2, "notes": null }`. |
| `OpenDailyShiftRequest` | `{ "branchId": "<uuid>", "openingCash": 200000, "notes": null }`. |
| `CloseDailyShiftRequest` | `{ "actualCash": 450000, "notes": null }`. |
| `CreateOrderRequest` | `{ "branchId": "<uuid>", "orderType": "DINE_IN", "paymentMethod": "CASH", "discountAmount": 0, "paidAmount": 30000, "items": [{ "productId": "<uuid>", "quantity": 2 }] }`. |
| `VoidOrderRequest` | `{ "voidReason": "..." }`. |
| `CreateExpenseRequest` | `{ "branchId": "<uuid>", "category": "GAS", "description": "...", "amount": 50000, "expenseDate": "2026-12-14T09:00:00Z", "receiptImageUrl": null }`. Update tidak menerima `branchId`. |

### Bentuk response utama

Properti response berasal dari record pada `Application/DTOs` dan diserialisasi camelCase.

| Response | Data utama |
|---|---|
| `LoginResponse` | `accessToken`, `tokenType`, `expiresAt`, `user`; user memuat id, username, nama, role, cabang utama dan daftar cabang. |
| `BranchResponse` | id, nama, alamat, status aktif, waktu dibuat. |
| `UserResponse` | id, username, nama, role, status, cabang dan daftar cabang; password/hash tidak pernah dikembalikan. |
| `CategoryResponse` / `ProductResponse` | data katalog, status, gambar, waktu dibuat; produk juga memuat nama kategori dan `hasRecipe`. |
| `RecipeResponse` | produk, bahan baku, satuan, kuantitas resep. |
| `BranchStockResponse` / `StockMovementResponse` | saldo, batas minimum, biaya rata-rata/status stok rendah; atau baris kartu stok dengan tipe dan referensi. |
| `PurchaseResponse` | cabang, pemasok, metode/tanggal pembayaran, total, bukti, catatan, dan daftar item. |
| `StockOpnameResponse` / `StockTransferResponse` | sesi dan item selisih opname; atau asal/tujuan, kuantitas, status transfer, pengirim/penerima. |
| `DailyShiftResponse` | waktu buka/tutup, kas awal, total tunai, kas harapan, kas aktual, selisih dan status. |
| `OrderResponse` | nomor/status, cabang/sif/kasir, tipe/metode pembayaran, subtotal/diskon/total/HPP/pembayaran/kembalian, flags stok/HPP, dan item. |
| `ExpenseResponse` | cabang, sif opsional, user, kategori, deskripsi, nominal, tanggal, dan bukti. |
| `DashboardReportResponse` | KPI, jumlah transaksi/HPP belum tercatat, sif aktif, stok rendah, produk terlaris, tren omzet. |
| `ProfitLossReportResponse` | omzet, rincian tipe/metode, HPP, laba kotor/margin, biaya, biaya limbah/staf, laba bersih, penjualan harian. |
| `DiscrepanciesReportResponse` | selisih kas sif dan selisih sistem/fisik dari opname. |

## Validasi dan format API

- Login: username wajib maksimal 80 karakter; password wajib maksimal 72 karakter.
- Pembuatan/penggantian password user: 8–72 karakter. Password di database hanya disimpan sebagai BCrypt hash.
- Resep: kuantitas wajib positif dan bahan tidak boleh berulang dalam satu resep.
- Pembelian/opname wajib berisi item; bahan tidak boleh berulang di daftar yang sama; kuantitas harus positif.
- Order wajib memiliki item dan satu produk hanya boleh muncul sekali pada payload; jumlah produk 1–10.000. Diskon/pembayaran tidak negatif.
- Transfer harus memiliki cabang asal/tujuan berbeda dan kuantitas positif.
- Rentang `from`/`to` atau `startDate`/`endDate` harus berurutan.
- Upload katalog dan bukti pembelian: JPG/PNG/WebP, maksimum 5 MB; bukti pembelian memakai multipart. Request multipart dibatasi 6 MB.
- `400` validasi/request, `401` tidak autentik/akun tidak valid, `403` role/cabang tidak berhak, `404` data tidak tersedia, `409` konflik status/data, `413` berkas terlalu besar. Error bisnis memakai Problem Details; validasi FluentValidation mengembalikan `ValidationProblem`.
- Konverter `JsonStringEnumConverter` membuat enum berupa string. Contoh enum: `OrderType` (`DINE_IN`, `TAKE_AWAY`, `GOFOOD`, `GRABFOOD`, `SHOPEEFOOD`), `OrderPaymentMethod` (`CASH`, `QRIS`, `ONLINE_PLATFORM`), `PaymentMethod` pembelian (`CASH`, `TRANSFER`, `QRIS`), status order (`COMPLETED`, `VOIDED`), sif (`OPEN`, `CLOSED`), dan transfer (`PENDING`, `RECEIVED`, `REJECTED`). Lihat semua enum di `Domain/Enums`.

Swagger di environment Development adalah referensi schema OpenAPI yang dibuat langsung dari endpoint dan DTO backend.

## Peta direktori dan file penting

```text
.
├── compose.yaml                         # stack Docker normal: PostgreSQL, API, frontend
├── compose.dev.yaml                     # override hot reload untuk frontend/backend
├── .env.docker.example                  # template variabel lokal (tanpa nilai rahasia aktif)
├── .dockerignore                        # mengecilkan context build backend
├── README.md
├── backend/
│   ├── Dockerfile                       # build/publish dan target development dotnet watch
│   ├── SIM.GeprekRazen.sln
│   ├── SIM.GeprekRazen.Api/
│   │   ├── Program.cs                   # DI, JWT, CORS, migrasi, middleware, route groups
│   │   ├── appsettings.json              # logging/AllowedHosts; tidak berisi password DB
│   │   ├── Configuration/JwtSettings.cs  # bentuk konfigurasi JWT
│   │   ├── Services/AuthService.cs       # login, verifikasi BCrypt, penerbitan JWT
│   │   ├── Endpoints/                    # semua route HTTP (lihat daftar di bawah)
│   │   ├── Filters/ValidationEndpointFilter.cs
│   │   ├── Middleware/ApiExceptionHandler.cs
│   │   └── *.http                        # request manual untuk smoke check API
│   ├── SIM.GeprekRazen.Application/
│   │   ├── DTOs/                         # request dan response API
│   │   ├── Services/ServiceContracts.cs  # interface service yang dipakai API
│   │   ├── Validation/RequestValidators.cs
│   │   ├── Exceptions/                   # konflik resource dan akses cabang
│   │   └── DependencyInjection.cs
│   ├── SIM.GeprekRazen.Domain/
│   │   ├── Entities/                     # entity tabel dan relasinya
│   │   ├── Enums/                        # role/status/tipe transaksi dan pergerakan
│   │   └── Rules/ProductBranchAvailability.cs
│   └── SIM.GeprekRazen.Infrastructure/
│       ├── Persistence/AppDbContext.cs    # mapping EF Core ke PostgreSQL
│       ├── Persistence/DbInitializer.cs  # akun Owner awal dan seed katalog dasar
│       ├── Persistence/UtcDateTime.cs
│       ├── Migrations/                   # skema database bertahap
│       └── Services/                     # implementasi branch/catalog/inventory/ops/report
└── frontend/
    ├── Dockerfile                        # build, dev, runtime Next.js
    ├── package.json / package-lock.json  # package dan versi terkunci npm
    ├── next.config.ts                    # cache components, partial prefetch, Turbopack CSS
    ├── .env.example                      # URL API lokal
    ├── .dockerignore                     # mencegah node_modules/.next/.env masuk context
    ├── src/app/
    │   ├── layout.tsx, page.tsx, globals.css
    │   ├── login/page.tsx
    │   └── (protected)/                   # halaman setelah login
    ├── src/components/                    # komponen bersama
    ├── src/lib/api.ts                     # Axios, bearer token, error mapping
    ├── src/lib/auth.ts                    # session storage dan role helpers
    ├── src/lib/reports.ts                 # tipe dan format laporan
    └── public/                            # logo, latar, gambar menu
```

### Route dan halaman frontend

| Halaman | Fungsi |
|---|---|
| `/login` | Form login dan penyimpanan sesi. |
| `/dashboard` | Dashboard sesuai role. |
| `/pos`, `/orders`, `/shifts` | Kasir, riwayat/void transaksi, dan sif. |
| `/branches`, `/users` | Cabang dan akun pengguna. |
| `/categories`, `/products`, `/products/[id]/recipes` | Kategori, produk, dan resep produk. |
| `/raw-materials`, `/units` | Master bahan dan satuan. |
| `/stocks`, `/stocks/waste`, `/stocks/opname`, `/stocks/transfers`, `/purchases` | Saldo/kartu stok, penyesuaian, opname, transfer, pembelian. |
| `/expenses`, `/reports`, `/reports/profit-loss`, `/reports/audit` | Pengeluaran, dashboard laporan, laba rugi, audit selisih. |

### Endpoint file backend

| File | Route group/fungsi |
|---|---|
| `AuthEndpoints.cs` | Login. |
| `BranchEndpoints.cs`, `UserEndpoints.cs` | Cabang dan pengguna. |
| `CategoryEndpoints.cs`, `ProductEndpoints.cs`, `CatalogImageEndpoints.cs` | Katalog, resep, gambar. |
| `RawMaterialEndpoints.cs`, `UnitEndpoints.cs` | Master inventori. |
| `StockEndpoints.cs`, `PurchaseEndpoints.cs`, `StockOpnameEndpoints.cs`, `StockTransferEndpoints.cs` | Saldo, kartu stok, penerimaan, opname, transfer. |
| `DailyShiftEndpoints.cs`, `OrderEndpoints.cs`, `ExpenseEndpoints.cs` | Shift, POS, biaya operasional. |
| `ReportEndpoints.cs` | Dashboard, laba rugi, audit dan CSV. |

### Service Infrastructure

| File | Tanggung jawab |
|---|---|
| `BranchService.cs`, `UserService.cs` | CRUD cabang dan akun; assignment cabang serta hash password. |
| `CategoryService.cs`, `ProductService.cs`, `RecipeService.cs` | Katalog, status aktif, produk, dan batch resep. |
| `UnitService.cs`, `RawMaterialService.cs` | Satuan dan master bahan baku. |
| `InventoryService.cs` | Saldo, pembelian, pergerakan, konsumsi resep, penyesuaian, opname, dan transfer. |
| `OperationsService.cs` | Shift, order POS, perhitungan pembayaran, void, dan HPP order. |
| `ReportService.cs` | Dashboard, laba rugi, dan laporan discrepancy. |

### Entity dan komponen bersama

- Entity domain: `Branch`, `User`, `UserBranch`, `ProductCategory`, `Product`, `Recipe`, `Unit`, `RawMaterial`, `BranchStock`, `Purchase`/`PurchaseItem`, `StockMovement`, `StockOpname`/`StockOpnameItem`, `StockTransfer`, `DailyShift`, `Order`/`OrderItem`, dan `Expense`.
- `AppDbContext` memetakan entity ke tabel PostgreSQL, relasi foreign key, batas presisi nominal/kuantitas, dan unique index. `Migrations` menyimpan perubahan skema berurutan.
- `CashierDashboard.tsx` merangkum aktivitas kasir; `MasterDataPage.tsx` menyediakan CRUD master data; `InventoryCommon.tsx` dan `OperationsCommon.tsx` menyediakan fetch/filter cabang, format nilai, dan elemen form bersama.
- `ErrorPopupProvider.tsx` menampilkan notifikasi API global; `FinanceNavigation.tsx` mengelompokkan navigasi laporan Owner.

### Script developer

```powershell
# Backend
dotnet build backend/SIM.GeprekRazen.sln

# Frontend, dari folder frontend
npm run lint
npm run build
```

File `*.http` di project API menyediakan request manual untuk beberapa skenario. Gunakan environment variable/token sesuai lingkungan sebelum menjalankannya.

## Data awal, penyimpanan, dan pemecahan masalah

- Setelah migrasi, `DbInitializer` memastikan dua cabang operasional, kategori, satuan, produk, bahan baku, dan baris saldo stok awal ada. Seed memakai nama untuk menghindari duplikasi saat restart.
- Jika tabel pengguna kosong, initializer membuat satu Owner dengan `BOOTSTRAP_OWNER_USERNAME` (default `owner`), `BOOTSTRAP_OWNER_FULL_NAME`, dan password `BOOTSTRAP_OWNER_PASSWORD`. Tidak ada password demo yang otomatis dipakai. Jika database sudah memiliki user, konfigurasi bootstrap tidak mereset password lama.
- Upload bukti pembelian disimpan pada `wwwroot/uploads/receipts`; gambar katalog berada di `wwwroot/uploads/catalog`. Pastikan direktori/volume tersebut persisten jika menjalankan container.
- Migrasi dijalankan dengan `Database.MigrateAsync()` pada startup API. Migration source berada di `SIM.GeprekRazen.Infrastructure/Migrations`.
- Produk/kategori dinonaktifkan secara lunak. Penghapusan bahan/satuan/cabang dapat ditolak bila masih direferensikan data lain.

Jika API tidak mulai, periksa log dan pastikan `JWT_SECRET_KEY` sekurang-kurangnya 32 byte serta database sehat:

```powershell
docker compose ps
docker compose logs --tail 100 backend
docker compose logs --tail 50 db
```

Jika login 401, pastikan username/password akun aplikasi sesuai. Password Owner awal hanya digunakan pada database tanpa pengguna; mengubah `BOOTSTRAP_OWNER_PASSWORD` sesudah akun dibuat tidak mengubah hash akun yang sudah tersimpan. Jika pgAdmin gagal autentikasi, pastikan yang dipakai adalah `POSTGRES_PASSWORD`, bukan password Owner atau `JWT_SECRET_KEY`, lalu cek port host `POSTGRES_PORT`.

## Kontribusi

Perubahan backend sebaiknya mengikuti pemisahan endpoint/API, kontrak Application, aturan Domain, dan implementasi Infrastructure. Perubahan endpoint harus disertai pembaruan schema/validator bila bentuk request berubah. Frontend memakai path route di tabel dan HTTP client bersama `src/lib/api.ts`.
