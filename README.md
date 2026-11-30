# No Rainbow After

Game horor psikologis *first-person* (FPP) untuk platform **Windows x64** yang dibangun menggunakan Unity.

---

## Fitur Utama

* **Immersive First-Person Perspective (FPP):** Tubuh fisik karakter **Azril** terlihat penuh saat menunduk, dilengkapi efek pandangan melingkar (*vignette*) yang dapat diatur melalui menu *Pause*.
* **Dynamic Stress System:** Barometer stres yang dipengaruhi oleh kegelapan, bahaya di lorong, dan kejaran entitas, lengkap dengan efek visual layar memerah dan mekanik menenangkan diri (*atur napas*).
* **Interactive Environment & Mini-games:** Interaksi objek 3D (lemari persembunyian, dokumen/slip lembur, HP, pintu) serta *minigame* mengetik ala *Monkeytype* di laptop.
* **Stealth, Chase & Grapple Mechanics:** Menyelinap dari patroli senter, melarikan diri dari kejaran **Shadow Monster**, hingga perlawanan jarak dekat (*grapple struggle*) menggunakan **Unity Input System**.

---

## Spesifikasi Teknis

| Komponen | Detail |
| :--- | :--- |
| **Unity Editor** | `6000.6.8f1` |
| **Render Pipeline** | URP `17.6.0` |
| **Input System** | Unity Input System & Legacy Input |
| **Target Platform** | Windows x64 |
| **3D & Audio Assets** | Blender (`BlenderSources/`) & FBX (`Assets/`) |

---

## Menelusuri Mekanik Permainan

| Mekanik | Mulai membaca di sini |
| :--- | :--- |
| Gerak Azril, jongkok, dan kendali saat bersembunyi | [FirstPersonPlayer.cs](Assets/_NoRainbowAfter/Scripts/Player/FirstPersonPlayer.cs) dan [FirstPersonMotor.cs](Assets/_NoRainbowAfter/Scripts/Player/FirstPersonMotor.cs) |
| Masuk lemari dan menghindari Shadow | [HidingWardrobe.cs](Assets/_NoRainbowAfter/Scripts/AI/HidingWardrobe.cs) lalu [ShadowEncounterController.cs](Assets/_NoRainbowAfter/Scripts/AI/ShadowEncounterController.cs) |
| Cincin napas dan pemulihan stres | [BreathingMinigame.cs](Assets/_NoRainbowAfter/Scripts/Player/BreathingMinigame.cs) |
| Sorot polisi, perlindungan di balik benda, dan checkpoint | [ChapterTwoSpotlightEncounter.cs](Assets/_NoRainbowAfter/Scripts/AI/Chapter2/ChapterTwoSpotlightEncounter.cs) dan [ChapterTwoStreet.cs](Assets/_NoRainbowAfter/Scripts/AI/Chapter2/ChapterTwoStreet.cs) |
| Pengejaran di parkiran, grapple QTE, dan penentuan ending | [ChapterThreeFlow.cs](Assets/_NoRainbowAfter/Scripts/AI/Chapter3/ChapterThreeFlow.cs) dan [EndingResolver.cs](Assets/_NoRainbowAfter/Scripts/Narrative/EndingResolver.cs) |

Alat Unity untuk membuat ulang jalan Bab 2, arena Bab 3, dan prefab karakter ada di [folder Editor](Assets/_NoRainbowAfter/Editor). Scene dan prefab hasilnya sudah tersedia saat proyek dibuka.

---

## Cara Menjalankan & Testing Scene

1. Buka *scene* `Assets/_NoRainbowAfter/Scenes/Boot.unity` lalu tekan **Play**.
2. Pilih **Mulai Baru** untuk menjalankan alur cerita penuh mulai dari `Chapter1` hingga `Chapter3`.

Untuk pengujian langsung per bab tanpa mengulang dari awal, buka salah satu *scene* berikut di folder `Assets/_NoRainbowAfter/Scenes/`:

