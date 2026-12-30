namespace GameLauncher.Services;

public sealed partial class L
{
    private static readonly IReadOnlyDictionary<string, string> English = new Dictionary<string, string>
    {
        // Jendela utama
        ["Daftar game"] = "Game list",
        ["Tambah game"] = "Add game",
        ["Belum ada game. Klik Tambah game untuk memilih file .exe."] = "No games yet. Click Add game to pick an .exe file.",
        ["Bahasa"] = "Language",
        ["Kecilkan"] = "Minimize",
        ["Perbesar atau kembalikan"] = "Maximize or restore",
        ["Tutup"] = "Close",
        ["Lihat"] = "View",
        ["Menu game"] = "Game menu",
        ["Ganti background"] = "Change background",
        ["Ganti logo"] = "Change logo",
        ["Pilih logo game"] = "Choose a game logo",
        ["Foto, ikon, atau program"] = "Photos, icons, or programs",
        ["{0} tidak bisa dipakai sebagai logo."] = "{0} can't be used as a logo.",
        ["Logo (kosong berarti ikon bawaan game)"] = "Logo (empty uses the game's own icon)",
        ["Pindahkan folder game"] = "Move game folder",
        ["Atur game"] = "Game settings",
        ["Hapus dari daftar"] = "Remove from list",
        ["Waktu main"] = "Playtime",
        ["Angka terbesar dari catatan Kim Launcher, Steam, dan Windows."] =
            "The highest figure recorded by Kim Launcher, Steam, and Windows.",
        ["Terakhir dimainkan"] = "Last played",
        ["Buka launcher resmi"] = "Open official launcher",
        ["Siap"] = "Ready",
        ["Sedang jalan"] = "Running",
        ["Launcher resmi terbuka"] = "Official launcher open",
        ["Belum ketemu"] = "Not found",
        ["Drive {0} tidak terhubung"] = "Drive {0} not connected",
        ["Belum pernah dimainkan"] = "Never played",
        ["Belum pernah"] = "Never",
        ["Kurang dari 1 menit"] = "Less than 1 min",
        ["{0} menit"] = "{0} min",
        ["{0} jam {1} menit"] = "{0} h {1} min",
        ["launcher resmi"] = "the official launcher",
        ["Membuka {0}..."] = "Opening {0}...",
        ["File {0} tidak ditemukan. Cek lokasinya di Atur game."] = "Couldn't find the file for {0}. Check its location in Game settings.",
        ["Tombol Play di launcher resmi tidak ketemu. Klik sendiri di sana, dan pastikan Kim Launcher jalan sebagai admin."] =
            "Couldn't find the Play button in the official launcher. Click it there yourself, and make sure Kim Launcher is running as admin.",
        ["Play di launcher resmi sudah diklik, tapi game belum kebuka. Cek launcher resminya."] =
            "Play was clicked in the official launcher, but the game hasn't opened yet. Check the official launcher.",
        ["Daftar game rusak dan dibuat ulang. File lamanya disimpan di {0}"] = "The game list was damaged and has been recreated. The old file is kept at {0}",
        ["Windows gagal membuka {0}."] = "Windows couldn't open {0}.",
        ["Pengaturan gagal disimpan: {0}"] = "Couldn't save settings: {0}",
        ["{0} tidak bisa ditampilkan Windows. Untuk video, coba MP4 (H.264)."] = "Windows can't show {0}. For video, try MP4 (H.264).",
        ["Pilih foto, GIF, atau video"] = "Choose a photo, GIF, or video",
        ["Foto, GIF, dan video"] = "Photos, GIFs, and videos",
        ["Foto"] = "Photos",
        ["Pilih file .exe game"] = "Choose the game's .exe file",
        ["Hapus {0} dari daftar? File game di disk tidak ikut terhapus."] = "Remove {0} from the list? The game files stay on your disk.",
        ["Game sedang dipindah. Kalau launcher ditutup, pemindahan berhenti dan bisa dilanjutkan saat launcher dibuka lagi. Tutup sekarang?"] =
            "A game is being moved. If you close the launcher, the move stops and can be resumed next time you open it. Close now?",
        ["Tutup launcher"] = "Close launcher",
        ["Kim Launcher sudah terbuka."] = "Kim Launcher is already open.",
        ["Data launcher tidak bisa dibaca.\n\n{0}"] = "Couldn't read the launcher's data.\n\n{0}",

        // Pilih lokasi
        ["Pilih lokasi game"] = "Choose game location",
        ["Pilih salinan yang biasa kamu mainkan. Salinan lain tidak dihapus, dan pilihan ini bisa diganti nanti."] =
            "Choose the copy you usually play. The others aren't deleted, and you can change this later.",
        ["Lokasi game"] = "Game locations",
        ["Lewati"] = "Skip",
        ["Pakai lokasi ini"] = "Use this location",
        ["{0} ada di {1} lokasi"] = "{0} is in {1} locations",

        // Atur game
        ["Batal"] = "Cancel",
        ["Simpan"] = "Save",
        ["Pilih"] = "Browse",
        ["Hapus"] = "Clear",
        ["Nama"] = "Name",
        ["File game (.exe)"] = "Game file (.exe)",
        ["File game"] = "Game file",
        ["Folder game (yang ikut dipindahkan)"] = "Game folder (this is what gets moved)",
        ["Folder game"] = "Game folder",
        ["Argumen tambahan"] = "Extra arguments",
        ["Nama proses saat game jalan (tanpa .exe)"] = "Process name while the game runs (without .exe)",
        ["Nama proses"] = "Process name",
        ["Tombol Play membuka"] = "Play button opens",
        ["Game langsung"] = "The game directly",
        ["Launcher resmi"] = "Official launcher",
        ["Klik tombol Play di launcher resmi secara otomatis"] = "Click Play in the official launcher automatically",
        ["Argumen launcher resmi"] = "Official launcher arguments",
        ["Background (foto, GIF, atau video)"] = "Background (photo, GIF, or video)",
        ["Pilih folder utama game"] = "Choose the game's main folder",
        ["Nama tidak boleh kosong."] = "Name can't be empty.",
        ["Pilih dulu file launcher resminya."] = "Choose the official launcher file first.",

        // Pindahkan game
        ["Pindahkan game"] = "Move game",
        ["Pindahkan {0}"] = "Move {0}",
        ["Lokasi lama"] = "Old location",
        ["Lokasi baru"] = "New location",
        ["Ukuran"] = "Size",
        ["Kemajuan pemindahan"] = "Move progress",
        ["Jendela ini boleh ditutup. Pemindahan tetap jalan selama launcher terbuka."] =
            "You can close this window. The move continues while the launcher is open.",
        ["Lanjutkan pemindahan, atau batalkan untuk membuang salinan yang belum selesai."] =
            "Resume the move, or cancel it to discard the unfinished copy.",
        ["Lupakan"] = "Forget",
        ["Pilih folder tujuan"] = "Choose destination",
        ["Pindahkan"] = "Move",
        ["Batalkan"] = "Cancel move",
        ["Lanjutkan"] = "Resume",
        ["Kembalikan"] = "Move back",
        ["Selesai"] = "Done",
        ["Hapus salinan lama"] = "Delete old copy",
        ["Pilih folder tujuan. Folder game akan dibuat di dalamnya."] = "Choose a destination. The game folder will be created inside it.",
        ["Lupakan pemindahan"] = "Forget this move",
        ["Launcher akan melupakan pemindahan ini. Tidak ada folder yang dihapus, dan kamu perlu merapikannya sendiri."] =
            "The launcher will forget this move. No folders are deleted, so you'll need to tidy them up yourself.",
        ["Hapus permanen salinan lama ini?\n\n{0}\n\nPastikan game sudah bisa dimainkan dari lokasi baru."] =
            "Permanently delete this old copy?\n\n{0}\n\nMake sure the game runs from its new location first.",
        ["{0}: {1} dari {2}"] = "{0}: {1} of {2}",
        ["Menyiapkan..."] = "Preparing...",
        ["Menyalin"] = "Copying",
        ["Memeriksa"] = "Checking",
        ["{0}, sisa ruang di tujuan {1}"] = "{0}, free space at destination {1}",
        ["Drive asal bukan NTFS, jadi path lama tidak bisa dihubungkan. Setelah pindah, launcher resmi harus diarahkan ke lokasi baru lewat pengaturannya."] =
            "The source drive isn't NTFS, so the old path can't be linked. After the move, point the official launcher to the new location in its settings.",
        ["Memindahkan {0}. {1}"] = "Moving {0}. {1}",
        ["Pemindahan {0} terputus."] = "Moving {0} was interrupted.",
        ["Salinan lama {0} belum selesai dihapus."] = "The old copy of {0} isn't fully deleted yet.",
        ["{0} sudah dipindah. Coba mainkan dulu sebelum menyelesaikannya."] = "{0} has been moved. Try playing it before you finish.",
        ["Pemindahan {0} terputus. Game yang asli aman di {1}, tapi folder lamanya sudah terisi file lain."] =
            "Moving {0} was interrupted. The original game is safe in {1}, but its old folder now contains other files.",
        ["Pemindahan {0} terputus. Game ada di {1}, tapi folder lamanya sudah terisi file lain."] =
            "Moving {0} was interrupted. The game is in {1}, but its old folder now contains other files.",
        ["Folder {0} tidak terlihat. Sambungkan lagi drive-nya, lalu buka ulang launcher."] =
            "Can't see the folder for {0}. Reconnect the drive, then reopen the launcher.",
        ["Tutup dulu game dan launcher resminya."] = "Close the game and its official launcher first.",
        ["Pemindahan dibatalkan. Game tetap di lokasi lama."] = "Move cancelled. The game is still in its old location.",
        ["Pemindahan selesai."] = "Move complete.",
        ["Game sudah kembali ke lokasi lama."] = "The game is back in its old location.",
        ["Game sudah kembali ke lokasi lama. Salinan di {0} tidak dihapus; hapus sendiri kalau tidak diperlukan."] =
            "The game is back in its old location. The copy in {0} wasn't deleted; delete it yourself if you don't need it.",
        ["Tidak ada yang dihapus. Folder yang tersisa:\n"] = "Nothing was deleted. Remaining folders:\n",
        ["\nCek lokasi game di Atur game."] = "\nCheck the game's location in Game settings.",
        ["Windows menolak akses ke folder ini. Tutup launcher, lalu klik kanan dan pilih Run as administrator. ({0})"] =
            "Windows denied access to this folder. Close the launcher, then right-click it and choose Run as administrator. ({0})",

        // Alasan pemindahan ditolak atau gagal
        ["Masih ada pemindahan game yang belum selesai."] = "Another game move isn't finished yet.",
        ["File .exe game belum dipilih. Pilih dulu di Atur game."] = "No game .exe selected. Choose one in Game settings first.",
        ["Pilih folder di drive komputer ini, bukan folder jaringan."] = "Choose a folder on this computer's drives, not a network folder.",
        ["Folder game tidak ditemukan."] = "Game folder not found.",
        ["Folder tujuan tidak ditemukan."] = "Destination folder not found.",
        ["Folder ini dipakai Windows atau berisi file lain, jadi tidak bisa dipindahkan."] =
            "This folder is used by Windows or contains other files, so it can't be moved.",
        ["Folder ini cuma folder penghubung. Pilih lokasi game yang asli."] = "This folder is only a link. Choose the game's real location.",
        ["File .exe game tidak ada di dalam folder yang mau dipindah."] = "The game's .exe isn't inside the folder to be moved.",
        ["Game sudah ada di lokasi itu."] = "The game is already there.",
        ["Tujuan tidak boleh di dalam folder game itu sendiri."] = "The destination can't be inside the game's own folder.",
        ["Sudah ada isi di {0}."] = "{0} already contains files.",
        ["Masih ada cadangan lama di {0}."] = "There's still an old backup in {0}.",
        ["Drive tujuan berformat FAT32, yang tidak bisa menyimpan file besar."] = "The destination drive is FAT32, which can't store large files.",
        ["Ruang di drive tujuan tidak cukup."] = "Not enough space on the destination drive.",
        ["Folder tidak bisa diperiksa: {0}"] = "Couldn't check the folder: {0}",
        ["Pemindahan ini tidak bisa dilanjutkan."] = "This move can't be resumed.",
        ["Folder asal tidak utuh, jadi tidak ada yang dihapus."] = "The source folder is incomplete, so nothing was deleted.",
        ["Drive tujuan tidak terhubung. Sambungkan lagi supaya salinan yang belum selesai bisa dibuang."] =
            "The destination drive isn't connected. Reconnect it so the unfinished copy can be discarded.",
        ["Lokasi baru game tidak ditemukan, jadi salinan lama tidak dihapus."] = "The game's new location wasn't found, so the old copy wasn't deleted.",
        ["Isi lokasi baru tidak lengkap, jadi salinan lama tidak dihapus."] = "The new location is incomplete, so the old copy wasn't deleted.",
        ["Salinan lama sudah tidak utuh, jadi tidak bisa dikembalikan."] = "The old copy is no longer complete, so it can't be restored.",
        ["File game berubah selama disalin. Tutup launcher resminya, lalu coba lagi."] =
            "Game files changed during the copy. Close the official launcher, then try again.",
        ["Game atau launcher resminya dibuka saat pemindahan. Tutup dulu, lalu coba lagi."] =
            "The game or its official launcher was opened during the move. Close it, then try again.",
        ["Jumlah file di salinan berbeda dengan aslinya."] = "The copy has a different number of files than the original.",
        ["Salinan {0} berbeda dengan aslinya."] = "The copy of {0} differs from the original.",
        ["Ada folder penghubung di dalam folder game: {0}"] = "There's a link folder inside the game folder: {0}",
        ["Catatan pemindahan game rusak. Kalau tadi ada game yang sedang dipindah, cek folder lamanya dan folder berakhiran .launcher-backup di sebelahnya sebelum menghapus apa pun."] =
            "The game move record is damaged. If a game was being moved, check its old folder and the folder next to it ending in .launcher-backup before deleting anything.",
        ["Sudah ada folder atau file di {0}"] = "A folder or file already exists at {0}",
        ["Gagal membuat folder penghubung dari {0} ke {1}"] = "Couldn't create a link folder from {0} to {1}",
        ["{0} bukan folder penghubung"] = "{0} isn't a link folder",
    };
}
