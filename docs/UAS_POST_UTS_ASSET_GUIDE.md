# Cherzo — quest pasca-UTS dan panduan penggantian aset

Panduan ini mencatat kontrak Q1–Q4 di `Assets/Scenes/AurickAssets.unity`, scene gameplay yang dimuat oleh alur menu Cherzo. Pakai dokumen ini saat mengganti model, material, suara, atau tata letak. Aset berlabel UAS dibuat dari primitif Unity, teks 3D, material URP, dan audio prosedural. Rumah asetnya ada di `Assets/Prefabs/UAS`, `Assets/Materials/UAS`, dan `Assets/Audio/UAS`.

## Alur yang perlu dipertahankan

| Tahap | Pemicu dan progres | Hasil | Uji minimum |
|---|---|---|---|
| Transisi UTS | Scan yang berwenang membuka `Map/Pintu/PintuConPan`. `SlidingDoorController.Opened` menghentikan timer setelah animasi selesai. `ControlRoomWinTrigger` menerima collider pemain saat masuk. | Objective Q1 dimulai satu kali. | Coba akses ditolak dan timer habis, lalu ulangi akses valid. Pastikan pintu bisa dilewati. |
| Q1 System Recovery | Pemain membaca Dashboard, System Logs, IT Recovery Manual dan Physical Pressure Gauge. Pilih `v1.8` lalu jalankan diagnostics. | Objective Q2 aktif. | Coba evidence yang kurang, `v1.7`, `v1.9`, dan `v2.0`. Buka ulang terminal. Diagnostik harus selesai sebelum Q2. |
| Q2 Machinery Recovery | Baca Machinery Manual, lalu tekan `M-01`, `M-02`, `M-03`. Urutan yang tampak di panel sengaja `M-02`, `M-03`, `M-01`. | Gauge stabil dan `Map/Pintu/PintuLab` bisa dibuka. Report tersedia. | Tombol dikunci sebelum manual. Urutan salah mereset progres, klik ganda tidak dihitung, dan reset setelah berhasil tidak bisa mengunci ulang lab. |
| Q3 Antidote Preparation | Baca Emergency Research Report dan Research Notebook. Kumpulkan sampel dan Delivery Device. Masukkan `CX-A`, `CX-C`, `CX-E` dalam urutan bebas. Ambil Chelator-X yang muncul di output tray. | Kedua item membuka Q4 saat pemain kembali ke Control Room. | Coba resep salah, output ganda, dan dua urutan pengambilan device–antidote. Keluar dan masuk kembali ke lab. |
| Q4 Final Rescue | Trigger Control Room melepas pintu observasi. Laras berjalan mendekat, berhenti saat Recovery, lalu kembali mengejar. Arahkan crosshair ke Laras saat Recovery dan tekan `E`. | Chelator-X dipakai sekali, Laras berhenti, panel Mission Complete tampil. | Coba sasaran salah dan interaksi sebelum Recovery. Uji Escape, timeout, retry dua kali, penyelesaian, restart dan Main Menu. |

## Registri objek Control Room

Seluruh prefab tabel berada di `Assets/Prefabs/UAS`. Posisi adalah koordinat dunia `(x, y, z)` pada `AurickAssets`. Target world-space bisa digeser melalui instance scene selama aksesnya tetap bebas tabrakan. Nilai `station` pada `UasStationInteraction` menentukan tugas setiap prop dan terserialized dalam prefab.

