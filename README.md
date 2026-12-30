<p align="center">
  <img src="src/GameLauncher/Assets/logo.png" width="128" alt="Logo Kim Launcher">
</p>

<h1 align="center">Kim Launcher</h1>

<p align="center">Satu aplikasi Windows untuk membuka game dari berbagai publisher.</p>

Genshin Impact, Arknights: Endfield, dan Silver Palace dicari otomatis. Game lain bisa ditambahkan sendiri lewat file `.exe`-nya.

## Fitur

- Buka semua game dari satu jendela.
- Pindahkan folder game ke drive lain tanpa install ulang.
- Pasang foto, GIF, atau video sebagai background tiap game.
- Catat waktu main dan kapan terakhir dimainkan.
- Tampilan bahasa Indonesia dan English.

## Memakai

Jalankan `dist\KimLauncher.exe`. Kalau satu game ditemukan di beberapa lokasi, kamu diminta memilih salah satunya.

| Game | Tombol Play |
|---|---|
| Genshin Impact | Langsung ke game, setelah izin admin (UAC) dari Windows |
| Arknights: Endfield | Membuka GRYPHLINK, lalu klik Play di sana |
| Silver Palace | Membuka launcher resminya, lalu klik Play di sana |

Endfield dan Silver Palace tidak bisa dibuka langsung dari file `.exe`-nya, jadi keduanya lewat launcher resmi.

Tombol Play terkunci selama game jalan atau jendela launcher resminya terbuka. Launcher yang cuma ada di tray tidak menguncinya.

Supaya tidak perlu klik dua kali, buka **Atur game** lalu centang **Klik tombol Play di launcher resmi secara otomatis**. Kim Launcher hanya mengeklik tombol bertulisan `Start Game` atau `Play`, sekali saja. Kalau launcher minta update atau login, kamu yang melanjutkannya. Fitur ini belum tentu diizinkan publisher, jadi risikonya kamu tanggung sendiri.

Launcher resmi jalan sebagai admin, jadi klik otomatis hanya bekerja kalau Kim Launcher dibuka lewat klik kanan → **Run as administrator**. Selama itu, game yang dibuka dari Kim Launcher ikut jalan sebagai admin.

| Tombol | Kegunaan |
|---|---|
| **Buka launcher resmi** | Update game. Kim Launcher tidak bisa mengunduh update sendiri. |
| **⋯** → **Ganti background** | Pilih foto, GIF, atau video |
| **⋯** → **Ganti logo** | Pilih foto, `.ico`, atau ikon dari `.exe` lain. Salinannya disimpan. |
| **⋯** → **Pindahkan folder game** | Pindahkan game ke folder atau drive lain |
| **⋯** → **Atur game** | Ubah lokasi, argumen, logo, background, atau cara Play membuka game |
| **⋯** → **Hapus dari daftar** | Hapus dari daftar saja. File game tidak ikut terhapus. |
| **Tambah game** | Tambahkan file `.exe` apa pun |
| **🌐** di kanan atas | Ganti bahasa: Indonesia atau English |

### Waktu main

Kim Launcher menghitung waktu main selama launcher ini terbuka. Saat dibuka, launcher juga membaca catatan yang sudah ada, lalu memakai angka terbesar supaya tidak terhitung dua kali:

- **Steam:** total waktu main akun yang sedang login, untuk game yang dipasang lewat Steam. Dilewati kalau Steam tertutup.
- **Windows (UserAssist):** lama jendela game aktif di layar. Catatan ini sering jauh di bawah waktu main sebenarnya.

Waktu main tidak bisa diubah dari aplikasi, supaya angkanya selalu berasal dari catatan.

Game Steam dibuka lewat Steam, jadi waktu mainnya juga tercatat di sana. Kalau Steam belum jalan, Steam ikut terbuka dulu.

### Background

- Game Steam dan Silver Palace otomatis memakai gambar yang sudah disimpan launcher-nya di PC. Gambar pilihanmu selalu menang; **Hapus** di **Atur game** mengembalikannya ke otomatis.
- Lebar foto dan GIF selalu tampil utuh. Kalau gambarnya lebih lebar dari jendela, bagian bawahnya memudar ke warna gelap.
- Video diputar berulang tanpa suara. Format paling aman adalah MP4 (H.264); format lain tergantung codec di Windows. Untuk ukuran besar, MP4 lebih ringan daripada GIF.
- GIF dan video berhenti saat jendela diminimalkan, atau saat ada game yang jalan dan kamu tidak sedang di jendela Kim Launcher.
- File dipakai dari lokasi aslinya, jadi jangan dipindah atau dihapus.

## Memindahkan folder game

1. Tutup game dan launcher resminya, lalu buka **⋯** → **Pindahkan folder game** dan pilih folder tujuan.
2. Tunggu sampai selesai. Kalau pindah ke drive lain, setiap file disalin lalu dibandingkan dengan aslinya.
3. Coba mainkan game dari lokasi baru.
4. Klik **Lihat**, lalu **Hapus salinan lama** kalau sudah lancar, atau **Kembalikan** kalau bermasalah.

Path lama diganti folder penghubung (junction) supaya launcher resmi tetap menemukan game. **Jangan hapus folder penghubung itu** selama launcher resmi masih memakainya.

Folder penghubung hanya bisa dibuat kalau drive **asal** berformat NTFS. Dari drive exFAT, game tetap bisa dipindah, tapi launcher resmi harus diarahkan sendiri ke lokasi baru.

## Akun dan data

Login diurus oleh game masing-masing. Kim Launcher tidak membaca atau menyimpan akun, password, atau token, dan tidak mengakses internet. Dari Steam dan Windows, yang diambil hanya waktu main dan tanggal terakhir dimainkan.

Pengaturan disimpan di `%APPDATA%\GameLauncher\games.json`. Folder itu masih memakai nama lama supaya pengaturan yang sudah ada tetap terbaca.

## Build

Butuh .NET 9 SDK.

```
dotnet test
dotnet publish src/GameLauncher -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

### Menambah bahasa

Teks Indonesia di kode menjadi kunci terjemahan. Salin `Services/L.English.cs`, terjemahkan nilainya, lalu daftarkan di `Services/L.cs`. Tes akan gagal kalau ada kamus yang belum lengkap.

Kim Launcher adalah proyek pribadi dan tidak berafiliasi dengan publisher game mana pun.
