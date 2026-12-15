import fs from 'node:fs/promises';
import { FileBlob, SpreadsheetFile } from '@oai/artifact-tool';
const input = await FileBlob.load('C:/private/project/sop_new/SOP/document/UAT.xlsx');
const wb = await SpreadsheetFile.importXlsx(input);
const s = wb.worksheets.getItem('UAT');

s.getRange('C3:K3').values = [[
  'Administrator melakukan reset password melalui fitur Lupa Password.',
  'Aplikasi berjalan; email administrator terdaftar dan layanan email/notifikasi aktif.',
  'Email/username: yuckzzzz89@gmail.com; password baru: UAT-Reset-2026!; token reset valid dan token kedaluwarsa.',
  '1. Buka halaman /Account/Login.\n2. Klik Lupa Password.\n3. Masukkan email administrator lalu kirim.\n4. Buka tautan reset dari email.\n5. Isi password baru dan konfirmasi.\n6. Uji login dengan password baru serta tautan reset yang sudah digunakan/kedaluwarsa.',
  'Permintaan reset menampilkan pesan aman; tautan valid dapat digunakan satu kali; password baru tersimpan; login dengan password baru berhasil; token tidak valid/kedaluwarsa ditolak.',
  'Not Tested',
  null,
  'Closed',
  'Validasi token, expiry, dan pesan agar tidak membocorkan keberadaan email.'
]];
s.getRange('F4:K4').values = [[
  '1. Login sebagai administrator.\n2. Buka menu user di topbar lalu Change Password.\n3. Isi password lama, password baru, dan konfirmasi password.\n4. Simpan.\n5. Logout lalu login kembali dengan password baru.\n6. Uji password lama dan konfirmasi yang berbeda.',
  'Password berubah hanya jika password lama benar, password baru memenuhi policy, dan konfirmasi cocok; session mengikuti aturan keamanan; password lama tidak dapat digunakan setelah perubahan.',
  'Not Tested',
  null,
  'Closed',
  'Validasi minimum length, kombinasi karakter, mismatch confirmation, dan re-authentication.'
]];

