# XML Faktur Toolkit 4.1 • Windows x64

Versi uji. Gunakan salinan XML. Artefak Windows tersedia di GitHub Actions setelah pemeriksaan berhasil.

1. Buka Periksa & perbaiki dan pilih XML. Lihat data bermasalah untuk meninjau hasil pemeriksaan internal. Format TIN diperiksa lewat BuyerTin dan BuyerIDTKU. Ini tidak memverifikasi identitas terhadap sistem pajak.
2. Ctrl+F membuka pencarian. Tempel beberapa nomor atau pesan error BuyerDocumentNumber, NITKU atau NPWP dengan nomor baris di awal. Ctrl+Enter mencari. Pilih mode khusus bila angka memiliki beberapa arti. Gunakan baris dari versi XML yang sama. Nomor baris dapat bergeser sesudah penyimpanan.
3. Pilih baris lalu Perbaiki kutip untuk menghapus satu apostrof di depan NIK 16 digit. Digit tidak ditebak. Kolom lain tetap. Cocokkan Excel membaca ulang sumber dan meminta konfirmasi sebelum mengganti koreksi.
4. Beralih langsung antara pemeriksaan, pencocokan dan Takeout untuk mempertahankan file. Cari ulang di Takeout dan tinjau seluruh kecocokan sebelum mengonfirmasi dengan Tim Pajak. Gunakan Keduanya untuk menyimpan dua kelompok. Alat tambahan tersedia di menu terpisah.



- Konversi menghasilkan Ringkasan dan Detail Barang per XML. Jumlah DPP, PPN dan STLG berasal dari rincian barang.
- Gabung memerlukan header dan format pembungkus yang sama, termasuk spasi XML. Pisah berdasarkan jumlah faktur per file. Bandingkan memasangkan RefDesc dan urutan kemunculan, termasuk perubahan spasi di dalam faktur. Hapus Duplikat bekerja per file dengan pilihan manual. XML Viewer menampilkan detail melalui klik ganda.
- Pengaturan dan riwayat hasil XML/Excel berada di %LOCALAPPDATA%\FakturToolkit4\settings.json. Catatan memuat nama sumber, lokasi hasil, waktu dan jumlah. Catatan lebih dari 30 hari dibersihkan ketika aplikasi dibuka atau pengaturan disimpan. Menonaktifkan riwayat mengosongkan daftar. Draft dan master hanya diproses dalam memori. Tutup aplikasi sesudah bekerja. Gunakan folder privat untuk hasil dan CSV.
- Beberapa alat membuka input sendiri. Simpan dahulu sebelum berpindah. Ukuran maksimum bergantung pada memori karena dokumen XML dimuat penuh. Pada batch yang terhenti, hasil yang sudah selesai tetap tersimpan.

## Pengembangan

Dari direktori utama repo dengan SDK .NET 10, jalankan perintah berikut di PowerShell.

```powershell
dotnet run --project Tests
dotnet publish App -c Release -o publish
Get-FileHash .\publish\XML-Faktur-v4.exe -Algorithm SHA256
```

Distribusikan satu EXE dari folder publish. PDB terpisah tidak diperlukan. Pengujian otomatis memakai data sintetis. Sebelum penggunaan operasional, periksa langsung di Windows dengan master XLS dan XLSX, dialog simpan, drag and drop, perubahan ukuran jendela, tema, riwayat, dan contoh XML yang sebelumnya berhasil diproses di v3.4.