| Prefab `.prefab` | Instance / posisi | Root komponen, child penting, dan visual yang aman diganti |
|---|---|---|
| `HydraRecoveryTerminal` | `UASControlRoomStations/HydraRecoveryTerminal` `(-2.25, 0.50, 39.24)` | Root menyimpan `BoxCollider`, `UasStationInteraction` dan `station=Terminal`. Ganti kabinet, monitor dan keyboard. Pertahankan bidang depan yang mudah dibidik. |
| `ITRecoveryManual` | `UASControlRoomStations/ITRecoveryManual` `(-3.57, 0.50, 38.73)` | `station=RecoveryManual`. Ganti dudukan dan clipboard. Pertahankan collider yang melekat pada root prop. |
| `PhysicalPressureGauge` | `UASControlRoomStations/PhysicalPressureGauge` `(-5.18, 1.82, 37.76)` | `station=Gauge`. `gaugeNeedle` menunjuk `NeedlePivot`; script mengubah rotasi lokal Z dari 58° ke −58°. Pertahankan pivot dan orientasi atau pasang ulang jarum pengganti ke pivot. Collider ekstra menopang dudukan lantai. |
| `MachineryManual` | `UASControlRoomStations/MachineryManual` `(2.98, 0.50, 38.51)` | `station=MachineryManual`. Ganti visual dokumen dan dudukan sambil mempertahankan collider. Dependensi modul ditampilkan di UI. |
| `MachineryControlPanel` | `UASControlRoomStations/MachineryControlPanel` `(1.55, 0.50, 39.23)` | `station=MachineryPanel`. `moduleLights` berisi tiga renderer dengan urutan **M-02, M-03, M-01**. Material indikator perlu properti `_BaseColor`. Label fisik, slot, dan urutan di UI harus tetap konsisten. |
| `EmergencyResearchReport` | `UASControlRoomStations/EmergencyResearchReport` `(3.70, 0.50, 36.91)` | `station=Report`. Visual papan boleh diganti. Interaksi mendorong fase `Report → Craft`; laporan bisa dibuka ulang saat Q3. |
| `LarasObservationPartition` | `UASRescueArena/LarasObservationPartition` `(1.93, 0.50, 34.08)`, yaw `90°` | Pertahankan frame dan penanda area. `SlidingGrille` adalah child dengan collider yang dinonaktifkan saat Q4 mulai. Bind `UasRescueController.observationGate` ke bagian yang benar-benar membuka. |
| `LarasResearcher` | `UASRescueArena/LarasResearcher` `(2.64, 0.50, 34.08)`, yaw `−90°` | Root menyimpan `UasLarasInteraction` dan `CapsuleCollider`. `Visuals/UpperBody` menerima pose, `LeftArm` dan `RightArm` menerima ayunan, `StatusBeacon` memakai `_BaseColor`. Model pengganti perlu menghadap **lokal +Z**, telapak di origin, dan tinggi sekitar 1,76 m. Tautkan ulang empat referensi visual bila nama atau hierarkinya berubah. |

Enam station Q1/Q2 di atas memakai field `panel` yang dioverride per scene instance menuju `GameplaySystems/UasRecoveryPanel`. Prefab standalone menyimpan pilihan station dan bentuknya. Penentuan quest tetap berasal dari komponen tersebut.

## Registri objek Laboratory Testing

Semua instance ada di `UASLaboratoryStations`. Prop utama menghadap ke area pendekatan dari sisi timur, yaw `−90°`.

| Prefab `.prefab` | Instance / anchor | Bagian yang mesti dipertahankan |
|---|---|---|
| `ResearchNotebook` | `ResearchNotebook` `(-9.60, 0.50, 24.98)` | `station=ResearchNotebook`, collider, dan referensi `panel`. Ganti bentuk papan, buku atau dudukan. |
| `LaboratorySampleRack` | `LaboratorySampleRackA` `(-11.75, 0.50, 25.75)` dan `LaboratorySampleRackB` `(-12.60, 0.50, 29.00)` | Rak adalah prop dengan collider bagian bawah. Vial menjadi child instance rak, jadi ikut saat rak digeser. Pastikan vial tetap di depan collider rak setelah memperbarui visualnya. |
| `ResearchSample` | `ResearchSampleA` hingga `ResearchSampleF`; rak A memegang A/B/C, rak B memegang D/E/F. | `UasQuestPickup.item` adalah sumber identitas unik. `Visuals/SampleLabel` dioverride menjadi `CX-A`–`CX-F` di scene. Gunakan kekontrasan yang sama untuk keenam sampel agar visual tidak membocorkan jawaban. |
| `LaboratorySynthesizer` | `LaboratorySynthesizer` `(-15.00, 0.50, 26.30)` | `station=Synthesizer`, collider, referensi `panel`, dan `AntidoteOutputAnchor`. Tampilan tiga slot boleh diganti. Anchor membawa scene instance `ChelatorX`. |
| `MedicalSupplyCabinet` | `MedicalSupplyCabinet` `(-10.60, 0.50, 30.80)` | `DeliveryDeviceAnchor` membawa scene instance `DeliveryDevice`. Sesuaikan anchor agar collider alat tetap bisa dibidik dari depan setelah mengganti visual kabinet. |
| `DeliveryDevice` | `MedicalSupplyCabinet/DeliveryDeviceAnchor/DeliveryDevice` | `UasQuestPickup.item=DeliveryDevice`. Collider dan `progression` mengizinkan pengambilan sekali pada Q3 dalam urutan bebas. Model boleh diganti dengan alat fiktif lain. |
| `ChelatorX` | `LaboratorySynthesizer/AntidoteOutputAnchor/ChelatorX` | `UasQuestPickup.item=Antidote`. Instance scene mulai **inactive** dan direferensikan oleh `UasProgression.antidotePickup`. Setelah resep valid, instance ini muncul satu kali dan harus diambil dengan interaksi. |

