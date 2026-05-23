# Team Kicawers

Bot Robocode Tank Royale berbasis algoritma greedy untuk mata kuliah Strategi Algoritma ITERA.

## Bot yang Tersedia
- RajaIblis -> Greedy pemilihan target
- RajaIF -> Greedy pemilihan kekuatan peluru
- SiAyam -> Greedy pemilihan posisi gerakan
- SiKicaw -> Greedy evaluasi risiko posisi (bot utama)

---

# Penjelasan Algoritma Greedy

## 1. RajaIblis : Greedy Target Selection

```bash
score = closeness + weakness
```

Keterangan:
- closeness -> semakin dekat musuh maka skor makin tinggi
- weakness -> semakin kecil energi musuh maka skor makin tinggi

Bot akan memilih musuh dengan skor tertinggi untuk diserang.

---

## 2. RajaIF : Greedy Fire Power

```bash
score = (damage × hitChance) - energyPenalty
```

Bot mencoba beberapa pilihan firepower lalu memilih yang paling optimal berdasarkan:
- damage
- peluang mengenai target
- energi yang digunakan

---

## 3. SiAyam : Greedy Movement Position

```bash
score = idealDistanceScore + wallScore
```

Bot memilih posisi terbaik berdasarkan:
- jarak ideal terhadap musuh
- jarak aman dari dinding

---

## 4. SiKicaw : Greedy Minimum Risk

```bash
risk = waveDanger + enemyThreat + crowdPenalty + wallPenalty
```

Bot mengevaluasi banyak kandidat posisi lalu memilih posisi dengan risiko paling kecil.

---

# Requirement

```bash
- .NET SDK 8.0+
- Robocode Tank Royale Server
- Git (Opsional)
```

---

# Instalasi

## Clone Repository

```bash
git clone https://github.com/hanungdata-prog/GreedyBotSIKICAW
```

## Masuk ke Folder Project

```bash
cd GreedyBotSIKICAW
```

---

# Cara Menjalankan Bot

1. Pastikan localhost/server Robocode Tank Royale aktif
2. Masuk ke folder bot yang ingin dijalankan
3. Jalankan command berikut:

```bash
dotnet run
```

Contoh:

```bash
cd SiKicaw
dotnet run
```

---

# Build Program

```bash
dotnet build
```

---

# Kendala Saat Development

```bash
- Bot sering menabrak dinding saat movement terlalu agresif
- Sulit menyeimbangkan attack dan defense
- Evaluasi kandidat posisi terlalu banyak membuat movement lebih berat
- Radar terkadang kehilangan target saat musuh bergerak cepat
- Strategi greedy kompleks membutuhkan optimasi agar tidak timeout
```

---

# Hasil Pengujian

```bash
SiKicaw vs RajaIblis -> Menang
SiKicaw vs RajaIF    -> Menang
SiKicaw vs SiAyam    -> Menang
```

---

# Author

```bash
Team Kicawers

M. Arfa Raditya          - 124140015
Muhammad Irfan Ramadhan  - 124140159
Hanung Akbar Pramusintho - 124140207

Teknik Informatika
Institut Teknologi Sumatera (ITERA)
```

---

# Link

```bash
Github  : https://github.com/hanungdata-prog/GreedyBotSIKICAW
Website : https://kicawersbot.harch.site
Youtube : https://youtu.be/dW7z3KjKA8M
```
