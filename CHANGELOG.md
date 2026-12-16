# Changelog

Format: versi terbaru di atas. Tanggal dalam format TTTT-BB-HH.

## [2.0.3] - 2026-12-16

### Diperbaiki
- Tombol bendera turun di layout Mini.

## [2.0.2] - 2026-12-16

### Diubah
- Tombol ⚙ diganti tombol bendera untuk memilih bahasa.

## [2.0.1] - 2026-12-16

### Diperbaiki
- Mode grafik kosong (`ChartPanel` belum di-`Dock`).
- Pilihan bahasa ID/EN kini diterapkan ke teks aplikasi dan tidak terhapus saat ditutup.
- `build.bat` menghasilkan `OnlyPing.exe` (sebelumnya `PingCepat.exe`).

### Diubah
- Struktur folder: `src`, `assets`, `tools`, `app`.

## [2.0] - 2026-12-16

### Ditambahkan
- **Mode Grafik Real-time**: Tombol ⊕ di tab header untuk toggle antara mode teks (konsol) dan mode grafik (chart). Chart menampilkan timeline RTT dengan label min/max packets, update live saat ping reply masuk. Minimum 2 data points untuk tampil; sebelumnya menampilkan "Waiting for ping data...".
- **Dual Language (ID/EN)**: Tombol ⚙ Settings di top bar → pilih Bahasa Indonesia (default) atau English. Setting tersimpan permanent di `settings.json` (field `language`). UI dapat diakses via `Loc.Get(key)` dan `Loc.SetLanguage()`.
- **Widget 3 Ukuran**: Menu tray → "Ukuran widget" → Small (180×70) / Medium (246×82) / Large (320×100). Preference tersimpan di `widget-settings.json` (field `size`).
- **Tombol Settings Terpisah**: Menu Favorit kini hanya berisi favorit + layout + widget; language setting dipindah ke tombol ⚙ tersendiri. UI lebih bersih dan fokus.
- **Tab Header Toggle yang Jelas**: Tombol ⊕ di tab header dengan hover effect (glyph `⊕`), menggantikan right-click toggle yang membingungkan.

### Diubah
- **Nama Aplikasi**: PingCepat → OnlyPing. Namespace semua file, judul jendela, menu, dan exe filename diubah ke OnlyPing.
- **Chart Panel**: Kontrol custom `ChartPanel` di `Controls.cs` dengan OnPaint yang menggambar grafik garis RTT, grid axis, dan label min/max/loss.
- **Session Class**: Tambah field `ViewMode` ("text" | "chart"), `consoleHost`, `chartHost`, `chart` untuk mendukung toggle view. Method `ToggleViewMode()` switch antara konsol dan chart, dan update chart data saat ping reply masuk.
- **TabHeader Class**: Tambah field `viewModeRect` dan `hoverViewMode` untuk track button state. OnPaint draw button ⊕. OnMouseUp detect klik button, trigger `ViewModeToggled` event.
- **MainForm**: Tambah field `btnSettings` di top bar. Method `ShowSettingsMenu()` menampilkan menu language ID/EN. Wireup `s.Header.ViewModeToggled` event ke `captured.ToggleViewMode()`.
- **Build**: Rename semua referensi PingCepat → OnlyPing di code dan exe output.

### Diperbaiki
- **Language Persist**: `Loc.SaveLanguage()` dan `Loc.LoadLanguage()` properly read/write `settings.json` tanpa overwrite field lain. `SaveLanguage()` rebuild JSON dengan all existing settings + language baru.
- **Chart Toggle NullReference**: Field `consoleHost` di Session sebelumnya tidak ter-assign (local var saja), jadi `ToggleViewMode()` crash. Sekarang `consoleHost` adalah instance field, properly initialized di constructor.
- **Chart Blank**: Chart panel sekarang menampilkan "Waiting for ping data..." saat data kosong, dan draw grafik + label saat data ≥ 2 points.
- **Localization Ready**: Semua UI string key dapat di-fetch via `Loc.Get(key)`. Dictionary lengkap untuk ID dan EN. Update `Program.Main()` dengan `Loc.LoadLanguage()` untuk load saved language on startup.

### Catatan
- OnlyPing.exe versi 2.0 build 2026-12-16, 114 KB.
- Kompatibel dengan `targets.json` dan `settings.json` versi lama (field `language` dan `size` adalah optional/baru).
- Butuh testing di Windows 10/11 DPI berbeda, accessibility, dan SmartScreen.

## [1.0.7] - 2026-12-08

### Ditambahkan
- **Teks konsol menyesuaikan ukuran panel.** Ukuran font dihitung dari lebar area teks (diukur per ukuran font dan dikalibrasi terhadap kotak konsol), dari 7 pt sampai 10,5 pt (Normal) / 12 pt (Mini). Saat panel terlalu sempit untuk format lengkap, baris balasan memakai format ringkas (`HH:mm:ss  alamat  Xms  TTL=N`), dan kembali ke format lengkap saat dilebarkan (dengan histeresis supaya tidak bolak-balik di ambang). Seluruh isi konsol digambar ulang dari buffer baris, sehingga warna per baris dan posisi scroll tetap.
- Judul jendela di layout Mini menjadi **Ping Cepat by KingSyah** (Normal tetap **Ping Cepat**).
- Menu **Favorit** kini juga berisi **Widget monitor (system tray)** dan **Layar penuh tanpa bar (F11)**.

### Diperbaiki
- **Tombol layar penuh (▢) terpotong** di bar atas saat jendela sempit. Bar atas kini menyusun tombol sesuai lebar: Widget disembunyikan lebih dulu, lalu Favorit dipendekkan menjadi "Fav", lalu tombol layout, lalu lencana koneksi; tombol layar penuh dan sembunyikan-bar selalu terlihat. Ukuran huruf tombol layar penuh di layout Mini juga diperkecil agar glyph tidak terpotong.
- Pemangkasan baris lama (di atas 500 baris) kini dihitung persis dari buffer baris, tidak lagi bergantung pada jumlah baris visual yang berubah saat teks membungkus.

### Catatan
- `PingCepat.exe` dalam paket dikompilasi dengan compiler Mono di Linux terhadap *reference assemblies* .NET Framework 4.5 (bukan di Windows). Disarankan build ulang dengan `build.bat`.

## [1.0.6] - 2026-12-04

### Diperbaiki
- Shortcut dari `Buat-Shortcut.bat` menampilkan ikon kosong. Sekarang ikon diambil langsung dari `ping.ico` (cadangan: ikon di dalam `PingCepat.exe`). Jika ikon masih kosong, jalankan ulang `Buat-Shortcut.bat` dan segarkan cache ikon Windows (lihat README).

## [1.0.5] - 2026-12-04

### Diperbaiki
- Mencegah bip/suara bawaan Windows dari kotak hasil ping: perubahan teks secara programatis (tulis baris, pangkas baris lama, bersihkan) kini dilakukan dengan read-only dilepas sementara, lalu dipasang lagi.

## [1.0.4] - 2026-12-04

### Diubah
- Widget tidak lagi menampilkan balon notifikasi saat dibuka, sehingga tidak ada suara notifikasi Windows. Panel dan ikon tray tetap muncul seperti biasa.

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