Pemetaan varian sampel dalam Inspector adalah `SampleA → CX-A` hingga `SampleF → CX-F`. Bahan quest tersimpan di `UasRunState`, dengan koleksi diperlihatkan di synthesizer. Item tersebut tidak masuk inventory umum agar tidak terlempar atau hilang saat pemain membawa ID Card. `UasQuestItems` menyediakan label. Bila label diubah, perbarui `UasQuestItems`, teks notebook, label fisik, dan skenario uji bersama.

## Wiring, audio dan material

| Objek atau file | Referensi yang perlu diperiksa |
|---|---|
| `GameplaySystems/UasProgression` | `eventHub` dan `hud` dari `GameplaySystems`; `controlRoomDoor` → `PintuConPan`; `labDoor` → `PintuLab`; `antidotePickup` → instance `ChelatorX` yang inactive. |
| `GameplaySystems/UasRecoveryPanel` | `progression`, `inventory`, dan `rescue`. Panel yang sama menangani terminal, notebook, synthesizer, pause, retry, dan ending. |
| `GameplaySystems/UasRescueController` | `progression`, `panel`, `laras`, `retryPoint`, `observationGate`, dua AudioSource, dan dua cue. Default adalah Idle 1,5 detik, Chase 5 detik, Recovery 3 detik, dan total 120 detik aktif. |
| `UASRescueArena/RescueEntryTrigger` | `BoxCollider.isTrigger=true`, `UasRescueArenaTrigger.rescue` → controller. Posisinya mencakup jalur masuk Control Room, sementara fase `RescueReturn` menjadi guard. |
| `UASRescueArena/RescueRetryPoint` | Titik di area masuk `(-2.17, 0.68, 33.75)`, yaw `76°`. Sediakan ruang untuk capsule pemain, line of sight ke arena, dan lantai yang bisa diinjak. Retry menyimpan stamina awal encounter dan memakai checkpoint lokal. |
| `UasLarasInteraction` | `arenaMin` dan `arenaMax` menyimpan batas X/Z rute pengejaran. Kecepatan default 1,65 m/detik. Pertahankan area tanpa rintangan besar atau validasi ulang rutenya. Pengantaran perlu ray ke capsule Laras tanpa collider penghalang. |
| `FacilityAlertLoop.wav` | `UASRescueArena/FacilityAlertAudio.clip`. Loop mulai pada Q1, volumenya turun setelah Q2, lalu berhenti saat Laras berhasil ditolong. |
| `RescueWindowCue.wav`, `MissionCompleteCue.wav` | `UasRescueController.recoveryCue` dan `successCue`, dimainkan lewat `RescueCueAudio`. Cue teks dan timer tetap tampil jika audio dimatikan. |
| Material `ConsoleHousing`, `ConsoleTrim`, `DisplayGlass`, `ManualPaper` | Badan, trim, permukaan display dan lembar dokumen. Prefab membagi material untuk menjaga palet yang sama. |
| Material `StatusIndicator`, `SafetyIndicator`, `SampleContainer` | Indikator, aksen peringatan dan keenam sampel. Renderer yang dibaca script harus tetap memiliki shader dengan `_BaseColor`. |
| Material `ResearcherCoat`, `ResearcherHair`, `ResearcherSkin` | Palet model Laras. Bisa diganti di prefab selama hierarchy pivot animasi dan capsule tetap valid. |

## Cara mengganti aset tanpa memutus quest

