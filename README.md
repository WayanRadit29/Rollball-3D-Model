# Roll-a-Ball — Countdown Challenge

Mini-game 3D untuk tugas Pemodelan 3D ITS. Kendalikan bola, kumpulkan 12 pickup emas, dan hindari musuh merah yang mengejar lewat NavMesh. Project dibuat dengan **Unity `6000.6.0f1`** dan Universal Render Pipeline (URP), mengacu pada [tutorial Roll-a-Ball versi Unity 6.3](https://learn.unity.com/course/roll-a-ball?version=6.3).

## Cara bermain

- Gunakan **WASD** atau **tombol panah** untuk menggerakkan bola. Stik kiri gamepad juga didukung.
- Sentuh pickup emas untuk menambah skor. Kumpulkan semua pickup dalam **60 detik** untuk menang.
- Jika waktu habis atau musuh menyentuh bola, ronde berakhir dengan kekalahan. Timer berhenti saat hasil tampil.

## Menjalankan project

1. Tambahkan folder repo lewat **Unity Hub → Add → Add project from disk**. Buka dengan Unity `6000.6.0f1`.
2. Buka **Assets → Scenes → MiniGame** dari panel Project, lalu tekan **Play** dan fokuskan tab **Game**.
3. Untuk build Windows, buka **File → Build Profiles**, pilih profil Windows dengan `MiniGame` sebagai scene aktif, lalu pilih **Build And Run** dan arahkan output ke `Builds/Windows/`.

## Screenshot

- [Gameplay](docs/screenshots/gameplay.png) memperlihatkan arena, bola, musuh, skor, dan timer.
- [Hasil kemenangan](docs/screenshots/game-result.png) memperlihatkan skor 12/12 dan waktu yang berhenti saat ronde selesai.

## Bantuan AI

ChatGPT/Codex membantu menulis kode, merakit scene Unity, menyiapkan validasi, dan menyusun dokumentasi. Desain gameplay dasar mengikuti Unity Learn. Modifikasi tugas ini adalah aturan countdown 60 detik yang terintegrasi dengan skor, kemenangan, dan kekalahan akibat musuh.
