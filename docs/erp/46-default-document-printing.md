# Default document printing

Preview cetak tersedia melalui tombol **Print** di overview transaksi. Tombol membuka
tab baru `/Print/Document/{kind}/{id}`. Klik **Cetak / Simpan PDF** untuk memakai
dialog cetak browser, pilih A4, skala 100%, dan matikan header/footer bawaan browser.

Jenis dokumen: Quotation, Sales Order, Delivery Order, Sales Goods Issue,
Sales Invoice, Purchase Request, Purchase Order, Goods Receipt, Supplier Invoice,
Payment, General Journal, Inventory Transfer, Inventory Adjustment, Stock Count,
dan Work Order. Delivery Order dan Goods Issue dicetak dari tab relasi Sales Order.

Template default berisi company, partner, nomor/tanggal/status, item, total bila
relevan, catatan, syarat Quotation, serta area tanda tangan. Delivery Order tidak
memuat harga. Quotation tidak mencetak catatan internal; alternatif ditandai dan
total memakai nilai dokumen tersimpan. Stock Count dengan blind count tidak
membocorkan kuantitas sistem sebelum posting.

Cetak memakai izin VIEW resource transaksi yang sama, tanpa mengubah status,
stok, nomor, atau audit transaksi. Work Order hanya mencetak line item bila user
memiliki izin VIEW Work Order Line Item. Draft/belum disetujui serta dokumen
dibatalkan diberi penanda yang jelas. Preview memakai no-store dan Razor encoding.

Data template ada di SOPAPPLICATION/Printing; loader ada di SOPDB/Printing;
Razor dan print stylesheet berada di SOP/Pages/Print dan SOP/wwwroot.
Tidak memerlukan migration atau layanan PDF eksternal.
