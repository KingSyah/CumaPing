# Ping Cepat

Aplikasi ping sederhana untuk Windows (C# + WinForms). Satu file `PingCepat.exe`, portabel, tanpa instalasi.

Syarat: Windows 10/11 (.NET Framework 4.x sudah bawaan Windows).

![ ](https://raw.githubusercontent.com/KingSyah/CumaPing/main/Screenshot.png)    

## Cara pakai

1. Unduh dan ekstrak zip.
2. Dobel-klik **`build.bat`** untuk membuat `PingCepat.exe` di PC Anda (disarankan).
3. Jalankan **`PingCepat.exe`**.
4. jalankan Buat-Shortcut.bat kalo mau nambahin shortcut 
5. Ketik host/IP (contoh `8.8.8.8`), tekan **Enter** untuk menyimpan sebagai favorit dan langsung ping.
6. Pilih satu atau beberapa favorit, lalu klik **Ping** (atau `F5`). Tiap target punya tabnya sendiri.

nb: lagi males detail cek aja di list filenya, file .bat kalo perlu aja.udah ada namanya sesuai fungsi. :)

### Tombol dan layout

| Tombol | Fungsi |
|---|---|
| **Normal / Mini** | Ganti layout. Mini hanya menampilkan tab dan hasil ping, seperti `ping -t`. |
| **▴** (layout Mini) atau `F10` | Sembunyikan / tampilkan bar atas. Klik strip tipis di tepi atas untuk memunculkannya lagi. |
| **Widget** | Monitor kecil di system tray (hijau / kuning / merah sesuai kualitas koneksi). |
| `F11` atau **▢** | Layar penuh tanpa bar. `Esc` untuk keluar. |
| Klik kanan di hasil | Salin semua, bersihkan, ulangi ping, hentikan. |

Pengaturan **Paket** (2/4/8/16) dan **Ulang terus** (satu paket per detik sampai Stop) ada di panel favorit.

### Opsi baris perintah

```bat
PingCepat.exe 1.1.1.1      ping langsung host/IP
PingCepat.exe --mini       mulai dengan layout mini
PingCepat.exe --widget     hanya widget tray
```

## Jika muncul error

| Masalah | Solusi |
|---|---|
| **"Windows cannot access the specified device, path or file"** saat membuka exe | File diblokir. Klik kanan `PingCepat.exe` > Properties > centang **Unblock** > OK. Atau buat exe sendiri dengan `build.bat`. |
| Exe hilang / dikarantina | Cek Windows Security > Protection history, lalu restore dan izinkan. Atau jalankan `build.bat`. |
| Diblokir Smart App Control / SmartScreen | Pilih **More info > Run anyway**, atau matikan sementara Smart App Control di Windows Security. |
| `build.bat` gagal atau ditolak | Klik kanan file zip > Properties > **Unblock**, ekstrak ulang, lalu jalankan `build.bat` lagi. |
| `csc.exe tidak ditemukan` | Pastikan .NET Framework 4.x terpasang (bawaan Windows 10/11). |
| Aplikasi tertutup sendiri / tidak terjadi apa-apa | Buka `%TEMP%\pingcepat-error.txt` dan sertakan isinya saat melapor. |
| **"Permintaan habis waktu"** | Target memblokir ICMP atau jaringan lambat. Coba IP langsung seperti `8.8.8.8`. |
| Widget tidak muncul | Cek ikon di area tray (mungkin tersembunyi di panah `^`). |

Melaporkan masalah: sertakan versi Windows, pesan error (atau screenshot), dan isi `%TEMP%\pingcepat-error.txt` jika ada.

---

© 2026 KingSyah
