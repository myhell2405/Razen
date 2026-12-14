# Deploy publik dengan Cloudflare Tunnel

Panduan ini mengekspos frontend SIM Razen dan API melalui dua hostname HTTPS Cloudflare, sementara PostgreSQL tetap privat. Contoh hostname yang dipakai:

- Frontend: `pos.example.com`
- API: `api.example.com`

Ganti keduanya dengan domain milik Anda yang nameserver-nya sudah dikelola Cloudflare. Cloudflare Tunnel membuat koneksi keluar dari server ke Cloudflare, jadi router tidak memerlukan port-forward inbound. Lihat [prasyarat Tunnel](https://developers.cloudflare.com/tunnel/get-started/) dan [panduan tunnel lokal](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/do-more-with-tunnels/local-management/create-local-tunnel/).

## Topologi yang dipakai

```text
Browser --HTTPS--> Cloudflare edge --Tunnel--> cloudflared container
                                                ├── pos.example.com --> frontend:3000
                                                └── api.example.com --> backend:8080 --> db:5432
```

HTTPS berakhir di Cloudflare. Lalu lintas dari `cloudflared` ke service di network Docker memakai HTTP internal. Browser tetap menggunakan HTTPS untuk kedua hostname sehingga request API tidak menjadi mixed content. PostgreSQL tidak memiliki hostname publik di tunnel dan port host Compose hanya bind ke loopback.

## 1. Siapkan domain dan install `cloudflared`

1. Tambahkan domain ke Cloudflare dan selesaikan pengalihan nameserver ke Cloudflare. Aktifkan/cek Universal SSL untuk zone tersebut.
2. Install CLI `cloudflared` pada Windows atau Linux. CLI host dipakai untuk login, membuat tunnel, dan membuat DNS route; tunnel yang terus berjalan nantinya dijalankan oleh service Compose.

### Windows

Unduh dan install MSI Windows dari [Cloudflare Downloads](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/). Buka PowerShell baru, lalu pastikan CLI terdeteksi:

```powershell
cloudflared --version
```

Jika perintah belum dikenal, jalankan `cloudflared.exe` dari lokasi instalasi atau tambahkan lokasinya ke `PATH`.

### Linux Debian/Ubuntu

```bash
sudo mkdir -p --mode=0755 /usr/share/keyrings
curl -fsSL https://pkg.cloudflare.com/cloudflare-main.gpg \
  | sudo tee /usr/share/keyrings/cloudflare-main.gpg >/dev/null
echo "deb [signed-by=/usr/share/keyrings/cloudflare-main.gpg] https://pkg.cloudflare.com/cloudflared any main" \
  | sudo tee /etc/apt/sources.list.d/cloudflared.list
sudo apt-get update
sudo apt-get install cloudflared
cloudflared --version
```

Untuk distribusi lain gunakan paket resmi pada [halaman Downloads](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/).

## 2. Login, buat tunnel, dan DNS route

Jalankan dari terminal user yang sama pada server. Perintah login membuka browser untuk memilih akun dan zone Cloudflare; file `cert.pem` disimpan pada direktori cloudflared user tersebut.

```powershell
cloudflared tunnel login
cloudflared tunnel create razen-pos
cloudflared tunnel list
```

Di Linux perintahnya sama. Simpan UUID yang ditampilkan dari `tunnel create`; contoh di bawah menggunakannya pada `$tunnelId`. Tunnel lokal juga menghasilkan file kredensial JSON `<UUID>.json`.

Buat kedua DNS route ke tunnel yang sama:

```powershell
cloudflared tunnel route dns razen-pos pos.example.com
cloudflared tunnel route dns razen-pos api.example.com
```

```bash
cloudflared tunnel route dns razen-pos pos.example.com
cloudflared tunnel route dns razen-pos api.example.com
```

Perintah ini membuat record CNAME ke tunnel Cloudflare. Jika hostname sudah memiliki record DNS lain, hapus/ganti record yang bentrok atau pilih hostname lain. Dokumentasi Cloudflare: [buat tunnel lokal dan DNS route](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/do-more-with-tunnels/local-management/create-local-tunnel/).

## 3. Siapkan konfigurasi tunnel di repository

Dari root repository:

```powershell
New-Item -ItemType Directory -Force cloudflared | Out-Null
Copy-Item cloudflared/config.yml.example cloudflared/config.yml
```

Linux:

```bash
mkdir -p cloudflared
cp cloudflared/config.yml.example cloudflared/config.yml
```

Salin file `<UUID>.json` dari direktori default cloudflared user ke `cloudflared/credentials.json` di repository. File credential dan konfigurasi aktif sudah diabaikan oleh Git dan `.dockerignore`.

PowerShell:

```powershell
$tunnelId = "GANTI_DENGAN_UUID_TUNNEL"
Copy-Item "$env:USERPROFILE\.cloudflared\$tunnelId.json" cloudflared\credentials.json
notepad cloudflared\config.yml
```

Linux:

```bash
TUNNEL_ID="GANTI_DENGAN_UUID_TUNNEL"
cp "$HOME/.cloudflared/$TUNNEL_ID.json" cloudflared/credentials.json
chmod 600 cloudflared/credentials.json
nano cloudflared/config.yml
```

Isi `cloudflared/config.yml` dengan UUID dan hostname Anda. Template repository berisi:

```yaml
tunnel: GANTI_DENGAN_UUID_TUNNEL
credentials-file: /etc/cloudflared/credentials.json

ingress:
  - hostname: pos.example.com
    service: http://frontend:3000
  - hostname: api.example.com
    service: http://backend:8080
  - service: http_status:404
```

Urutan ingress penting: hostname yang spesifik diletakkan sebelum catch-all `http_status:404`. Nama `frontend` dan `backend` adalah service Compose, bukan alamat host. Jangan menggantinya dengan `localhost` saat `cloudflared` berjalan di container.

Atur `CLOUDFLARE_TUNNEL_ID` di `.env` ke UUID yang sama dengan field `tunnel:` pada `cloudflared/config.yml`. Compose meneruskan UUID itu ke perintah `cloudflared tunnel run`.

## 4. Konfigurasikan URL frontend dan CORS backend

Buka `.env` di root repository dan sesuaikan nilai berikut:

```env
NEXT_PUBLIC_API_URL=https://api.example.com/api/v1
FRONTEND_URL=https://pos.example.com
```

Nilai `NEXT_PUBLIC_API_URL` dipakai browser dan dibundel ketika Next.js dibuild. Karena itu frontend harus dibuild ulang setiap kali hostname API berubah.

Backend membaca `FRONTEND_URL` melalui konfigurasi .NET `Cors:AllowedOrigins`. Origin harus berisi scheme dan hostname frontend, tanpa path dan tanpa slash terakhir, misalnya `https://pos.example.com`. API dapat diakses pada subdomain berbeda karena frontend mengirim request langsung ke URL HTTPS API.

Di mode lokal biasa biarkan:

```env
NEXT_PUBLIC_API_URL=http://localhost:5033/api/v1
FRONTEND_URL=http://localhost:3000
```

`FRONTEND_URL` menghasilkan environment `Cors__AllowedOrigins__0` di container backend. Untuk frontend tambahan, tambahkan origin eksplisit berikutnya di konfigurasi CORS backend; jangan mengganti daftar dengan wildcard `*`.

## 5. Jalankan stack dan Tunnel sebagai background service

Dari root repository, setelah `.env`, `cloudflared/config.yml`, dan `cloudflared/credentials.json` siap:

```powershell
docker compose -f compose.yaml -f compose.cloudflare.yaml config --quiet
docker compose -f compose.yaml -f compose.cloudflare.yaml up --build -d
```

Perintah identik dapat dijalankan pada Linux. File `compose.cloudflare.yaml` menambahkan container `cloudflared` dengan `restart: unless-stopped`; tunnel dimulai otomatis saat stack dimulai dan container akan dicoba ulang setelah proses gagal.

Untuk otomatis menyala setelah server reboot:

- **Windows:** aktifkan Docker Desktop agar otomatis start saat user login, dan pastikan Docker Engine berjalan. Compose menghidupkan kembali container dengan restart policy.
- **Linux:** aktifkan Docker saat boot dengan `sudo systemctl enable --now docker`. Container `cloudflared` memakai restart policy Compose.

Tunnel tidak perlu dipasang sebagai Windows Service/systemd service terpisah saat service Compose dipakai. Jangan menjalankan dua connector untuk konfigurasi yang sama kecuali memang ingin menambah replika tunnel.

Periksa container dan log:

```powershell
docker compose -f compose.yaml -f compose.cloudflare.yaml ps
docker compose -f compose.yaml -f compose.cloudflare.yaml logs -f cloudflared
```

Linux menggunakan perintah yang sama. Status tunnel dapat dicek dari Cloudflare Dashboard → **Networking → Tunnels**; status normal adalah `Healthy`. `cloudflared` membutuhkan koneksi outbound ke jaringan Cloudflare; firewall server sebaiknya mengizinkan koneksi tunnel yang diperlukan (umumnya port `7844`).

Buka:

- `https://pos.example.com` untuk frontend.
- `https://api.example.com/swagger` untuk Swagger (backend Compose saat ini memakai environment `Development`).
- `https://api.example.com/api/v1/...` untuk API.

Restart setelah mengubah `.env`, route, atau config tunnel:

```powershell
docker compose -f compose.yaml -f compose.cloudflare.yaml up --build -d
```

`NEXT_PUBLIC_API_URL` memerlukan rebuild frontend; CORS/secret memerlukan recreate backend. Perintah `up --build -d` di atas menerapkan keduanya.

Untuk mematikan aplikasi tanpa menghapus database:

```powershell
docker compose -f compose.yaml -f compose.cloudflare.yaml down
```

Hindari `down -v` kecuali memang ingin menghapus volume database dan upload.

## Alternatif: menjalankan `cloudflared` sebagai service host

Service Docker Compose di atas adalah pilihan utama karena ia dapat mengakses `frontend` dan `backend` lewat DNS internal Compose. Jika memilih service host native, ganti tujuan ingress menjadi `http://127.0.0.1:3000` untuk frontend dan `http://127.0.0.1:5033` untuk backend, lalu jangan jalankan service Compose `cloudflared` bersamaan.

Konfigurasi lokal `cloudflared` harus berada di direktori yang dapat dibaca oleh akun service. Cloudflare mendokumentasikan `cloudflared service install` untuk Windows dan Linux; pada Linux gunakan path config absolut saat `sudo` agar file di home user tidak terlewat. Lihat [service Windows](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/do-more-with-tunnels/local-management/as-a-service/windows/) dan [service Linux](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/do-more-with-tunnels/local-management/as-a-service/linux/).

## Variabel dan keamanan

- Jangan commit `.env`, `cloudflared/credentials.json`, `cloudflared/config.yml`, atau `cert.pem`. File lokal tersebut berisi secret tunnel dan sudah tercakup dalam ignore rules.
- Pakai `POSTGRES_PASSWORD`, `JWT_SECRET_KEY`, dan bootstrap Owner yang unik. `JWT_SECRET_KEY` wajib minimal 32 byte.
- Compose hanya bind port `3000`, `5033`, dan `POSTGRES_PORT` pada `127.0.0.1`. Tunnel meneruskan request melalui network Docker dan tidak membuka PostgreSQL ke internet.
- Hostname publik dapat diakses siapa pun yang mengetahui domain. Login aplikasi tetap diwajibkan untuk endpoint privat. Untuk membatasi akses organisasi, evaluasi Cloudflare Access dan kebijakan identitas sebelum hostname dibagikan.
- Bukti pembelian dan gambar katalog tersimpan pada volume/direktori lokal; siapkan backup database dan upload.
- Untuk firewall jaringan yang ketat, koneksi tunnel bersifat outbound. Cloudflare menyarankan memeriksa akses ke port `7844`; lihat [konektivitas Tunnel](https://developers.cloudflare.com/tunnel/get-started/).

## Troubleshooting

| Gejala | Pemeriksaan |
|---|---|
| Tunnel `DOWN` | Lihat `docker compose ... logs cloudflared`; pastikan UUID cocok, credential JSON sesuai tunnel, server bisa keluar ke Cloudflare, dan `config.yml` valid. |
| `cloudflared` tidak bisa resolve `frontend`/`backend` | Pastikan memakai kedua file Compose dan service berada pada project/network Compose yang sama. Target harus `http://frontend:3000` dan `http://backend:8080`. |
| Frontend tampil tetapi API gagal | Pastikan `NEXT_PUBLIC_API_URL` menggunakan `https://api.<domain>/api/v1`, rebuild frontend, dan pastikan route `api.<domain>` masuk ke backend:8080. |
| Error CORS | Pastikan `FRONTEND_URL` sama persis dengan origin yang terlihat di address bar, memakai `https://`, tanpa path/trailing slash; recreate backend. |
| Mixed content | Pastikan `NEXT_PUBLIC_API_URL` tidak masih `http://localhost:5033` atau URL HTTP lain pada build publik. |
| DNS tidak resolve | Pastikan `cloudflared tunnel route dns` berhasil untuk kedua hostname, zone aktif di Cloudflare, dan hostname tidak bentrok dengan record lama. |
| Gambar/upload tidak muncul setelah recreate | Pastikan volume `receipt_uploads` dan data direktori upload dipertahankan. Hindari `docker compose down -v`. |

## Referensi resmi

- [Cloudflare Tunnel: Get started](https://developers.cloudflare.com/tunnel/get-started/)
- [Create locally-managed tunnel](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/do-more-with-tunnels/local-management/create-local-tunnel/)
- [Install/download cloudflared](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/)
- [Configuration file and ingress](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/do-more-with-tunnels/local-management/configuration-file/)
- [Run as a Windows service](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/do-more-with-tunnels/local-management/as-a-service/windows/)
- [Run as a Linux service](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/do-more-with-tunnels/local-management/as-a-service/linux/)
