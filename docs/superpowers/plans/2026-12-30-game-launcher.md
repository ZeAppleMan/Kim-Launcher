# Game Launcher Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Satu aplikasi Windows untuk membuka dan memindahkan game dari berbagai publisher.

**Architecture:** Satu app WPF dengan MVVM sederhana. Logika deteksi, penyimpanan, menjalankan, dan memindahkan game ada di `Services/` tanpa ketergantungan ke UI, jadi bisa dites dengan folder sementara. UI hanya memanggil service.

**Tech Stack:** C#, .NET 9, WPF, System.Text.Json; xUnit untuk tes.

**Spec:** `docs/superpowers/specs/2026-12-30-game-launcher-prd.md`

## Global Constraints
- Target `net9.0-windows`; project app tanpa paket NuGet; manifest `asInvoker`.
- Data app di `%APPDATA%\GameLauncher\` (`games.json`, `move-journal.json`).
- Teks UI bahasa Indonesia.
- Jangan membaca atau mencatat kredensial, dan jangan mengubah registry atau konfigurasi launcher resmi.
- Tes otomatis hanya memakai folder sementara. Jangan pernah memindahkan atau menghapus folder game asli.
- Kerja di branch `feat/launcher`.

## Review Focus
1. Memindahkan game kembali ke lokasi pertamanya, yang sekarang berupa junction: harus berhasil (Task 5).
2. Setelah pindah, junction dan lokasi baru terdeteksi sebagai dua salinan: harus dihitung satu (Task 2).
3. Path berisi spasi, `&`, `%`, atau `[]`: junction tetap mengarah ke folder yang benar (Task 4).
4. PC sleep saat game jalan: waktu main tidak melonjak (Task 3).
5. `games.json` rusak: app tetap terbuka dan file lama dicadangkan (Task 1).

## Struktur file
```
GameLauncher.sln
src/GameLauncher/
  Models/GameEntry.cs          data satu game
  Services/GameStore.cs        baca/tulis games.json
  Services/GameDetector.cs     cari instalasi
  Services/GameRunner.cs       buka game, cek proses
  Services/PlaytimeTracker.cs  hitung waktu main
  Services/Junction.cs         buat/hapus/baca junction
  Services/GameMover.cs        alur pindah folder
  Services/MoveJournal.cs      catatan tahap pindah
  ViewModels/  Views/  Themes/Dark.xaml  MainWindow.xaml
