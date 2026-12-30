# Game Launcher

Satu aplikasi Windows untuk membuka game dari berbagai publisher: Genshin Impact, Arknights: Endfield, Silver Palace, dan game lain yang ditambahkan sendiri.

## Memakai

Jalankan `dist\GameLauncher.exe`. Pertama kali dibuka, launcher mencari ketiga game tadi. Kalau satu game ada di beberapa lokasi, kamu diminta memilih salah satunya.

- **Play** membuka game langsung. Genshin dan Endfield memunculkan izin admin (UAC) dari Windows.
  Silver Palace dibuka lewat launcher resminya, karena game ini mati kalau exe-nya dibuka langsung.
- **Buka launcher resmi** dipakai untuk update game.
- **Atur game** mengubah lokasi, argumen, background, atau membuat Play selalu lewat launcher resmi.
- **Ganti background** memasang foto, GIF, atau video sendiri. Video diputar berulang tanpa suara, dan berhenti selama game jalan. File aslinya tetap dipakai, jadi jangan dipindah atau dihapus.
- **Tambah game** menambahkan file `.exe` apa pun.

Login tetap diurus oleh game masing-masing. Launcher ini tidak membaca atau menyimpan akun, password, atau token, dan tidak mengakses internet. Waktu main hanya dihitung selama launcher terbuka.

## Memindahkan folder game

1. Tutup game dan launcher resminya, lalu klik **Pindahkan** dan pilih folder tujuan.
2. Launcher menyalin game, lalu membandingkan setiap file dengan aslinya.
3. Coba mainkan game dari lokasi baru.
4. Klik **Lihat**, lalu **Hapus salinan lama** kalau sudah lancar, atau **Kembalikan** kalau bermasalah.

Path lama diganti folder penghubung (junction) supaya launcher resmi tetap menemukan game.

**Jangan hapus folder penghubung itu** selama launcher resmi masih memakainya.

Folder penghubung hanya bisa dibuat kalau drive **asal** berformat NTFS. Dari drive exFAT, game tetap bisa dipindah, tapi launcher resmi harus diarahkan sendiri ke lokasi baru.

## Build

Butuh .NET 9 SDK.

```
dotnet test
dotnet publish src/GameLauncher -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

Pengaturan disimpan di `%APPDATA%\GameLauncher\games.json`.
