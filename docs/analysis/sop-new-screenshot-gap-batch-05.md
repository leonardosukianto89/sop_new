# Analisis SOP NEW — Batch 05: form pembayaran supplier dan customer

Tanggal: 28 Oktober 2026. Sumber: satu screenshot Transaksi Pembayaran Supplier (AP) dan klarifikasi langsung pengguna: **“untuk pembayaran customer kurang lebih sama dengan pembayaran supplier”**. Klarifikasi ini menjadi dasar pemetaan form customer dengan struktur yang serupa. Tidak diasumsikan seluruh detail aturan kedua arah persis identik.

Total terkini: **22 lampiran, 21 gambar unik**, karena satu gambar panel Utility sebelumnya dikirim dua kali. Gunakan [daftar kumulatif](README.md) untuk seluruh batch.

**[T]** = label/kolom terlihat pada form supplier; **[U]** = usulan pemetaan atau field tambahan. Nilai nomor/nama/nominal contoh tidak disalin. Status berdasarkan kode, belum UAT. Tidak ada transaksi pembayaran yang dibuat/diubah.

## A. Dua puluh empat baris inventaris field/panel

| ID | Field/panel [T] | Padanan dan gap SOP NEW |
| --- | --- | --- |
| P01 | Supplier — kode | BusinessPartnerId/Code tersedia. Untuk form customer gunakan Customer/Both sesuai arah inbound. |
| P02 | Supplier — nama | BusinessPartner.Name tersedia; relasi partner juga ada pada Payment. |
| P03 | Field nama tambahan tanpa label di samping supplier | Konfirmasi apakah contact/PIC/penerima atau field lain. Jangan otomatis menggunakan salesman atau CreatedBy. |
| P04 | No. Pembayaran | Payment.Number tersedia. Perbedaannya dengan No. Urut pada form lama perlu ditentukan. |
| P05 | Tgl. Bayar | Payment.TransactionDate tersedia; ValueDate juga ada sebagai konsep berbeda. |
| P06 | No. Urut pada header | Belum ada nomor urut bisnis kedua yang eksplisit selain Payment.Number/ReferenceNumber. Konfirmasi sumber, scope cabang/periode, dan kebutuhan mempertahankan nomor lama. |
| P07 | Detail — NO. NOTA | Allocation ke OpenItem dan SourceNumber invoice tersedia. |
| P08 | Detail — T-BAYAR | Tanggal payment tersedia pada header; belum ada TransactionDate khusus per allocation. Belum diketahui apakah tanggal per baris boleh berbeda. |
| P09 | Detail — T-NOTA | InvoiceDate/DocumentDate tersedia dari dokumen/OpenItem; perlu ditampilkan pada tabel pembayaran. |
| P10 | Detail — JUMLAH | PaymentAllocation.Amount tersedia; arti jumlah pembayaran vs nilai nota perlu dipastikan dari form detail. |
| P11 | Detail — BIAYA | Belum ditemukan FeeAmount khusus pada Payment/PaymentAllocation. DiscountAmount dan WriteOffAmount tidak otomatis mewakili biaya. |
| P12 | Detail — TOTAL | Belum ada nilai Amount + Fee khusus; rumus penjumlahan terlihat pada panel bawah, tetapi cakupan cash/settlement biaya perlu ditentukan. |
| P13 | Detail — NO. URUT | Belum ada field referensi urut bisnis per allocation. LineNumber sekarang adalah nomor baris, tidak otomatis sama dengan nomor urut pada foto. |
| P14 | Detail — KODE | Konfirmasi kode partner atau kode referensi lain; field BusinessPartner.Code tersedia jika memang itu maknanya. |
| P15 | Detail — JNS | Arti kode singkat belum diketahui; jangan langsung memetakan ke debit/kredit atau arah payment. |
| P16 | Detail — JENIS | PaymentMethod/MethodType tersedia pada header. Perlu konfirmasi apakah ini metode/bank dan apakah dapat berbeda antar baris. |
| P17 | Detail — NOMOR | Payment.ReferenceNumber dan InstrumentNumber tersedia pada sumber berbeda; arti kolom dan relasi per detail belum jelas. |
| P18 | Panel PEMBAYARAN — nominal | Amount dan allocation tersedia; tentukan apakah panel menampilkan baris aktif atau total dokumen. |
| P19 | Panel BIAYA — nominal | Field biaya perlu ditambahkan jika pemetaan terkonfirmasi; sebaiknya hasil agregasi dari rincian yang benar [U]. |
| P20 | Panel hasil PEMBAYARAN + BIAYA | Hasil penjumlahan terlihat. Pisahkan nilai kas keluar/masuk dan nilai pelunasan invoice jika biaya tidak mengurangi tagihan [U]. |
| P21 | TOTAL PEMBAYARAN | Payment.Amount/AppliedAmount tersedia; definisi total dengan/ tanpa biaya dan unapplied perlu disepakati. |
| P22 | KETERANGAN | Payment.Note tersedia; catatan per allocation juga ada. |
| P23 | Tabel rincian dengan Add/Delete | Tambah allocation tersedia. Penghapusan/koreksi allocation melalui service/UI dan pengaruhnya ke total perlu dicocokkan; belum ditemukan command delete allocation pada IPaymentService yang diperiksa. |
| P24 | Toolbar New/Cancel/Find/Save/Edit, Record Moving, T.Terima, Nota, Calcultr, Close | Create/edit/autosave/list dan print Payment ada. Arti T.Terima/Nota belum terlihat; tidak diasumsikan pasti print atau tanda terima. Calculator merupakan kenyamanan UI, bukan field data. |

