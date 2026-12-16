# XML Faktur Toolkit 4.0 • Windows x64

Aplikasi desktop WPF mandiri. [Unduh EXE Windows x64](https://github.com/genta3131/XML-Faktur-Pajak/releases/download/v4.0.0/XML-Faktur-v4.exe) EXE memuat runtime .NET sendiri dan dapat mengekstrak komponen native saat dibuka. Tidak ada server lokal.

## Mulai

1. Jalankan XML-Faktur-v4.exe di Windows x64. Uji dengan salinan data terlebih dahulu.
2. Pilih Validasi XML atau Matching Master. Tekan Ctrl+O atau seret file XML. Untuk batch, pilih semua file dalam satu dialog. Membuka lagi mengganti daftar aktif.
3. Untuk matching, pilih XLS atau XLSX. Di sheet pertama, baris pertama harus memuat Customer Code (atau Custumer Code), Invoice, dan NPWP atau KTP. Gunakan format teks untuk semua kode dan nomor sejak awal. Mengubah format setelah Excel membulatkan angka tidak memulihkan digit.
4. RefDesc mengikuti pola Kode-Invoice-Urutan-Nama. Pencocokan dua komponen pertama peka huruf besar dan kecil. Prioritas NPWP lalu KTP bila NPWP kosong. Nomor tidak valid, sel identitas numerik, konflik, atau RefDesc ganda perlu diperiksa. Klik dua kali untuk memilih master, mengetik koreksi, menyetujui data asli atau melewati. Batalkan perubahan mengembalikan hasil awal proses. File input tetap menjadi cadangan.
5. Ctrl+F mencari, Ctrl+C menyalin baris. Ekspor CSV menyimpan daftar yang tampil. Ctrl+S di menu revisi menyimpan seluruh faktur kecuali yang dikeluarkan. Periksa jumlah sebelum melanjutkan. Output tunggal memakai Simpan Sebagai. Untuk beberapa output pilih folder, nama yang bentrok mendapat nomor tambahan.

## Alat lain

- Validasi memeriksa lima kolom dasar v3.4, format identitas dan RefDesc ganda. Nomor baris dipisah koma atau spasi. Ini pemeriksaan internal, bukan jaminan penerimaan oleh sistem pajak. Perubahan NPWP mengisi BuyerTin dan National ID menghapusnya mengikuti v3.4. Periksa hasil dengan prosedur perusahaan.
- Konversi menghasilkan Ringkasan dan Detail Barang per XML. Jumlah DPP, PPN dan STLG berasal dari rincian barang.
- Takeout memakai nomor invoice, termasuk semua kecocokan lintas customer. Klik Cari invoice lalu pilih Takeout, Sisa atau Keduanya. Hasil kosong ditolak. Filter tabel hanya mengubah tampilan.
- Gabung memerlukan header dan format pembungkus yang sama, termasuk spasi XML. Pisah berdasarkan jumlah faktur per file. Bandingkan memasangkan RefDesc dan urutan kemunculan, termasuk perubahan spasi di dalam faktur. Hapus Duplikat bekerja per file dengan pilihan manual. XML Viewer menampilkan detail melalui klik ganda.
- Pengaturan dan riwayat hasil XML/Excel berada di %LOCALAPPDATA%\FakturToolkit4\settings.json. Catatan memuat nama sumber, lokasi hasil, waktu dan jumlah. Catatan lebih dari 30 hari dibersihkan ketika aplikasi dibuka atau pengaturan disimpan. Menonaktifkan riwayat mengosongkan daftar. Draft dan master hanya diproses dalam memori. Tutup aplikasi sesudah bekerja. Gunakan folder privat untuk hasil dan CSV.
- Setiap menu membuka input sendiri. Simpan dahulu sebelum berpindah. Ukuran maksimum bergantung pada memori karena dokumen XML dimuat penuh. Pada batch yang terhenti, hasil yang sudah selesai tetap tersimpan.

## Pengembangan

Dari direktori utama repo dengan SDK .NET 10, jalankan perintah berikut di PowerShell.

```powershell
dotnet run --project Tests
dotnet publish App -c Release -o publish
Get-FileHash .\publish\XML-Faktur-v4.exe -Algorithm SHA256
```

Distribusikan satu EXE dari folder publish. PDB terpisah tidak diperlukan. Pengujian otomatis memakai data sintetis. Sebelum penggunaan operasional, periksa langsung di Windows dengan master XLS dan XLSX, dialog simpan, drag and drop, perubahan ukuran jendela, tema, riwayat, dan contoh XML yang sebelumnya berhasil diproses di v3.4.