const added = [
['Inventory / Stock Validation','Opening stock validation','Memvalidasi saldo stok awal per item, warehouse, dan unit of measure.','Login administrator; item, warehouse, dan UOM aktif; tersedia saldo awal yang diketahui.','Item SKU-VAL-001; warehouse WH-01; UOM PCS; opening qty 100.','1. Buka menu Inventory/Stock Overview.\n2. Pilih item, warehouse, dan periode.\n3. Catat opening stock.\n4. Bandingkan dengan saldo sumber/stock ledger.','Opening stock tampil 100 PCS, item/warehouse/UOM tepat, dan sama dengan stock ledger tanpa selisih.','Not Tested',null,'Closed','Validasi angka dasar stock.'],
['Inventory / Stock Validation','Stock movement calculation','Memvalidasi perhitungan saldo setelah transaksi masuk dan keluar.','Opening stock sudah tervalidasi; transaksi receipt dan issue tersedia.','Opening 100 PCS; receipt +25 PCS; issue -10 PCS.','1. Catat opening stock.\n2. Post receipt 25 PCS.\n3. Post issue 10 PCS.\n4. Refresh stock overview dan ledger.','Closing stock = 115 PCS; movement masuk/keluar dan saldo berjalan konsisten pada overview serta ledger.','Not Tested',null,'Closed','Rumus: opening + in - out.'],
['Inventory / Stock Validation','Insufficient stock validation','Memvalidasi penolakan transaksi ketika quantity keluar melebihi saldo tersedia.','Saldo item pada warehouse tersedia 5 PCS; user memiliki permission transaksi.','Available 5 PCS; issue request 6 PCS.','1. Buat transaksi issue 6 PCS.\n2. Simpan/submit transaksi.\n3. Periksa pesan validasi dan stock ledger.','Transaksi ditolak atau berstatus error sesuai aturan; saldo tidak menjadi negatif; pesan menjelaskan stok tidak mencukupi.','Not Tested',null,'Closed','Uji batas saldo nol/negatif.'],
['Inventory / Stock Validation','Negative and decimal quantity validation','Memvalidasi quantity negatif, nol, pecahan, dan jumlah desimal sesuai UOM.','Form transaksi inventory dapat dibuka; aturan decimal precision UOM diketahui.','Qty: -1, 0, 1.5, 2.25 PCS.','1. Masukkan setiap nilai quantity pada line inventory.\n2. Simpan/submit untuk tiap variasi.','Nilai negatif ditolak; nol ditolak bila tidak diizinkan; pecahan mengikuti precision UOM; nilai di luar precision ditolak dengan pesan jelas.','Not Tested',null,'Closed','Validasi tipe, range, dan precision quantity.'],
['Inventory / Stock Validation','Transfer stock validation','Memvalidasi pengurangan stok sumber dan penambahan stok tujuan pada transfer.','Source dan destination warehouse aktif; stok sumber mencukupi.','SKU-VAL-001; source WH-01 100 PCS; destination WH-02 20 PCS; transfer 30 PCS.','1. Buat transfer 30 PCS dari WH-01 ke WH-02.\n2. Ship lalu receive transfer.\n3. Cek saldo kedua warehouse dan ledger.','Setelah ship/receive sesuai desain: WH-01 berkurang 30 PCS, WH-02 bertambah 30 PCS, tidak ada duplikasi atau selisih ledger.','Not Tested',null,'Closed','Validasi source, destination, status, dan idempotensi.'],
['Finance / Nominal Validation','Subtotal and line amount validation','Memvalidasi subtotal setiap line dari quantity x unit price.','Produk/jasa dan currency aktif; form transaksi tersedia.','Qty 3; unit price 125000; discount 0.','1. Input qty dan unit price.\n2. Simpan line.\n3. Bandingkan line amount dan subtotal dengan perhitungan manual.','Line amount dan subtotal = 375000; pembulatan mengikuti aturan currency dan tidak berubah setelah reload.','Not Tested',null,'Closed','Rumus: qty x unit price - discount.'],
['Finance / Nominal Validation','Discount and tax validation','Memvalidasi discount, tax base, tax amount, dan total transaksi.','Tax code/rate aktif dan aturan pembulatan diketahui.','Subtotal 1000000; discount 10%; tax 11%.','1. Input subtotal dan discount.\n2. Pilih tax code 11%.\n3. Simpan/post sesuai flow.\n4. Cek breakdown nominal.','Discount = 100000; taxable base = 900000; tax = 99000; total = 999000, atau sesuai konfigurasi resmi aplikasi.','Not Tested',null,'Closed','Pastikan basis pajak dan pembulatan eksplisit.'],
['Finance / Nominal Validation','Grand total and rounding validation','Memvalidasi penjumlahan total line dan pembulatan nominal pecahan.','Transaksi memiliki minimal dua line dan currency dengan aturan decimal tertentu.','Line 1 = 100.005; line 2 = 200.005; rounding sesuai currency.','1. Input dua line nominal pecahan.\n2. Simpan/recalculate.\n3. Bandingkan total line, rounding adjustment, dan grand total.','Grand total = sum line setelah aturan rounding; rounding adjustment tampil bila digunakan; tidak ada selisih 0.01 karena pembulatan.','Not Tested',null,'Closed','Uji edge case decimal dan multi-line.'],
['Finance / Nominal Validation','Payment amount validation','Memvalidasi nominal pembayaran terhadap outstanding, overpayment, dan partial payment.','Invoice/open item approved dengan outstanding 500000.','Partial payment 200000; full payment 300000; overpayment 500001.','1. Input partial payment lalu post.\n2. Cek outstanding.\n3. Input pelunasan.\n4. Uji nominal melebihi outstanding.','Outstanding menjadi 300000 lalu 0; payment status berubah konsisten; overpayment ditolak atau diproses sesuai aturan bisnis dengan pesan jelas.','Not Tested',null,'Closed','Validasi paid, outstanding, dan overpayment.'],
['Finance / Nominal Validation','Debit-credit balance validation','Memvalidasi keseimbangan debit dan kredit pada journal.','Akun GL aktif; user dapat membuat journal.','Debit 1500000; credit 1500000; variasi debit 1500000 dan credit 1499999.','1. Buat journal dengan nominal seimbang lalu submit/post.\n2. Buat journal dengan selisih 1.\n3. Amati validasi.','Journal seimbang dapat diproses; journal selisih ditolak dan menampilkan total debit, total credit, serta variance secara jelas.','Not Tested',null,'Closed','Rumus: total debit = total credit.']
];
const table = s.tables.items[0];
table.rows.add(null, added);

// Keep the added section readable without restyling the existing workbook.
const newRange = s.getRange('A328:K337');
newRange.format.wrapText = true;
newRange.format.borders = { preset: 'inside', style: 'thin', color: '#D9D9D9' };
s.getRange('A328:B337').format.font = { bold: true };
s.getRange('H328:J337').format.horizontalAlignment = 'center';
s.getRange('A328:K337').format.rowHeight = 54;

const outDir = 'C:/private/project/sop_new/outputs/uat_completed';
await fs.mkdir(outDir, {recursive:true});
const preview = await wb.render({sheetName:'UAT', range:'A1:K20', scale:1.2, format:'png'});
await fs.writeFile(`${outDir}/preview_top.png`, new Uint8Array(await preview.arrayBuffer()));
const preview2 = await wb.render({sheetName:'UAT', range:'A318:K337', scale:1.2, format:'png'});
await fs.writeFile(`${outDir}/preview_added.png`, new Uint8Array(await preview2.arrayBuffer()));
console.log((await wb.inspect({kind:'table', sheetId:'UAT', range:'A1:K337', include:'values,formulas', tableMaxRows:4, tableMaxCols:11, maxChars:3000})).ndjson);
console.log((await wb.inspect({kind:'match', searchTerm:'#REF!|#DIV/0!|#VALUE!|#NAME\\?|#N/A', options:{useRegex:true,maxResults:100}, summary:'formula errors'})).ndjson);
const xlsx = await SpreadsheetFile.exportXlsx(wb);
await xlsx.save(`${outDir}/UAT_completed.xlsx`);