| Scene | Keterangan |
| :--- | :--- |
| `Chapter1` | Mulai langsung di kamar kos pada awal Chapter 1 dan berlanjut ke Chapter 2. |
| `Chapter2` | Mulai di kamar kos dengan objektif esai dan HP Ella siap dimainkan, lalu berlanjut ke Chapter 3. |
| `Chapter3` | Mulai alur Chapter 3 *(pengejaran Shadow Monster, mekanik grapple QTE, & Calm-Approach)*. |
| `FirstPersonTest` | *Scene* pengujian mekanik dasar FPP dan pergerakan. |

> **Catatan:** *Clue* yang dikumpulkan pada *scene* pengujian per bab hanya berlaku selama sesi **Play** berlangsung.

---

## Kontrol Permainan

| Tombol | Fungsi |
| :--- | :--- |
| `W` `A` `S` `D` + Mouse | Bergerak dan mengarahkan kamera |
| `Shift` | *Sprint* (berlari) |
| `Ctrl` | *Crouch* (berjongkok) |
| `E` | Interaksi objek / masuk-keluar lemari / naik bus |
| `Tab` | Minigame atur napas *(menurunkan stres)* / keluar dari laptop (`1x` tekan) |
| `Enter` | Mengirim ketikan tugas pada laptop |
| `F` | Menutup layar inspeksi dokumen *(slip lembur, buku, dll.)* |
| `Esc` | Menu *Pause* *(pengaturan lebar pandang & efek pandangan melingkar)* |

---

## Alur Gameplay per Chapter

### Chapter 1 — Denial and Anger
* **Objektif:** Menyelesaikan tugas kuliah di laptop meja belajar melalui *minigame* mengetik (`5` kalimat, timer `60–30` detik) lalu keluar melewati pintu ujung lorong.
* **Ancaman & Stres:** Stres naik berkala saat berada di lorong gelap (peringatan aktif di `>= 70%`, ambang minimal `75%`). Sembunyi di dalam lemari (`E`) dan tekan `Tab` tepat di area hijau untuk menurunkan stres.
* **Konsekuensi:** Pelarian pertama dari **Shadow** masih memberi kesempatan kabur; tertangkap berikutnya menaikkan stres ke `100%` dan mengulang Chapter 1. Jika stres mencapai `100%` di kamar, Azril akan terduduk terkunci hingga pemain mengatur napas (`Tab`).

### Chapter 2 — Bargaining and Depression 
* **Objektif:** Mengetik esai di kos setelah kembali, lalu menuju pintu ujung lorong saat diminta lembur dan bergerak menuju Halte Pasar.
* **Stealth TKP:** Hindari sorotan senter dua polisi sambil mencari perlindungan menuju halte, lalu tekan `E` di pintu bus untuk naik.
* **Konsekuensi:** Stres awal dimulai dari `50%` (ambang minimal `45%`). Tertangkap polisi menambah stres `10%` dan mengembalikan Azril ke *checkpoint*; mencapai `100%` akan mengulang Chapter 2 dari kos.

### Chapter 3 — ???
* **Pengejaran & Grapple Struggle:** Sekuens kejar-kejaran intens melawan **Shadow Monster** dengan mekanik *grapple struggle* untuk melepaskan diri saat Azril tertangkap.
* **Pendekatan Tenang (*Calm-Approach*):** Mekanik interaksi berbasis kontrol gerakan yang terkendali agar tidak memicu kepanikan dan deteksi musuh.

---

## Instalasi Proyek Setelah Clone

1. Instal **Git** dan **Unity Editor `6000.6.8f1`** melalui Unity Hub *(tambahkan modul **Windows Build Support** untuk keperluan build)*.
2. Clone repository:
   ```bash
   git clone [https://github.com/Sinholms/No-Rainbow-After.git](https://github.com/Sinholms/No-Rainbow-After.git)
