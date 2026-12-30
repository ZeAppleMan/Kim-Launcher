# Kim Launcher: PRD

## Context
User main beberapa game dari publisher berbeda, dan tiap game punya launcher sendiri (HoYoPlay, GRYPHLINK, Silver Palace Launcher). User mau satu aplikasi: pilih game, klik Play, game kebuka. User juga mau memindahkan folder game antar-drive dari aplikasi yang sama.

## Tujuan
- Buka game dari satu tempat dengan sekali klik (ditambah prompt UAC kalau game memintanya).
- Pindahkan folder game tanpa kehilangan data dan tanpa install ulang.

## Bukan tujuan v1
Multi-akun, auto-login, satu akun untuk semua game, download/update game, impor library Steam, menembus anti-cheat atau pengecekan launcher.

## Kondisi PC user
| Game | Exe | Proses yang dipantau | Launcher resmi | Proses launcher |
|---|---|---|---|---|
| Genshin Impact | `E:\Kikir Impact\Genshin Impact game\GenshinImpact.exe` (admin) | `GenshinImpact` | `C:\Program Files\HoYoPlay\launcher.exe --game=hk4e_global` | `HYP` |
| Arknights: Endfield | `H:\EndField Game\Endfield.exe` (admin) | `Endfield` | `E:\Arknight Endfield\GRYPHLINK\Launcher.exe --game=endfield` | `Games` |
| Silver Palace | `SilverPalaceClient.exe` di `E:\Silver Palace` dan `H:\Silver Palace` | `SilverPalaceClient-Win64-Shipping` | `C:\Program Files\SilverPalaceLauncherGlobal\Launcher.exe` | `SilverPalaceLauncherGlobal` |

Registry (HKCU):
- `Software\Cognosphere\HYP\1_0` → `InstallPath`
- `Software\Cognosphere\HYP\1_0\hk4e_global` → `GameInstallPath`
- `Software\GRYPHLINK\Launcher\*` → `install_path`

## Kebutuhan

**R1 Daftar game.** Tiga game di atas dideteksi otomatis. Game lain ditambah manual lewat pilih `.exe`. Menghapus dari daftar tidak menghapus file game. *(Daftar game v1 adalah asumsi; pertanyaannya belum dijawab.)*

**R2 Banyak salinan.** Kalau ditemukan lebih dari satu salinan, user memilih. App tidak menebak dan tidak menghapus salinan lain.

**R3 Play.** Buka exe langsung. UAC yang dibatalkan bukan error. Tiap game bisa disetel supaya Play lewat launcher resmi.

**R4 Status.** `Siap`, `Sedang jalan`, `Belum ketemu`. Play hanya aktif saat `Siap`.

**R5 Launcher resmi.** Tombol "Buka launcher resmi" untuk update game.

**R6 Waktu main.** Total per game dan kapan terakhir dimainkan. Dihitung selama app terbuka; waktu PC sleep tidak dihitung. Saat dibuka, app membaca (tanpa mengubah) total dari Steam dan UserAssist Windows, lalu memakai angka terbesar. Waktu main tidak bisa diedit dari app.

**R7 Pengaturan.** Ubah path, folder root, argumen, mode buka, logo, dan background (foto, GIF, atau video tanpa suara). Animasi berhenti saat jendela diminimalkan, atau saat game jalan dan jendela launcher tidak aktif. Tersimpan setelah app ditutup.

**R8 Pindah folder.**
- User memilih folder induk tujuan; nama folder game dipertahankan.
- Konfirmasi menampilkan asal, tujuan, ukuran, dan sisa ruang. Ada progress dan Batal.
- Ditolak kalau: game/launcher resminya jalan, ruang kurang, tujuan berisi file, tujuan di dalam asal, drive tujuan FAT32, asal adalah akar drive/folder sistem/junction, atau ada junction di dalam folder asal.
- Beda drive: salin, verifikasi hash, rename asal jadi cadangan, lalu buat junction di path lama. Drive sama: rename lalu junction.
- Junction menjaga path lama tetap berfungsi untuk launcher resmi. Registry dan konfigurasi mereka tidak diubah.
- Junction butuh drive **asal** berformat NTFS; format tujuan bebas selain FAT32. Kalau asal bukan NTFS (H: adalah exFAT), game tetap bisa dipindah tanpa junction, dengan peringatan bahwa launcher resmi harus diarahkan ke lokasi baru.
- Cadangan hanya dihapus saat user menekan "Hapus salinan lama". Sebelum itu ada "Kembalikan".
- Proses yang terputus bisa dilanjutkan atau dibatalkan saat app dibuka lagi.

**R9 Privasi.** App tidak membaca atau menyimpan password, token, atau sesi. Tidak ada akses internet.

**R10 Tampilan.** Tema gelap, sidebar daftar game, area utama dengan background, dan tombol Play besar. Teks bahasa Indonesia dan English, bisa diganti tanpa restart dan tersimpan. Title bar dibuat sendiri supaya background penuh sampai atas; tindakan game ada di menu ⋯ di sebelah Play. Artwork publisher tidak masuk repo; kalau user belum memilih background, app memakai gambar yang sudah disimpan Steam atau launcher Silver Palace di PC.

**R12 Game Steam.** Exe di folder `steamapps` milik game yang terpasang dibuka dengan `steam.exe -applaunch <appid>`, supaya waktu main tercatat di Steam. Selain itu exe dibuka langsung.

**R11 Klik Play otomatis.** Opsional per game, bawaannya mati, hanya untuk mode launcher resmi. App mencari tombol `Start Game`/`Play` lewat UI Automation dan mengekliknya sekali; kalau tidak ketemu dalam 60 detik, user diberi tahu. Tidak memakai OCR, posisi layar, atau argumen `Key` milik launcher. Manifest tetap `asInvoker`; user menjalankan app sebagai admin hanya kalau mau memakai fitur ini, karena `games.json` bisa diubah program tanpa admin. Setelah klik, app menunggu game jalan dan memberi tahu user kalau tidak; klik tidak diulang.

## Risiko
- **Buka langsung belum terbukti** untuk ketiga game. Endfield atau Silver Palace mungkin butuh argumen dari launcher resminya. Dites di Task 3, sebelum UI dibuat. Kalau ditolak, default game itu jadi launcher resmi.
  - **Hasil uji 30 Des 2026:** Silver Palace tiga kali dibuka langsung dan selalu mati saat baru mulai, tanpa laporan crash Windows. Dijalankan sebagai admin juga tetap gagal. Penyebab pastinya belum diketahui. Bawaannya sekarang launcher resmi. Endfield juga menolak dibuka langsung ("Open the game via the official launcher"), jadi bawaannya sama. Genshin bisa dibuka langsung.
- **Junction belum terbukti** diterima launcher resmi saat update. Kalau ditolak, user mengarahkan launcher itu ke lokasi baru secara manual.

## Kriteria selesai
- Ketiga game sampai layar utama lewat tombol Play (langsung atau lewat launcher resmi), dengan login lama masih tersimpan.
- Pindah folder dummy E: ↔ H: menghasilkan isi yang identik, dan semua skenario gagal tidak menghilangkan data asal.
- App berjalan dari satu `.exe` hasil publish.

