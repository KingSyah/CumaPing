# Changelog

Format: versi terbaru di atas. Tanggal dalam format TTTT-BB-HH.

## [1.0.3] - 2026-12-04

### Diubah
- Bar atas tidak lagi mengulang ikon dan teks "Ping Cepat" (sudah ada di title bar jendela), sehingga tidak dobel.
- Credit sekarang `© <tahun> KingSyah`; tahun otomatis mengikuti tahun sistem.
- Versi assembly disamakan dengan versi paket (1.0.3.0).

## [1.0.2] - 2026-12-04

### Ditambahkan
- **Bar atas ringkas di layout Mini**: bar lebih pendek (30 px) dengan tombol dan logo lebih kecil.
- **Sembunyikan bar atas di layout Mini**: tombol ▴ atau `F10`. Tersisa strip tipis di tepi atas; arahkan kursor lalu klik strip (atau `F10`) untuk memunculkan lagi.
- Pengaturan `miniHideBar` di `settings.json` menyimpan pilihan sembunyikan bar.
- `build.bat` otomatis menghapus tanda "diunduh dari internet" (Unblock-File) pada semua file di folder, jadi `Buka-Blokir-dan-Build.bat` tidak wajib lagi.

### Diperbaiki
- **Warna teks konsol berubah dari hijau/merah ke putih saat pindah Normal ke Mini** (dan sebaliknya). Penyebab: `ApplyFonts()` mengganti `RichTextBox.Font` saat sudah ada teks, yang mereset format semua baris. Sekarang ukuran font diubah lewat `EM_SETCHARFORMAT` (hanya ukuran), sehingga warna per baris dan posisi scroll tetap.
- **Error CS1566 di `build.bat`**: kutipan pada `/resource:"ping.ico,PingCepat.ping.ico"` membuat compiler membaca satu nama file. Sekarang `/resource:"ping.ico",PingCepat.ping.ico`.

### Catatan
- `PingCepat.exe` dalam paket dikompilasi dengan Mono di Linux dan belum diuji di Windows. Disarankan build ulang dengan `build.bat`.

## [1.0.1]

- Rilis awal versi native C# (WinForms): favorit, ping banyak target dengan satu tab per target, layout Normal dan Mini, layar penuh (`F11`), widget system tray, statistik per tab, opsi baris perintah.
