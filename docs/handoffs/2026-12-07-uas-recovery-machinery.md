# Handoff UAS — system recovery dan machinery

Untuk progres setelah milestone Q2, lihat [panduan pasca-UTS dan registri aset Q1–Q4](../UAS_POST_UTS_ASSET_GUIDE.md).

**Status:** Implemented sampai Q2 dan pembukaan lab. Acceptance Play Mode terotomasi lulus pada Unity `6000.3.23f1`. Ruang lingkup berakhir pada `EmergencyResearchReport`, yang membuka narasi untuk Q3.

## Perubahan dan wiring scene

`AurickAssets` memasang `UasProgression` dan `UasRecoveryPanel` pada `GameplaySystems`. `UasRunState` menyimpan fase dan aturan puzzle per run. `ControlRoomWinTrigger` memakai event area existing untuk memulai Q1. Scene tanpa referensi `UasProgression` tetap memakai jalur kemenangan UTS.

- `SlidingDoorController.Opened` diterbitkan setelah animasi pintu selesai. `UasProgression` menerima otorisasi dari `GameplayEventHub` dan mengamati `Opened` hanya pada pintu yang direferensikan di Inspector, `PintuConPan`.
- `GameplayHUDController.TryCompleteUtsCountdown()` menghentikan countdown yang masih aktif, menyembunyikan timer, dan melepas listener objective UTS. Setelah masuk Control Room, objective berikutnya berasal dari fase UAS.
- `PintuLab` memakai `ManualDoorInteraction` existing. `UasProgression` menahan interlock sampai tiga modul aktif. Reset modul setelah selesai ditolak oleh aturan progresi.
- `UasRecoveryPanel` memakai satu panel interaksi untuk terminal, dokumen, gauge, dan mesin. Saat dibuka lewat `IInteractable`, panel menyimpan status cursor dan komponen input pemain, lalu memulihkannya saat ditutup.

| Prefab di `Assets/Prefabs/UAS` | Posisi di `AurickAssets` (x, y, z) | Interaksi |
|---|---|---|
| `HydraRecoveryTerminal` | `(-2.25, 0.50, 39.24)` | Dashboard, logs, backup manager, diagnostics |
| `ITRecoveryManual` | `(-3.57, 0.50, 38.73)` | Kriteria backup dan petunjuk validasi |
| `PhysicalPressureGauge` | `(-5.18, 1.82, 37.76)` | Status tekanan aktual dan jarum yang mengikuti aktivasi mesin |
| `MachineryManual` | `(2.98, 0.50, 38.51)` | Dependensi modul M-01, M-02, M-03 |
| `MachineryControlPanel` | `(1.55, 0.50, 39.23)` | Tiga kontrol, indikator fisik, dan reset sebelum selesai |
| `EmergencyResearchReport` | `(3.70, 0.50, 36.91)` | Laporan Laras dan pengantar Q3 setelah fasilitas stabil |

Enam prefab ditempatkan di `UASControlRoomStations`. Masing-masing instance mengacu ke panel pada `GameplaySystems`. Material ada di `Assets/Materials/UAS` dan memakai shader Lit/Unlit URP yang terpasang. Tidak ada perubahan package, scene build list, atau kontrak inventory.

## Validasi

- **Lulus** — 27 pemeriksaan logika fase, bukti, backup, diagnostics, urutan dan reset modul, serta input berulang.
- **Lulus** — Play Mode memakai scanner, ID Card melalui adapter inventory, event UTS existing sebagai prasyarat, animasi dan collider pintu, dan collider pemain untuk masuk Control Room. Uji juga membuktikan timer UTS masih dapat memicu jalur kalah sebelum akses. Jalur penuh lobi sampai scanner belum dimainkan secara manual.
- **Lulus** — Keenam prop punya satu posisi pendekatan yang bebas tabrakan dan bisa dibidik dari jarak interaksi pemain. Gauge dipindah dari dinding belakang ke dudukan sisi kiri setelah uji collider menemukan konsol lama menghalangi pendekatan.
- **Lulus** — Backup salah memberi hasil penolakan sesuai jenisnya, diagnostics hanya memajukan fase sekali, modul yang salah mereset urutan, lab tetap terkunci sampai urutan benar, dan pintu lab terbuka dengan collider keluar dari lintasan.
- **Lulus** — Build Windows menghasilkan `Builds/CherzoUAS/Cherzo.exe` dengan 0 error dan 488 warning, terutama shader dari package AI Inference yang sudah terpasang. Executable lulus startup tanpa jendela game. Log lokal ada di `Logs/UasReleaseValidation.log` dan `Logs/UasWindowsSmoke.log`.
- **NOT RUN** — Klik, fokus jendela, dan pemulihan cursor pada UI di game window. Batch Play Mode tidak memberi cursor lock. Skenario interaktif mencakup membuka dan menutup terminal dengan Esc, menekan Tab/Q saat modal terbuka, dan membaca ulang bukti.
- **Planned** — Notebook, bahan, synthesizer, dan rescue tetap tahap Q3–Q4. Membaca laporan mengantar ke arah lab dan mempertahankan milestone Q2.

Warning baseline tentang skrip hilang dan scale negatif pada collider pintu masih tercatat. Uji fisik untuk kedua pintu yang digunakan kelanjutan UAS lulus.
