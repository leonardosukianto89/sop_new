namespace SOP.Pages.Help;

internal static class PresenceGuides
{
    public static IReadOnlyList<ProductGuide> All { get; } =
    [
        new("daily-check-in", "Melakukan Daily Check In dan Check Out",
            "Ambil foto masuk, catat lokasi GPS, dan periksa jam absensi harian.",
            "~/Presence/DailyCheckIn", [],
            [
                "Buka aplikasi melalui HTTPS. Pilih company tempat Anda bekerja di pemilih workspace, lalu buka Daily Check In dari sidebar.",
                "Tekan Buka Kamera, izinkan akses kamera, lalu tekan Ambil Foto. Periksa hasilnya. Gunakan Ambil Ulang jika foto perlu diganti.",
                "Tekan Check In dan izinkan akses lokasi. Setelah berhasil, detail Presence menampilkan jam dan foto masuk. Gunakan tombol Check Out di detail saat selesai bekerja.",
                "Saat selesai bekerja, tekan Check Out. Ambil foto baru dan izinkan GPS. Setelah berhasil, detail Presence langsung menampilkan kedua foto. Anda bisa check out ulang pada tanggal yang sama dan Presence akan menampilkan check out terbaru.",
                "Tanggal absensi mengikuti zona waktu company. Check out untuk tanggal sebelumnya tidak tersedia setelah pergantian hari. Ajukan perbaikan dari Presence jika ada jam yang terlewat.",
                "Jika perangkat menolak izin kamera atau lokasi, aktifkan izin situs di browser lalu coba lagi. Jika muncul pesan di luar radius, pindah mendekati cabang aktif atau minta admin memeriksa koordinat cabang."
            ], "Absensi",
            [
                new("Foto check in", "Bukti foto saat absen masuk.", "Ambil foto langsung dari kamera pada kedua aksi.", "Buka Kamera → Ambil Foto"),
                new("GPS", "Koordinat dan akurasi lokasi saat absen.", "Izinkan lokasi untuk check in dan check out, termasuk saat validasi radius nonaktif.", "Check out dari cabang berbeda jika memenuhi aturan lokasi.")
            ]),

        new("presence-correction", "Melihat Presence dan Mengajukan Perbaikan Absen",
            "Periksa riwayat absensi, ajukan koreksi jam, atau putuskan pengajuan bawahan.",
            "~/Presence/Index", [],
            [
                "Buka Presence dari sidebar. Pilih company dan gunakan filter tanggal, cabang, atau status. Karyawan melihat riwayat sendiri. Role dengan PRESENCE → VIEW bisa melihat rekap karyawan pada company yang bisa diakses.",
                "Buka Request Perbaikan Absen. Pilih tanggal dan jenis perbaikan, isi jam yang diminta dan alasan, lalu tambahkan attachment bila diperlukan.",
                "Pilih Absen Masuk untuk mengubah jam masuk atau Absen Keluar untuk mengubah jam keluar pada absensi yang sudah ada. Untuk tanggal tanpa absensi, pilih Full Day dan isi kedua jam.",
                "Tekan Kirim Pengajuan. Pantau status di bagian Perbaikan absen. Jika data absensi berubah saat pengajuan menunggu, kirim pengajuan baru berdasarkan data terbaru.",
                "Sebagai atasan, buka Presence → Perbaikan absen. Periksa jam lama, jam yang diajukan, alasan, dan lampiran. Tekan Setujui untuk menerapkan koreksi atau isi alasan penolakan lalu tekan Tolak.",
                "Atasan langsung atau atasan di tingkat lebih tinggi dalam rantai jabatan aktif dapat memberi keputusan final. Jika pengajuan gagal karena belum ada atasan aktif, minta admin memeriksa penugasan dan hubungan jabatan di company tersebut."
            ], "Absensi",
            [
                new("Tanggal dan jam", "Waktu yang hendak dikoreksi.", "Gunakan tanggal absensi dan waktu company. Jam keluar harus setelah jam masuk pada tanggal yang sama.", "Full Day, masuk 08:00 dan keluar 17:00"),
                new("Alasan", "Penjelasan untuk peninjau.", "Wajib diisi, maksimal 1000 karakter.", "Lupa check out setelah selesai bekerja."),
                new("Attachment", "Bukti tambahan untuk atasan.", "Opsional. Batas awal 2 MB per file dan dapat diubah di Settings → Attachment.", "Surat tugas")
            ]),

        new("presence-setup", "Mengatur Radius dan Izin Rekap Presence",
            "Siapkan koordinat cabang, aturan lokasi, akses rekap, dan atasan yang memproses koreksi.",
            "~/Settings/Index?module=Presence", [],
            [
                "Buka master Company lalu pilih cabang yang akan digunakan untuk absensi. Pada form tambah atau edit Branch, isi Latitude dan Longitude lokasi fisik cabang. Ulangi untuk setiap cabang aktif yang dipakai.",
                "Buka Settings dan pilih modul Presence. Isi Radius absensi (meter), lalu aktifkan Validasi lokasi absensi jika pegawai wajib berada di sekitar cabang. Pengaturan berlaku global.",
                "Saat validasi aktif, sistem memilih cabang aktif terdekat dalam radius di company absensi. Check in dan check out dapat tercatat di cabang yang berbeda. Saat validasi nonaktif, GPS tetap direkam dan kolom cabang kosong.",
                "Untuk memberi akses rekap, buka Access & Users → Role & Permission, lalu buka role yang ingin diedit. Pada Overview & action access, cari Presence (rekap karyawan) atau kode PRESENCE di tabel Action access, centang VIEW, dan tunggu autosave selesai.",
                "Buka User → Role & scope untuk memeriksa assignment role dan akses company. Uji dari akun pemegang role. Jika pengguna punya beberapa role, satu role dengan izin VIEW sudah cukup untuk memberi akses rekap pada company yang bisa dibuka.",
                "Untuk approval koreksi, atur penugasan user ke Position dan hubungan jabatan atasan aktif dalam company yang sama. Contoh, jika A melapor ke B, B ke C, dan C ke D, salah satu dari B, C, atau D dapat memberi keputusan final atas pengajuan A."
            ], "Absensi",
            [
                new("Latitude dan Longitude", "Titik acuan radius cabang.", "Isi kedua koordinat dalam derajat desimal.", "Latitude −6.2000, Longitude 106.8000"),
                new("Validasi lokasi absensi / Radius absensi (meter)", "Menentukan kewajiban berada dalam jarak tertentu dari cabang.", "Default nonaktif dan 100 meter. Radius harus bilangan bulat positif.", "Aktif / 100"),
                new("PRESENCE → VIEW", "Izin melihat rekap karyawan.", "Centang untuk role yang perlu melihat rekap dalam cakupan company pengguna.", "HR atau admin absensi")
            ])
    ];
}
