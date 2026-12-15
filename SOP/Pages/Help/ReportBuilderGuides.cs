namespace SOP.Pages.Help;

internal static class ReportBuilderGuides
{
    public static IReadOnlyList<ProductGuide> All { get; } =
    [
        new("report-builder", "Membuat Report Definition dengan pemilih kolom",
            "Susun kolom, filter, urutan, kelompok, perhitungan, dan visualisasi.",
            "~/Reports/Create", [],
            [
                "Buka Reporting → Report Definition → Tambah. Isi nama laporan dan pilih Sumber data. Untuk laporan baru, pilih tipe Custom.",
                "Buka Kolom yang ditampilkan. Klik Tambah, pilih field, lalu gunakan Naik atau Turun untuk mengatur urutannya. Klik kartu untuk mengedit pilihan atau menghapusnya.",
                "Buka Filter. Tambahkan kartu, pilih Field, Kondisi, dan Nilai. Semua kondisi harus terpenuhi. Untuk rentang total 1.000.000 hingga 5.000.000, buat dua kondisi pada field total, yaitu Minimal 1.000.000 dan Maksimal 5.000.000.",
                "Buka Urutan. Tambahkan field dan arah Menaik atau Menurun. Letakkan prioritas pertama di bagian paling atas.",
                "Untuk rekap, tambahkan field pada Kelompok. Di Perhitungan, pilih field, cara hitung dan nama hasil. Contoh, kelompokkan menurut nama customer dan pilih Semua baris → Hitung dengan nama hasil Jumlah Pesanan. Hasil rekap memuat kolom kelompok dan hasil perhitungan.",
                "Pilih Tabel atau Diagram batang. Untuk contoh tadi, pilih nama customer sebagai Kategori dan Jumlah Pesanan sebagai Nilai. Diagram menampilkan hingga 30 baris pertama dari hasil.",
                "Klik Simpan Draft. Pada detail laporan jalankan Test. Setelah berhasil, gunakan Publish jika memiliki akses, lalu jalankan Preview untuk memeriksa hasil."
            ], "Reporting",
            [
                new("Sumber data", "Menentukan field yang tersedia.", "Pilih dataset yang dapat Anda akses. Dataset laporan keuangan menggunakan susunan bawaan.", "Sales Order + Customer"),
                new("Batas baris pratinjau", "Batas jumlah baris pratinjau.", "Isi 1–1.000.", "100"),
                new("Cara hitung / Nama hasil", "Operasi dan nama kolom hasil.", "Jumlah, rata-rata, minimum, dan maksimum memakai angka. Hitung bisa memakai Semua baris. Nama hasil wajib unik, maksimal 80 karakter.", "Hitung / Jumlah Pesanan"),
                new("Kategori / Nilai", "Label dan ukuran batang.", "Pilih kolom yang muncul di hasil. Nilai harus numerik.", "Nama Customer / Jumlah Pesanan")
            ]),
        new("report-operational-filters", "Mengatur filter Operational Reports",
            "Gunakan kartu filter, periode, dan rekap pada laporan operasional.",
            "~/Reports/Operational", [],
            [
                "Buka Reporting → Operational Reports. Pada panel Filters, pilih Tampilkan laporan. Saat pilihan berubah, aplikasi memuat field baru, mempertahankan periode, dan mengosongkan filter serta pengelompokan sebelumnya.",
                "Klik kartu Periode untuk mengatur From, To, dan As Of. From dan To menentukan rentang transaksi bila dipakai oleh laporan. As Of menentukan tanggal posisi saldo bila laporan menggunakan tanggal acuan.",
                "Klik Tambah filter. Pilih Field, Kondisi, dan Nilai. Klik judul kartu untuk menutupnya dan melihat ringkasan. Buka lagi untuk mengedit atau klik Hapus filter untuk membuang kondisi tersebut.",
                "Tambahkan kartu lain jika diperlukan. Semua kondisi diterapkan bersama. Contoh, gunakan Status sama dengan Approved dan Amount minimal 1000000 jika kedua field tersedia.",
                "Buka Pengelompokan untuk memilih detail per baris atau ringkasan. Untuk ringkasan, pilih field kelompok serta Metric yang akan dijumlahkan. Aktifkan Rank Descending untuk melihat nilai terbesar terlebih dahulu.",
                "Klik Run Report dan periksa hasilnya. Gunakan Export CSV untuk mengekspor hasil dengan filter yang terakhir dijalankan jika Anda memiliki akses. Gunakan Reset untuk memulai ulang konfigurasi laporan terpilih."
            ], "Reporting",
            [
                new("Field / Kondisi / Nilai", "Aturan penyaringan per kartu.", "Pilih field yang tersedia dan isi nilai. Field angka memakai perbandingan angka.", "Amount minimal 1000000"),
                new("Group By / Metric", "Dimensi ringkasan dan nilai yang dijumlahkan.", "Metric dipakai saat pengelompokan aktif. Pilihan mengikuti laporan.", "Status / Amount"),
                new("Run Report", "Menerapkan konfigurasi ke hasil.", "Jalankan ulang setelah mengubah filter sebelum mengekspor.", "Pratinjau hingga 1.000 baris")
            ]),
        new("report-custom-dataset", "Membuat dan memakai Custom Dataset",
            "Simpan relasi pesanan dan partner sebagai sumber yang dapat dipakai kembali.",
            "~/Reports/Datasets", [],
            [
                "Buka Reporting → Report Definition → Tambah, lalu klik Custom Dataset.",
                "Isi nama yang mudah dicari. Pilih Sales Order + Customer untuk laporan penjualan atau Purchase Order + Supplier untuk laporan pembelian. Pilihan relasi mengikuti akses ke kedua sumber.",
                "Klik Simpan dan buat laporan. Form Report Definition terbuka dengan dataset tersebut sudah terpilih pada Sumber data.",
                "Untuk daftar pesanan per customer, tambahkan Number, Order Date, Partner Name, dan Total Amount. Pada relasi penjualan, Partner Name adalah nama customer. Pada relasi pembelian, field tersebut adalah nama supplier.",
                "Untuk rekap jumlah pesanan, pilih Partner Name sebagai Kelompok dan Semua baris → Hitung sebagai Perhitungan. Untuk menjumlahkan nilai pesanan dalam beberapa mata uang, sertakan Currency Id sebagai kelompok agar total tiap mata uang tetap terpisah.",
                "Simpan draft, lakukan Test, lalu Publish sesuai akses. Untuk memakai dataset yang sama lagi, pilih namanya pada Sumber data atau buka dari daftar Dataset tersimpan."
            ], "Reporting",
            [
                new("Nama dataset", "Nama yang muncul pada daftar dan pemilih sumber data.", "Wajib, maksimal 150 karakter.", "Pesanan per Customer"),
                new("Relasi", "Pasangan sumber yang digabungkan aplikasi.", "Versi ini menyediakan dua relasi. Pilih salah satu sesuai tujuan laporan.", "Sales Order + Customer"),
                new("Partner Code / Partner Name", "Kode dan nama pihak yang terkait dengan pesanan.", "Makna field mengikuti relasi yang dipilih.", "Kode customer / Nama customer")
            ])
    ];
}
