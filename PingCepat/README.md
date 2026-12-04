# Ping Cepat (Native C#)

**Versi 1.0.3** · © KingSyah · Lihat [CHANGELOG.md](CHANGELOG.md) untuk riwayat perubahan.

Versi native dari **Ping Cepat / JustPing**: satu file `PingCepat.exe` (C# + Windows Forms), **tanpa PowerShell, tanpa WPF, tanpa launcher**. Tetap portabel: salin folder ke mana saja (termasuk flashdisk) dan jalankan.

Syarat: Windows 10 / 11 (.NET Framework 4.x sudah bawaan Windows). Tidak perlu .NET SDK atau Visual Studio.

## Cara pakai

1. **Jalankan `PingCepat.exe`** (dobel-klik).
2. Disarankan **build ulang di PC Anda** dengan `build.bat` (lihat di bawah). `PingCepat.exe` bawaan paket ini dikompilasi dengan compiler Mono di Linux dan belum pernah dijalankan di Windows. Exe hasil unduhan juga bisa diblokir Windows/antivirus; exe hasil build sendiri tidak.
3. Opsional: `Buat-Shortcut.bat` membuat shortcut di Desktop.

### Build

Dobel-klik **`build.bat`**. Skrip otomatis menghapus tanda "diunduh dari internet" pada semua file di folder, lalu memakai `csc.exe` bawaan Windows (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`), menyematkan ikon dan manifest, dan menghasilkan `PingCepat.exe`.

Jika `build.bat` sendiri masih diblokir, klik kanan file zip, Properties, centang **Unblock**, lalu ekstrak ulang. `Buka-Blokir-dan-Build.bat` tetap ada sebagai cadangan.

## Fitur (setara versi PowerShell)

- Favorit tersimpan (nama + host/IP), ping satu atau banyak target sekaligus, satu tab per target.
- **Layout Normal** (daftar favorit + tab + statistik) dan **Layout Mini** (hanya tab dan hasil ping, mirip `ping -t`). Pilihan terakhir tersimpan. Layout Mini menggantikan `PingMini.exe` yang lama.
- **Bar atas ringkas di layout Mini**: bar jadi lebih pendek; tombol **▴** (atau `F10`) menyembunyikannya sepenuhnya. Tinggal strip tipis di tepi atas; arahkan kursor lalu klik strip (atau `F10`) untuk memunculkan lagi. Pilihan tersimpan (`miniHideBar` di `settings.json`).
- Bar atas tidak mengulang ikon/judul aplikasi (sudah ada di title bar jendela); credit tampil sebagai `© <tahun otomatis> KingSyah`.
- **Layar penuh tanpa bar**: `F11` atau tombol kotak; gerakkan kursor ke tepi atas untuk memunculkan strip, klik strip / `F11` / `Esc` untuk kembali.
- Tata letak menyesuaikan lebar jendela: < 780 px panel favorit disembunyikan (menu **Favorit** tetap ada), < 640 px judul disembunyikan, < 620 px statistik jadi 2 kolom.
- Klik kanan di hasil ping: **Salin semua**, **Bersihkan**, **Ulangi ping**, **Hentikan**. Tombol `✕` di tab menutup tab sekaligus menghentikan ping-nya.
- Statistik per tab: dikirim, diterima, hilang (%), min / rata2 / maks (ms).
- **Widget system tray**: ikon hijau (BAGUS ≤ 100 ms) / kuning (LAMBAT 101–250 ms) / merah (BURUK, TERPUTUS), panel kecil always-on-top, ping tiap 2 detik.

### Pintasan keyboard

| Tombol | Fungsi |
|---|---|
| `F5` | Ping favorit yang dipilih |
| `F10` | (Layout Mini) sembunyikan / tampilkan bar atas |
| `F11` | Masuk / keluar layar penuh |
| `Esc` | Keluar dari layar penuh |
| `Enter` (di kolom host) | Simpan favorit lalu ping |
| `Delete` (di daftar) | Hapus favorit terpilih |
| Dobel-klik favorit | Ping |

### Pengaturan

- **Paket**: 2, 4, 8, atau 16 per sesi (default 4).
- **Ulang terus**: satu paket per detik sampai ditekan **Stop**, seperti `ping -t`.

## Opsi baris perintah

```bat
PingCepat.exe 1.1.1.1            langsung ping host/IP (bisa dikombinasikan dengan --mini)
PingCepat.exe --mini             mulai dengan layout mini
PingCepat.exe --normal           mulai dengan layout normal
PingCepat.exe --start-pings      ping semua favorit saat dibuka
PingCepat.exe --fullscreen       mulai di layar penuh tanpa bar
PingCepat.exe --widget [host]    hanya widget tray (alias lama: --monitor)
PingCepat.exe --selftest         uji otomatis, tutup sendiri
PingCepat.exe --help
```

Gaya lama PowerShell juga dikenali: `-Layout mini`, `-StartPings`, `-Fullscreen`, `-SelfTest`.

## File

| File | Isi |
|---|---|
| `PingCepat.exe` | Aplikasi (utama + widget tray dalam satu exe). |
| `Program.cs` | Titik masuk, opsi baris perintah, lokasi data, ikon, widget satu-instance, pencatat error. |
| `MainForm.cs` | Jendela utama: bar atas, favorit, tab, layout, layar penuh. |
| `Session.cs` | Satu tab ping: mesin ping, konsol berwarna, statistik. |
| `PingProbe.cs` | Mesin ping bersama (DNS + ICMP di thread pool). |
| `WidgetApp.cs` | Widget system tray. |
| `Controls.cs` | Kontrol kustom (tab, lencana status, strip statistik) dan palet warna. |
| `Json.cs` | Pembaca/penulis JSON kecil untuk file pengaturan. |
| `README.md`, `CHANGELOG.md` | Dokumentasi dan riwayat perubahan. |
| `ping.ico`, `app.manifest` | Ikon dan manifest (DPI-aware). |
| `build.bat`, `Buka-Blokir-dan-Build.bat` | Build ulang. |
| `Buat-Shortcut.bat`, `Run-SelfTest.bat` | Shortcut Desktop; uji otomatis dengan laporan. |
| `targets.json`, `settings.json` | Favorit dan pengaturan (format sama dengan versi PowerShell, bisa saling pakai). |
| `widget-settings.json` | Dibuat otomatis oleh widget. |

Data disimpan di folder `PingCepat.exe`. Jika folder itu tidak bisa ditulis (mis. `Program Files`), otomatis dipakai `%APPDATA%\PingCepat`.

## Perbedaan dari versi PowerShell/WPF

- Memakai bingkai jendela standar Windows (bukan bar judul kustom WPF); tombol Favorit / Mini / Widget / layar penuh tetap di bar aplikasi.
- **DNS tidak lagi membekukan UI.** `Ping.SendPingAsync(host)` di .NET Framework meresolusi DNS secara sinkron; sekarang DNS + ping berjalan di thread pool, termasuk di widget (yang mem-ping tiap 2 detik).
- Mode **Ulang terus** sungguh satu paket per detik (versi lama mengirim paket berikutnya segera setelah balasan). Saat DNS/jaringan gagal di mode ini, ping tetap mencoba lagi, tidak berhenti.
- "Hentikan" lalu langsung "Ulangi ping" tidak lagi memicu galat *asynchronous call already in progress*.
- Galat tak terduga dicatat di `%TEMP%\pingcepat-error.txt` (aplikasi tanpa konsol).
- Target di layout Mini: font konsol sedikit lebih kecil dan jendela default 500×300 supaya satu baris balasan muat.

## Troubleshooting

- **"Windows cannot access the specified device, path or file"** saat membuka exe: file diblokir (klik kanan, Properties, Unblock), dikarantina antivirus, atau diblokir Smart App Control. Paling pasti: jalankan `build.bat` di PC sendiri.
- **Error CS1566 saat build**: terjadi pada paket awal v1.0.2 karena kutipan pada `/resource`; sudah diperbaiki.
- **Tidak ada yang terjadi / aplikasi tertutup sendiri**: lihat `%TEMP%\pingcepat-error.txt`.
- **Peringatan SmartScreen / antivirus**: exe baru yang belum dikenal. Build sendiri dengan `build.bat`, atau pilih tetap jalankan.
- **"Permintaan habis waktu"**: target memblokir ICMP atau jaringan lambat. Coba IP langsung seperti `8.8.8.8`.
- **Widget tidak muncul**: peluncuran kedua hanya memunculkan panel widget yang sudah berjalan; cek ikon di area tray (mungkin tersembunyi di panah `^`).
- Uji cepat: `Run-SelfTest.bat` (hasil ringkas di `%TEMP%\pingcepat-selftest.txt`).

## Status pengujian

Sudah diuji (kompilasi C# 5 + jalan di Mono/Xvfb pada Linux): tampilan normal dan mini, ping `127.0.0.1`, mode Ulang terus (1 paket/detik), pesan galat DNS, `--selftest`, panel widget, penyimpanan `targets.json` / `settings.json`.

**Belum bisa saya uji di Windows**, jadi tolong dicoba: ikon dan menu klik-kanan di system tray, widget satu-instance (peluncuran kedua hanya memunculkan panel), layar penuh menutup taskbar, tampilan di DPI 125 % / 150 %, teks petunjuk di kolom input (cue banner).