Pada foto tabel memuat beberapa nota dalam satu dokumen pembayaran. Ini mendukung kebutuhan multi-invoice yang sudah mempunyai fondasi beberapa PaymentAllocation. Belum cukup untuk menyimpulkan semua arti menu Single/Multi lama atau variasi metode/tanggal per baris.

## B. Pemetaan bersama berdasarkan klarifikasi pengguna

| Aspek | Pembayaran supplier | Pembayaran customer |
| --- | --- | --- |
| Pihak | Supplier/Both | Customer/Both |
| Arah normal | Outbound/pengeluaran | Inbound/penerimaan |
| Tagihan sumber | Open Item Payable / Supplier Invoice | Open Item Receivable / Sales Invoice |
| Detail umum | Nota, tanggal bayar/nota, jumlah, biaya, total, referensi jenis/nomor | Struktur serupa sesuai klarifikasi pengguna; label pihak dan arah disesuaikan |
| Titipan | Advance kepada supplier/pemakaiannya | Advance dari customer/pemakaiannya |
| Giro | Instrumen keluar dan tanggal pencairan | Instrumen masuk dan tanggal pencairan |

SOP NEW sudah memakai service/model Payment bersama untuk dua arah tersebut. Usulan [U]: gunakan struktur form bersama dengan label/lookup/default/validasi sesuai arah; tidak perlu membuat dua domain payment duplikat. Klarifikasi pengguna membenarkan kesamaan umum form, bukan otomatis semua kebijakan biaya/giro/refund.

## C. Gap dan aturan yang perlu dipastikan

1. **Biaya**: kandidat [U] FeeAmount pada tingkat yang benar, akun biaya, pihak penanggung jika diperlukan, dan dampak kas/jurnal. Bank fee/administrasi hanyalah contoh; foto belum menjelaskan jenis biayanya. Hindari mengisi biaya ke Discount/WriteOff tanpa aturan bisnis.
2. **Nomor pembayaran vs nomor urut**: tentukan apakah dua identifier perlu disimpan, atau salah satunya dapat dipetakan ke nomor dokumen/reference yang ada. Jangan menganggap LineNumber memenuhi nomor urut bisnis.
3. **Jenis/nomor per baris**: PaymentMethodId saat ini satu pada header, PaymentAllocation tidak menyimpan metode/instrumen per line. Form lama menampilkan JNS/JENIS/NOMOR per baris; kemampuan nilainya berbeda antar baris belum terbukti.
4. **Pemilihan invoice**: lookup berdasarkan partner, branch, currency, direction dan sisa tagihan sudah ada. Proteksi over-allocation tersedia. UI perlu menampilkan tanggal nota, jumlah, biaya dan total yang jelas.
5. **Nota sama pada satu payment**: service saat ini menolak allocation kedua ke Open Item yang sama. Screenshot belum cukup membuktikan bahwa split nota sama harus didukung; ini konfirmasi bila pembayaran per metode/instrumen nantinya memerlukannya.
6. **Status dan historis**: settlement/cancel sudah mempunyai guard, tetapi status lunas, efektif giro, biaya dan cutoff report perlu diselaraskan dengan G24/G28/G29.
7. **Add/Delete**: kandidat [U] edit/delete allocation pada Draft dengan versi header dan recalculation total. Setelah efektif/posting, koreksi harus mengikuti lifecycle yang ditetapkan; kemampuan tersebut tidak diasumsikan hanya dari tombol Delete di foto.

## D. Backlog tambahan

| ID | Prioritas usulan | Lingkup |
| --- | --- | --- |
| G37 | P1 | Definisi dan field Biaya, total per baris/dokumen serta pemisahan kas vs pelunasan; integrasi ke laporan pembayaran. |
| G38 | P1/P2 | Pemetaan No. Pembayaran, No. Urut, JNS/JENIS/NOMOR dan kebutuhan referensi/metode per detail. |
| G39 | P1/P2 | Form pembayaran customer/supplier serupa: tabel multi-nota lengkap, Add/Edit/Delete Draft yang sesuai, date/invoice display dan recalculation total. Memperinci G22. |

## E. Bukti kode

`SOPMODEL/Entities/Finance/Payments.cs`; `SOPAPPLICATION/Finance/PaymentContracts.cs`; `SOPDB/Finance/PaymentService.cs` bagian Create/AddAllocation/settlement; `SOP/Pages/Payments/Create.cshtml`, `AddAllocation.cshtml`, `Overview.cshtml.cs`; `SOPDB/Printing/DocumentPrintService.Operations.cs`.

Analisis ini memperinci pembayaran pada Batch 01 dan laporan pada Batch 03; tidak menambahkan jenis laporan baru sehingga total inventaris Report tetap 103 entri.