1. Buka prefab lewat **Prefab Mode**. Ganti model di bawah root yang sudah ada atau di child `Visuals`. Simpan file `.meta` dan aset prefab lama agar referensi scene tidak hilang. Bila model baru ada di file eksternal, jadikan child di prefab existing.
2. Pertahankan komponen interaksi, collider, dan nilai `station` atau `item` pada root. Model impor kadang membawa collider sendiri. Periksa collider tambahan supaya tidak menutupi hitbox interaksi atau menghalangi jalur pemain.
3. Untuk gauge, panel mesin, Laras, dan grille observasi, cek kembali setiap field di Inspector. Gauge dan model Laras memiliki pivot yang dipakai runtime. Pastikan `moduleLights` mempertahankan urutan kiri ke kanan yang sudah ditetapkan dan warna tetap disertai teks di UI.
4. Saat menggeser rak, kabinet atau synthesizer, periksa child pickup ikut berpindah. Gunakan `AntidoteOutputAnchor` dan `DeliveryDeviceAnchor` untuk menyesuaikan letak alat pada model baru. Preview dalam Scene View dan uji dengan pemain dari depan. Jarak interaksi di scene sekitar **1,5 m**.
5. Untuk model Laras dengan rig lain, pertahankan root capsule dan referensi sebagai titik integrasi. Jika kontrol pose diganti Animator, migrasikan empat pose Idle/observation, Chase, Recovery, dan Rescued sebelum melepas binding pose lama. Uji sasaran dengan ray, gerak di area terbuka, dan spawn ulang.
6. Uji perubahan material dan suara di build target. Pastikan label terbaca dengan efek pixelation dan tiap perubahan fase punya tanda nonwarna. Setelah mengganti aset, jalankan alur yang terkait dan uji kembali kedua pintu, pause, serta retry.

Aset buatan sendiri ini tidak mengambil model atau audio dari paket eksternal. Jika menggantinya dengan aset pihak ketiga, catat sumber, lisensi dan kreditnya bersama perubahan prefab.

## Kode tempat aturan disimpan

- `UasRunState.cs` menyimpan fase, aturan dan kepemilikan item per run. `UasQuestItems.cs` memetakan ID ke label.
- `UasProgression.cs` menghubungkan event, pintu, HUD, dan kemunculan output synthesizer.
- `UasStationInteraction.cs` dan `UasQuestPickup.cs` menghubungkan prop ke sistem interaksi existing. `UasRecoveryPanel.cs` menampilkan status dan mengelola fokus input saat modal aktif.
- `UasRescueArenaTrigger.cs` membuka encounter, `UasRescueController.cs` menangani timer dan retry, dan `UasLarasInteraction.cs` menangani collider target, ray, rute dan pose.

## Build dan status verifikasi

Build lengkap ada di `Builds/CherzoUASComplete/Cherzo.exe`. Simpan executable bersama folder `Cherzo_Data` dan DLL. Build Q2 terdahulu berada di `Builds/CherzoUAS`. Salinan source sebelum integrasi Q3–Q4 ada di `Builds/Backups/PreCompletionSource`, dengan checksum di `SourceChecksums.json`.

- **Lulus Play Mode** — 71 pemeriksaan, termasuk terminal IT yang ada, transisi scanner UTS, delapan station, semua pickup, kedua pintu, Q1–Q4, pause, retry, pengantaran yang valid, restart dan Main Menu. Runner menyuplai prasyarat UTS sebelum Control Room melalui fixture dan memendekkan timer Q4 untuk menguji beberapa siklus.
- **Lulus uji aturan** — 20 kombinasi unik, keenam permutasi yang valid, kedua urutan koleksi item, penolakan sampel yang belum dikumpulkan dan penyelesaian tunggal.
- **Lulus build dan startup Windows** — 0 error dan 488 warning saat build. Warning paling banyak berasal dari shader Unity AI Inference. Warning skrip hilang dan collider skala negatif pada scene lama tetap bisa terlihat di log Play Mode.
- **Belum diuji manual** — playthrough penuh dari menu menggunakan input pemain, klik dan transisi fokus cursor di jendela game, serta penilaian keterbacaan UI pada beberapa resolusi. Uji yang perlu dimainkan mengikuti tabel alur di atas.

Log lokal ada di `Logs/UasFinalRelease.log`, `Logs/UasFinalWindowsBuild.log`, dan `Logs/UasFinalWindowsSmoke.log`. Kompatibilitas terminal UTS diperbaiki dengan membatasi pembacaan input lama ke build yang mengaktifkan Legacy Input Manager. Pengujian terminal memakai puzzle izin kartu di dalam game.
