# SOP_NEW

Panduan ringkas ini disusun ulang dari struktur proyek dan konfigurasi aplikasi.

Aplikasi ERP menggunakan ASP.NET Core 8. Lihat [kebutuhan ERP](docs/erp/README.md) dan [analisis aplikasi](docs/analysis/README.md).

## Menjalankan aplikasi

Pasang .NET 8 SDK. Dari direktori utama, jalankan perintah berikut.

```sh
dotnet restore SOP_NEW.sln
dotnet build SOP_NEW.sln
```

Gunakan struktur SOP/appsettings.json sebagai acuan untuk membuat SOP/appsettings.Local.json. Sesuaikan koneksi database dan konfigurasi rahasia dengan lingkungan lokal. Simpan kunci enkripsi dengan aman agar data yang sudah dienkripsi tetap dapat dibaca. Jangan commit konfigurasi lokal.

```sh
dotnet run --project SOP
```

## Pengujian

Jalankan `dotnet test SOP.Tests` untuk tes .NET. Konfigurasi Playwright tersedia di SOP.E2ETests.
