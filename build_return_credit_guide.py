from pathlib import Path
from docx import Document
from docx.shared import Inches, Pt
from PIL import Image

document = Document()
section = document.sections[0]
section.top_margin = section.bottom_margin = Inches(.65)
section.left_margin = section.right_margin = Inches(.75)
document.styles['Normal'].font.size = Pt(11)
document.add_heading('Mengalokasikan saldo retur dan supplier refund', 0)
document.add_paragraph('SOP ERP | Finance | 17 November 2026')
for step in [
    'Buka Customer Return atau Supplier Return yang sudah Posted. Periksa partner, mata uang, Total dan Remaining Return Credit.',
    'Pada Return Offset, pilih Target Invoice yang sesuai partner, cabang dan mata uang. Isi Date sesuai tanggal alokasi dan Amount sebesar kredit yang akan dipakai. Jumlah dibatasi oleh saldo kredit serta sisa invoice yang belum dialokasikan.',
    'Klik Apply Return Offset. Periksa Offset History, lalu buka Open Item invoice dan kredit retur. Cocokkan nominal serta saldo setelah alokasi.',
    'Untuk Supplier Refund, buka klaim dan periksa Remaining Claim. Gunakan Potong Invoice, pilih supplier invoice yang memenuhi syarat, isi nominal, lalu periksa riwayat potongan.',
    'Jika invoice tujuan tidak tersedia, periksa pihak transaksi, cabang, mata uang, status dan sisa tagihannya. Jika saldo kredit sudah nol, telusuri riwayat alokasi yang sudah tercatat.'
]:
    document.add_paragraph(step, style='List Number')
document.add_paragraph('Contoh demo SR000002. Kredit 721.500 sudah dipakai pada ROF000001. Remaining Return Credit bernilai nol, dan kedua Open Item terkait berstatus Settled. Percobaan alokasi tambahan ditolak oleh server.')
output = Path('guide-images/return-credit-offset.png')
with Image.open('evidence/461-return-offset-over-credit.png') as source:
    source.crop((250, 85, source.width - 15, 790)).save(output)
document.add_picture(str(output), width=Inches(6.1))
document.add_paragraph('Detail retur memperlihatkan sisa kredit, pesan validasi, dan riwayat offset yang sudah diposting.')
document.save(Path(r'H:\My Drive\Codexa\sop_new\docs\panduan') / 'finance-alokasi-kredit-retur-refund.docx')