tests/GameLauncher.Tests/      satu file tes per service
```

### Task 1: Project, model, dan penyimpanan

**Files:** Create `.gitignore`, solution, kedua project, `Models/GameEntry.cs`, `Services/GameStore.cs`; Test `GameStoreTests.cs`

**Interfaces, produces:**
```csharp
enum LaunchMode { Direct, OfficialLauncher }
class GameEntry {
  string Id, Name, ExePath, RootPath, Arguments;   // default ""
  string ProcessName;                              // tanpa .exe
  string? LauncherPath, LauncherArguments, BackgroundPath;
  string[] LauncherProcessNames;
  LaunchMode Mode; TimeSpan Playtime; DateTimeOffset? LastPlayed;
}
class GameStore(string directory) {
  List<GameEntry> Load();
  void Save(IReadOnlyList<GameEntry> games);
}
```

- [ ] **Step 1:** Buat branch, commit kedua dokumen di `docs/`, buat solution dan project (`dotnet new wpf`, `dotnet new xunit`). Tes ditarget ke `net9.0-windows` dan mereferensikan app.
- [ ] **Step 2: Tulis tes yang gagal**
  - `Load_NoFile_ReturnsEmpty`
  - `SaveThenLoad_KeepsAllFields`: semua properti sama, termasuk `Playtime` dan `Mode`
  - `Load_CorruptJson_BacksUpAndReturnsEmpty`: isi `{rusak`; hasil kosong, dan ada satu file `games.json.corrupt-*` dengan isi `{rusak`
- [ ] **Step 3:** Jalankan `dotnet test`; harus FAIL.
- [ ] **Step 4:** Implementasi. `Save` menulis `games.json.tmp`, lalu `File.Move(overwrite: true)`.
- [ ] **Step 5:** Jalankan `dotnet test`; harus PASS. Commit `feat: add project and game store`.

### Task 2: Deteksi game

**Files:** Create `Services/GameDetector.cs`; Test `GameDetectorTests.cs`

**Interfaces:**
- Consumes: `GameEntry`
- Produces:
```csharp
record DetectedGame(GameEntry Template, IReadOnlyList<string> Roots); // 0, 1, atau banyak
class GameDetector(IEnumerable<string> driveRoots, Func<string, string, string?> readHkcu) {
  IReadOnlyList<DetectedGame> Detect();   // selalu 3 item: genshin, endfield, silver-palace
}
```

Nilai template diambil dari tabel PRD. Urutan pencarian: registry, lalu `<drive>\<nama>` dan `<drive>\Games\<nama>`. Nama folder: `Genshin Impact game`, `Genshin Impact\Genshin Impact game`, `EndField Game`, `Silver Palace`. Folder hanya valid kalau exe-nya ada.

- [ ] **Step 1: Tulis tes yang gagal**
  - `Detect_UsesGenshinRegistryPath`
  - `Detect_RegistryPathWithoutExe_IsIgnored`
  - `Detect_TwoSilverPalaceCopies_ReturnsBoth`: `Roots.Count == 2`
  - `Detect_JunctionToSameFolder_ReturnsOne`: hasilnya lokasi asli, bukan junction
  - `Detect_NothingInstalled_ReturnsThreeWithEmptyRoots`
- [ ] **Step 2:** Jalankan tes; harus FAIL.
- [ ] **Step 3:** Implementasi. Buang duplikat setelah `ResolveLinkTarget(true)`, tanpa membedakan huruf besar/kecil. Drive yang tidak siap dilewati.
- [ ] **Step 4:** Tes PASS. Commit `feat: detect installed games`.

### Task 3: Buka game dan waktu main (cek risiko terbesar)

**Files:** Create `Services/GameRunner.cs`, `Services/PlaytimeTracker.cs`; Test `GameRunnerTests.cs`, `PlaytimeTrackerTests.cs`

**Interfaces, produces:**
```csharp
enum LaunchResult { Started, Cancelled, NotFound, Failed }
class GameRunner(Func<ProcessStartInfo, Process?> start, Func<string, bool> isRunning) {
  LaunchResult Launch(GameEntry g);          // mengikuti g.Mode
  LaunchResult OpenLauncher(GameEntry g);
  bool IsGameRunning(GameEntry g);
  bool IsLauncherRunning(GameEntry g);
}
class PlaytimeTracker {
  void Tick(GameEntry g, bool running, DateTimeOffset now);
}
```

- [ ] **Step 1: Tulis tes yang gagal**
  - `Launch_Direct_UsesShellExecuteAndExeFolder`: `UseShellExecute == true`, `WorkingDirectory` = folder exe, argumen diteruskan
  - `Launch_OfficialMode_StartsLauncherWithItsArguments`
  - `Launch_UacCancelled_ReturnsCancelled`: `start` melempar `Win32Exception(1223)`
  - `Launch_MissingExe_ReturnsNotFound`: `start` tidak dipanggil
  - `Tick_TwoRunningTicks_AddsElapsed`: selisih 5 detik menambah 5 detik dan mengisi `LastPlayed`
  - `Tick_GapOver30Seconds_AddsNothing` (sleep)
  - `Tick_AfterStopped_StartsFresh`
- [ ] **Step 2:** Jalankan tes; harus FAIL.
- [ ] **Step 3:** Implementasi. Cek proses memakai `Process.GetProcessesByName`, tanpa membuka handle.
- [ ] **Step 4:** Tes PASS. Commit `feat: launch games and track playtime`.
- [ ] **Step 5: Cek manual bersama user.** Tutup launcher resmi, buka tiap exe langsung, dan user menyetujui UAC. Catat per game: sampai layar utama? login tersimpan? nama proses cocok? Kalau ditolak, ubah default `Mode` di template jadi `OfficialLauncher`. Tulis hasilnya di PRD dan commit.

### Task 4: Junction

**Files:** Create `Services/Junction.cs`; Test `JunctionTests.cs`

**Interfaces, produces:**
```csharp
static class Junction {
  void Create(string link, string target);  // IOException kalau gagal
  bool IsJunction(string path);
  string? GetTarget(string path);
  void Remove(string link);                 // hanya link; menolak folder biasa
}
```

- [ ] **Step 1: Tulis tes yang gagal**
  - `Create_LinkShowsTargetFiles`
  - `Create_PathWithSpecialCharacters_Works`: Theory `a b`, `a&b`, `%TEMP%`, `a[1]`
  - `Remove_KeepsTargetFiles`
  - `Remove_RealFolder_Throws`: folder dan isinya tetap ada
- [ ] **Step 2:** Jalankan tes; harus FAIL.
- [ ] **Step 3:** Implementasi. `Create` tidak boleh butuh admin, jadi jangan pakai symlink. Path dikirim lewat environment variable supaya karakter khusus aman:
  `cmd.exe /d /v:off /c mklink /J "%GL_LINK%" "%GL_TARGET%"`, lalu pastikan `GetTarget(link)` sama dengan target. `Remove` memakai `Directory.Delete(link, recursive: false)`.
- [ ] **Step 4:** Tes PASS. Commit `feat: add junction helper`.

### Task 5: Pindah folder game

**Files:** Create `Services/GameMover.cs`, `Services/MoveJournal.cs`; Test `GameMoverTests.cs`

**Interfaces:**
- Consumes: `Junction`, `GameEntry`
- Produces:
```csharp
enum MoveStage { Copying, Swapping, AwaitingConfirm }
record MoveRecord(string GameId, string Source, string Destination, string? Backup,
                  bool SameVolume, MoveStage Stage);
class MoveJournal(string directory) { MoveRecord? Load(); void Save(MoveRecord r); void Clear(); }
record MovePlan(string Source, string Destination, long Bytes, long FreeBytes,
                bool SameVolume, string? Error);   // Error = teks Indonesia untuk user
record MoveProgress(string Phase, long DoneBytes, long TotalBytes);
class GameMover(MoveJournal journal, Func<string, string, bool>? sameVolume = null) {
  MovePlan Check(GameEntry g, string destinationParent, bool gameOrLauncherRunning);
  Task<MoveRecord> MoveAsync(GameEntry g, MovePlan plan, IProgress<MoveProgress>? p, CancellationToken ct);
  Task<MoveRecord> ResumeAsync(MoveRecord r, IProgress<MoveProgress>? p, CancellationToken ct);
  void Discard(MoveRecord r);        // batalkan tahap Copying
  MoveRecord? RecoverSwap();         // dipanggil saat app mulai
  void DeleteBackup(MoveRecord r);
  void Restore(MoveRecord r);
}
```

**Aturan:**
- Tujuan = `destinationParent\<nama folder asal>`. Cadangan = `<asal>.launcher-backup`; kalau nama itu sudah ada, tolak.
- Ruang minimum = ukuran game + 1 GB (tidak berlaku untuk drive yang sama).
- Hanya satu pemindahan sekaligus; tolak selama journal masih berisi.
- Junction di tujuan yang mengarah ke asal boleh diganti. Buat ulang junction itu kalau pemindahan gagal atau dibatalkan.
- Saat menyalin, waktu modifikasi file dipertahankan. `ResumeAsync` melewati file yang ukuran dan waktunya sama, lalu verifikasi SHA-256 **semua** file di asal dan tujuan.
- Journal disimpan sebelum tiap perubahan tahap.
- `MoveAsync` tidak mengubah `GameEntry`; pemanggil memperbarui path setelah berhasil.
- `Discard` hanya menghapus folder tujuan yang tercatat di journal.
- `Restore` beda drive: hapus junction, kembalikan nama cadangan, dan **biarkan** salinan di lokasi baru (lokasinya ditampilkan ke user). Drive sama: hapus junction, pindahkan balik.
- `RecoverSwap` melihat kondisi disk:

| Kondisi | Tindakan |
|---|---|
| Asal hilang, cadangan ada | Kembalikan nama cadangan, tahap kembali ke `Copying` |
| Asal junction ke tujuan | Lanjut ke `AwaitingConfirm` |
| Drive sama, asal hilang, tujuan ada | Buat junction, lanjut ke `AwaitingConfirm` |
| Asal masih folder biasa, tanpa cadangan | Tahap kembali ke `Copying` |

- [ ] **Step 1: Tulis tes `Check` yang gagal.** Satu tes per alasan penolakan di R8 yang bisa dibuat di folder sementara, ditambah `Check_ValidMove_HasNoErrorAndCorrectSize`. Tiap penolakan: `Error` terisi dan disk tidak berubah.
- [ ] **Step 2: Tulis tes pemindahan yang gagal.** `sameVolume` diganti fungsi palsu supaya jalur beda drive bisa dites di satu drive.
  - `Move_CrossVolume_CopiesAndLinks`: isi tujuan identik, asal berupa junction, cadangan ada, tahap `AwaitingConfirm`
  - `Move_SameVolume_RenamesAndLinks`: `Backup == null`
  - `Move_Cancelled_KeepsSourceIntact`
  - `Move_LockedSourceFile_KeepsSourceIntact`
  - `Move_BackToOriginalJunction_Works`
  - `Resume_CorruptedCopy_FailsVerification`: ukuran dan waktu sama tapi isi beda; asal tidak berubah
  - `RecoverSwap_*`: satu tes per baris tabel
  - `DeleteBackup_KeepsNewLocation`: file tujuan utuh dan journal kosong
  - `Restore_CrossVolume_BringsBackSource` dan `Restore_SameVolume_BringsBackSource`
- [ ] **Step 3:** Jalankan tes; harus FAIL.
- [ ] **Step 4:** Implementasikan journal, `Check`, lalu alur pindah.
- [ ] **Step 5:** Tes PASS. Commit `feat: move game folders safely`.
- [ ] **Step 6:** Ulangi pindah, batal, dan kembalikan dengan folder dummy sungguhan E: ↔ H:. Bersihkan hanya folder dummy itu.

### Task 6: Jendela utama

**Files:** Create `ViewModels/ViewModelBase.cs`, `RelayCommand.cs`, `GameViewModel.cs`, `MainViewModel.cs`, `Themes/Dark.xaml`; Modify `MainWindow.xaml`, `App.xaml`; Test `MainViewModelTests.cs`

**Interfaces:**
- Consumes: semua service Task 1–3
- Produces: `MainViewModel` dengan `Games`, `SelectedGame`, `PlayCommand`, `OpenLauncherCommand`, `AddGameCommand`, `RemoveGameCommand`, `Refresh(DateTimeOffset now)`; `GameViewModel` dengan `Entry`, `StatusText`, `PlaytimeText`

- [ ] **Step 1: Tulis tes yang gagal**
  - `Status_*`: menghasilkan tepat `Siap`, `Sedang jalan`, `Belum ketemu`
  - `Play_DisabledUnlessReady`
  - `FirstRun_MultipleRoots_AsksUser`: callback `Func<DetectedGame, string?>` dipanggil; `null` berarti `Belum ketemu`
  - `Remove_DoesNotTouchGameFiles`
  - `PlaytimeText`: 0 → `Belum pernah dimainkan`, 90 menit → `1 jam 30 menit`
- [ ] **Step 2:** Tes FAIL, implementasi view model, tes PASS.
- [ ] **Step 3:** Buat UI: sidebar 260 px, background gambar atau gradien, ikon dari exe, Play di kanan bawah. Bisa dipakai dengan keyboard. `DispatcherTimer` 5 detik memanggil `Refresh`; simpan store tiap menit, saat game berhenti, dan saat app ditutup.
- [ ] **Step 4:** Jalankan app dan cek ketiga game, pilihan salinan Silver Palace, dan jendela 1024×640 sampai layar penuh. Commit `feat: add main window`.

### Task 7: Pengaturan dan dialog pindah

**Files:** Create `Views/GameSettingsDialog.xaml`, `Views/MoveGameDialog.xaml`, `ViewModels/MoveGameViewModel.cs`; Modify `MainViewModel.cs`, `MainWindow.xaml`; Test `MoveGameViewModelTests.cs`

**Interfaces:**
- Consumes: `GameMover`, `MoveJournal`, `GameRunner`, `GameStore`
- Produces: `MoveGameViewModel` dengan `Plan`, `Progress`, `StartCommand`, `CancelCommand`, `DeleteBackupCommand`, `RestoreCommand`

- [ ] **Step 1: Tulis tes yang gagal**
  - `Start_DisabledWhenPlanHasError`
  - `Success_UpdatesRootAndExePathAndSaves`: exe di subfolder tetap relatif terhadap root baru
  - `Restore_RevertsPaths`
  - `Play_DisabledWhileMoving`
- [ ] **Step 2:** Tes FAIL, implementasi, tes PASS.
- [ ] **Step 3:** Buat dialog pengaturan (semua field R7). Untuk game manual, root default = folder exe dan user mengonfirmasinya sebelum pindah.
- [ ] **Step 4:** Buat dialog pindah sesuai R8. "Hapus salinan lama" meminta konfirmasi dan menampilkan path lengkapnya. Akses ditolak menampilkan pesan jelas; app tidak otomatis naik jadi admin.
- [ ] **Step 5:** Saat app mulai, panggil `RecoverSwap`. Tahap `Copying` menawarkan "Lanjutkan" atau "Batalkan"; `AwaitingConfirm` menampilkan banner "Hapus salinan lama" / "Kembalikan". Menutup app saat menyalin meminta konfirmasi.
- [ ] **Step 6:** Coba dengan game dummy, termasuk mematikan app di tengah penyalinan. Commit `feat: add settings and move dialogs`.

### Task 8: Publish dan cek akhir

**Files:** Create `README.md`

- [ ] **Step 1:** Tulis README: cara build, pakai, pindah folder, dan peringatan jangan menghapus junction di path lama.
- [ ] **Step 2:** Jalankan `dotnet test`, lalu `dotnet publish src/GameLauncher -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist`. Tes PASS dan `dist\GameLauncher.exe` ada. `dist/` masuk `.gitignore`.
- [ ] **Step 3:** Dari exe hasil publish, cek semua kriteria selesai di PRD. Tutup dan buka lagi: pengaturan masih ada.
- [ ] **Step 4:** Commit `docs: add readme`. Memindahkan game asli hanya dilakukan user sendiri lewat tombol di app; setelahnya cek Play dan launcher resminya.

## Cara eksekusi
Rekomendasi: **Native** (dikerjakan berurutan di sesi ini, lalu satu review di akhir), karena tiap task bergantung pada interface task sebelumnya dan Task 3 butuh user untuk klik UAC. Alternatifnya **Subagent-driven**: review di tiap task, lebih teliti tapi lebih boros.
