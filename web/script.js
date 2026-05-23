// Pure JavaScript research site: navigation, code actions, formulas, and canvas simulations.
const $ = (selector, root = document) => root.querySelector(selector);
const $$ = (selector, root = document) => [...root.querySelectorAll(selector)];

const formulas = [
  {
    title: "1. Jarak Euclidean",
    code: "SiKicaw.Dist, SiAyam.Distance, DistanceTo(...) di semua bot",
    math: "d = sqrt((x2 - x1)^2 + (y2 - y1)^2)",
    symbols: "x1,y1 = posisi asal; x2,y2 = posisi target, musuh, wave, dinding, atau kandidat gerak.",
    purpose: "Menjadi dasar hampir semua keputusan: memilih target dekat, menjaga jarak ideal, menghitung travel time peluru, menilai risiko posisi, dan mendeteksi musuh yang terlalu dekat.",
    example: "Bot di (100,120), musuh di (340,300). dx=240, dy=180, d=sqrt(240^2+180^2)=sqrt(90000)=300.",
    strategy: "Dalam route planning, jarak adalah komponen cost/heuristic. Dalam greedy selection, jarak diubah menjadi skor closeness atau penalti."
  },
  {
    title: "2. Absolute Bearing",
    code: "SiKicaw.AbsBearing, BearingTo(...), GunBearingTo(...), RadarBearingTo(...)",
    math: "theta = atan2(y2 - y1, x2 - x1) * 180 / pi",
    symbols: "theta = arah absolut dari titik asal ke titik tujuan dalam derajat; atan2 menjaga kuadran arah tetap benar.",
    purpose: "Dipakai untuk mengarahkan body, radar, gun, escape angle, anti-gravity, dan wave bearing.",
    example: "Dari (100,120) ke (340,300): atan2(180,240)=36.87 derajat. Artinya target berada serong kanan-atas.",
    strategy: "Mengubah state geometris menjadi aksi. Ini jembatan antara model pencarian posisi dan command movement/targeting."
  },
  {
    title: "3. Normalisasi Sudut Absolut",
    code: "SiKicaw.NormAbs",
    math: "NormAbs(a) = a mod 360; jika a < 0 maka a = a + 360",
    symbols: "a = sudut dalam derajat sebelum dinormalisasi.",
    purpose: "Memastikan bearing absolut selalu berada pada rentang 0 sampai 360 derajat.",
    example: "a=-30 menghasilkan 330 derajat. a=725 menghasilkan 5 derajat.",
    strategy: "Normalisasi menghindari state ganda. Dalam pencarian/heuristik, 5 derajat dan 365 derajat harus dianggap arah yang sama."
  },
  {
    title: "4. Normalisasi Sudut Relatif",
    code: "SiKicaw.NormRel, NormalizeRelativeAngle, GunBearingTo/RadarBearingTo secara implisit",
    math: "NormRel(a): a mod 360; jika a > 180 maka a -= 360; jika a < -180 maka a += 360",
    symbols: "a = selisih sudut antara arah sekarang dan arah tujuan.",
    purpose: "Membuat bot memilih putaran terpendek saat memutar badan, radar, atau gun.",
    example: "Selisih 270 derajat dinormalisasi menjadi -90 derajat, jadi bot cukup berputar kanan 90 derajat, bukan kiri 270 derajat.",
    strategy: "Ini optimasi lokal: dari dua aksi putar yang ekuivalen, dipilih aksi dengan biaya rotasi minimum."
  },
  {
    title: "5. Konversi Derajat ke Radian",
    code: "SiKicaw.ToRad, SiAyam.BuildCandidate",
    math: "rad = deg * pi / 180",
    symbols: "deg = sudut derajat; rad = sudut radian untuk Math.Sin dan Math.Cos.",
    purpose: "C# Math.Sin dan Math.Cos memakai radian, sementara Robocode/Tank Royale banyak memakai derajat.",
    example: "90 derajat = 90*pi/180 = pi/2 radian. cos(pi/2)=0 dan sin(pi/2)=1.",
    strategy: "Konversi unit menjaga model matematis konsisten saat membuat kandidat posisi."
  },
  {
    title: "6. Proyeksi Titik Kandidat",
    code: "SiAyam.BuildCandidate, SiKicaw.DoWarMovement, DoDuelMovement, TryEscapeCollision",
    math: "x' = x + cos(theta) * r; y' = y + sin(theta) * r",
    symbols: "x,y = posisi bot; theta = heading/angle; r = jarak proyeksi atau radius gerak; x',y' = kandidat posisi.",
    purpose: "Membentuk titik tujuan lokal sebelum dinilai oleh score atau risk function.",
    example: "Bot (200,200), theta=0, r=150 menghasilkan (350,200). theta=90 menghasilkan (200,350).",
    strategy: "Ini bentuk route planning lokal. Bot tidak mencari seluruh grid, tetapi membuat sejumlah node kandidat di sekitar posisi sekarang."
  },
  {
    title: "7. Clamp Batas Arena",
    code: "SiKicaw.Clamp, Math.Clamp di SiAyam, prediksi target SiKicaw",
    math: "clamp(v, lo, hi) = max(lo, min(hi, v))",
    symbols: "v = nilai koordinat/prediksi; lo dan hi = batas minimum dan maksimum.",
    purpose: "Mencegah kandidat atau prediksi keluar arena. SiAyam memakai batas 36, SiKicaw sering memakai 18 atau HardWall.",
    example: "Jika ArenaWidth=800 dan x'=820, clamp(820,36,764)=764.",
    strategy: "Pruning constraint. State yang tidak valid dikembalikan ke ruang solusi yang legal."
  },
  {
    title: "8. Minimum Wall Distance",
    code: "SiAyam.MinimumWallDistance, SiKicaw wall distance penalty",
    math: "wDist = min(x, ArenaWidth - x, y, ArenaHeight - y)",
    symbols: "x,y = posisi kandidat; ArenaWidth/ArenaHeight = ukuran arena.",
    purpose: "Mengukur seberapa dekat kandidat dengan dinding terdekat.",
    example: "Arena 800x600, kandidat (90,500): min(90,710,500,100)=90. Dinding terdekat berjarak 90.",
    strategy: "Digunakan sebagai reward di SiAyam dan penalty di SiKicaw. Ini adalah cost berbasis constraint lingkungan."
  },
  {
    title: "9. Movement Score SiAyam",
    code: "SiAyam.MovementScore",
    math: "score = 1000 - abs(distanceToEnemy - IdealDistance) + wallScore",
    symbols: "IdealDistance=300; wallScore=jarak minimum kandidat ke dinding.",
    purpose: "Memilih kandidat yang dekat dengan jarak duel ideal sekaligus tidak menempel dinding.",
    example: "distanceToEnemy=280, wallScore=90. score=1000-abs(280-300)+90=1070.",
    strategy: "Greedy local optimization. Dari empat kandidat, bot langsung mengambil skor tertinggi tanpa backtracking."
  },
  {
    title: "10. Pembalikan Drive Saat Bearing Lebih dari 90 Derajat",
    code: "SiAyam.DriveTo, SiKicaw movement execution",
    math: "jika abs(bearing) > 90: bearing = NormRel(bearing +/- 180), distance = -distance",
    symbols: "bearing = sudut relatif tujuan terhadap badan bot; distance negatif berarti mundur.",
    purpose: "Membuat bot memilih mundur jika tujuan lebih dekat dicapai dengan membalik arah gerak daripada memutar badan terlalu jauh.",
    example: "bearing=140 derajat. Bot ubah menjadi -40 derajat dan distance negatif, sehingga cukup belok 40 derajat sambil mundur.",
    strategy: "Optimasi biaya aksi: minimasi rotasi badan untuk mencapai node tujuan."
  },
  {
    title: "11. Target Score RajaIblis",
    code: "RajaIblis.TargetScore",
    math: "score = 1000 / (distance + 1) + (100 - enemyEnergy)",
    symbols: "distance = jarak bot ke musuh; enemyEnergy = energi musuh.",
    purpose: "Menggabungkan dua preferensi: musuh dekat lebih mudah ditembak, musuh lemah lebih mudah dieliminasi.",
    example: "Musuh A distance=100 energy=30: score=1000/101+70=79.90. Musuh B distance=300 energy=20: score=1000/301+80=83.32. B dipilih karena lebih lemah.",
    strategy: "Greedy Best First Search pada daftar musuh: setiap musuh adalah node, node dengan heuristic score tertinggi dipilih."
  },
  {
    title: "12. Fire Power Score RajaIF",
    code: "RajaIF.ChooseFirePowerByScore",
    math: "hitChance = 1 / (1 + distance / 400); score = damage * hitChance - energyPenalty; damage = 4 * power",
    symbols: "power = kandidat kekuatan peluru; distance = jarak target; energyPenalty = power.",
    purpose: "Memilih power tembakan terbaik dari opsi 0.8, 1.3, 1.9, 2.5, dan 3.0.",
    example: "distance=300, power=2.5. hitChance=1/(1+0.75)=0.571, damage=10, score=10*0.571-2.5=3.21.",
    strategy: "Brute force kecil atas daftar opsi, lalu greedy memilih skor maksimum."
  },
  {
    title: "13. Target Score SiKicaw Mode Duel",
    code: "SiKicaw.DuelTargetScore",
    math: "score = 0.28*closeness + 0.26*weakness + 0.16*slowness + 0.22*dataQ + lockBonus",
    symbols: "closeness=1-min(dist/550,1); weakness=1-min(energy/70,1); slowness=1-abs(speed)/8; dataQ=min(scanCount/8,1).",
    purpose: "Dalam duel, target diprioritaskan berdasarkan kedekatan, kelemahan energi, gerak lambat, kualitas data scan, dan bonus target yang sudah dikunci.",
    example: "dist=275, energy=35, speed=4, scan=8, lock=0.12. Komponen: 0.5,0.5,0.5,1. score=0.14+0.13+0.08+0.22+0.12=0.69.",
    strategy: "Weighted greedy heuristic. Bobot menunjukkan prioritas desain strategi."
  },
  {
    title: "14. Target Score SiKicaw Mode War",
    code: "SiKicaw.WarTargetScore",
    math: "score = baseScore + finisher + recoveryBonus + farPenalty",
    symbols: "baseScore=0.30*closeness+0.25*weakness+0.20*slowness+0.25*dataQ; finisher naik saat energy target rendah.",
    purpose: "Dalam mode war, bot lebih agresif pada musuh lemah dan memberi bonus recovery saat sedang dikeroyok.",
    example: "base=0.62, target energy=18 memberi finisher=0.35, sedang dikeroyok target terlemah memberi recovery=0.50, score=1.47.",
    strategy: "Heuristic multi-objective: survival dan eliminasi target digabung dalam satu fungsi evaluasi."
  },
  {
    title: "15. Radar Lock dan Overshoot",
    code: "SiAyam.LockRadar, RajaIF.LockRadar, RajaIblis.LockRadar, SiKicaw.DoRadar",
    math: "radarTurn = radarBearing + sign(radarBearing) * overshoot",
    symbols: "radarBearing = sudut relatif radar ke target; overshoot biasanya 20 derajat atau bearing*2 pada SiKicaw.",
    purpose: "Radar tidak hanya tepat ke posisi target, tetapi melewati sedikit agar target tetap tersapu saat bergerak.",
    example: "radarBearing=12 derajat, overshoot=20. radarTurn=32 derajat.",
    strategy: "Greedy tracking: menjaga informasi target tetap segar agar keputusan berikutnya memakai data terbaru."
  },
  {
    title: "16. Clamp Radar Turn SiKicaw",
    code: "SiKicaw.ClampRadarTurn",
    math: "jika abs(turn)<3 maka turn=3*sign(turn); selain itu clamp(turn,-360,360)",
    symbols: "turn = perintah putar radar sebelum dibatasi.",
    purpose: "Mencegah radar bergerak terlalu kecil sehingga scan lambat, dan mencegah perintah berlebihan.",
    example: "turn=1.2 menjadi 3. turn=480 menjadi 360.",
    strategy: "Bounding pada aksi. Ini mirip branch-and-bound kecil untuk ruang aksi radar."
  },
  {
    title: "17. Bullet Speed",
    code: "SiKicaw.BulletSpeed",
    math: "bulletSpeed = 20 - 3 * power",
    symbols: "power = kekuatan peluru; bulletSpeed = kecepatan peluru per tick.",
    purpose: "Semakin besar power, peluru lebih lambat tetapi damage lebih besar. Rumus ini dipakai pada prediksi target dan wave.",
    example: "power=2.0 menghasilkan speed=14. power=3.0 menghasilkan speed=11.",
    strategy: "Trade-off optimization antara damage dan akurasi waktu tempuh."
  },
  {
    title: "18. Travel Time Peluru",
    code: "SiKicaw.LinearPredict, CircularPredict, DoWarBot6Targeting",
    math: "time = distance / bulletSpeed",
    symbols: "distance = jarak bot ke posisi aim; bulletSpeed = 20 - 3*power.",
    purpose: "Menentukan berapa tick musuh akan bergerak sebelum peluru sampai.",
    example: "distance=420, power=2, speed=14, time=30 tick.",
    strategy: "Prediksi state masa depan. Bot menembak ke posisi yang diperkirakan, bukan hanya posisi saat ini."
  },
  {
    title: "19. Estimasi Velocity Musuh",
    code: "SiKicaw.EnemyData.FromScan",
    math: "measuredVx=(x-prevX)/deltaTurn; directionalVx=cos(dir)*speed; vx=0.6*measuredVx+0.4*directionalVx",
    symbols: "deltaTurn = selisih turn scan; dir = arah musuh; speed = kecepatan dari event scan.",
    purpose: "Menghaluskan velocity agar prediksi linear tidak terlalu bergantung pada satu scan yang bisa noisy.",
    example: "measuredVx=5, directionalVx=3. vx=0.6*5+0.4*3=4.2.",
    strategy: "Heuristic smoothing. Ini meningkatkan kualitas state sebelum dipakai pada pencarian aim."
  },
  {
    title: "20. Linear Prediction",
    code: "SiKicaw.LinearPredict",
    math: "px = enemyX + vx * travelTime; py = enemyY + vy * travelTime",
    symbols: "px,py = posisi prediksi; vx,vy = velocity estimasi; travelTime dihitung ulang beberapa iterasi.",
    purpose: "Dipakai saat musuh relatif bergerak lurus atau turn rate kecil.",
    example: "enemy (300,250), vx=4, vy=-1, time=20. px=380, py=230.",
    strategy: "Iterative refinement: estimasi waktu tempuh diperbarui karena posisi prediksi mengubah jarak peluru."
  },
  {
    title: "21. Circular Prediction",
    code: "SiKicaw.CircularPredict",
    math: "px += speed*cos(heading); py += speed*sin(heading); heading += turnRate",
    symbols: "heading = arah gerak musuh; turnRate = perubahan heading per tick; speed = kecepatan musuh.",
    purpose: "Memproyeksikan musuh yang berbelok, bukan hanya bergerak lurus.",
    example: "speed=6, heading=0, turnRate=5 derajat. Setelah tick pertama x bertambah 6; heading berikutnya 5 derajat.",
    strategy: "Brute force simulatif terbatas. Bot mensimulasikan beberapa tick, lalu berhenti saat travel time cukup konvergen."
  },
  {
    title: "22. Damage Peluru",
    code: "SiKicaw.DoDuelTargeting, DoWarTargeting",
    math: "damage = 4*power + (power > 1 ? 2*(power - 1) : 0)",
    symbols: "power = kekuatan tembakan; bonus damage berlaku saat power lebih dari 1.",
    purpose: "Membandingkan potensi hasil tembakan untuk beberapa power.",
    example: "power=2.5: damage=10 + 2*1.5 = 13.",
    strategy: "Bagian dari objective function: damage tinggi diimbangi hit chance dan energy penalty."
  },
  {
    title: "23. Estimate Hit Chance",
    code: "SiKicaw.EstimateHitChance",
    math: "hitChance = clamp(dFactor * aFactor * sFactor, 0.05, 0.97)",
    symbols: "dFactor=clamp(1.2-distance/620,0.15,1); aFactor=clamp(1-gunOffset/42,0.08,1); sFactor=clamp(1-abs(speed)/11,0.25,1).",
    purpose: "Mengestimasi peluang mengenai target dari jarak, offset gun, dan kecepatan musuh.",
    example: "distance=310 -> dFactor=0.70; offset=8 -> aFactor=0.81; speed=4 -> sFactor=0.64; hitChance=0.36.",
    strategy: "Heuristic probability model untuk greedy fire-power optimization."
  },
  {
    title: "24. Fire Power Score SiKicaw",
    code: "SiKicaw.DoDuelTargeting, DoWarTargeting",
    math: "score = damage * hitChance - energyPenalty; warScore += power * 0.8",
    symbols: "energyPenalty duel = power*(Energy<28 ? 1.6 : 1.1); war = power*(Energy<28 ? 1.3 : 0.9).",
    purpose: "Memilih power tembakan yang paling menguntungkan secara damage harapan dan hemat energi.",
    example: "damage=13, hitChance=0.36, penalty=2.75. score=13*0.36-2.75=1.93.",
    strategy: "Expected utility. Mode war diberi bonus agresif sehingga power besar lebih sering dipilih."
  },
  {
    title: "25. Max Escape Angle",
    code: "SiKicaw.MaxEscapeAngle",
    math: "MEA = asin(min(1, 8 / bulletSpeed)) * 180 / pi",
    symbols: "8 = kecepatan maksimum bot; bulletSpeed = kecepatan peluru.",
    purpose: "Menghitung batas sudut maksimum target bisa menghindar relatif terhadap wave peluru.",
    example: "power=2 -> bulletSpeed=14. MEA=asin(8/14)=34.85 derajat.",
    strategy: "Membatasi ruang prediksi guess factor agar aim tetap realistis."
  },
  {
    title: "26. Guess Factor dari Bin",
    code: "SiKicaw.GfPredict",
    math: "gf = (bin - (GfBins-1)/2) / ((GfBins-1)/2); offsetAngle = gf * MEA",
    symbols: "GfBins=47; bin tengah berarti gf=0; bin kiri/kanan berarti target cenderung menghindar ke arah tertentu.",
    purpose: "Mengubah statistik historis target menjadi sudut aim.",
    example: "bin=35, GfBins=47. gf=(35-23)/23=0.522. Jika MEA=34.85, offset=18.19 derajat.",
    strategy: "Learning-based heuristic. Data masa lalu menjadi prioritas target masa depan."
  },
  {
    title: "27. Lateral Velocity untuk Arah Guess Factor",
    code: "SiKicaw.CreateGfWave",
    math: "lateralVelocity = enemySpeed * sin(enemyDirection - absBearingToEnemy)",
    symbols: "enemyDirection = arah gerak musuh; absBearingToEnemy = arah dari bot ke musuh.",
    purpose: "Menentukan apakah musuh bergerak lateral ke sisi positif atau negatif relatif terhadap bot.",
    example: "speed=6, beda sudut=30 derajat. lateralVelocity=6*0.5=3, direction positif.",
    strategy: "Mengurangi ambiguitas state: pola menghindar kiri dan kanan dipisahkan."
  },
  {
    title: "28. Update Index Guess Factor",
    code: "SiKicaw.UpdateGfWaves",
    math: "gf = clamp(offset / MEA, -1, 1) * direction; index = round((gf + 1) * (GfBins - 1) / 2)",
    symbols: "offset = bearing aktual target saat wave sampai dikurangi bearing awal wave.",
    purpose: "Saat wave mencapai target, bot belajar bin mana yang sesuai dengan posisi aktual target.",
    example: "gf=0.5, GfBins=47. index=round(1.5*46/2)=35.",
    strategy: "Online learning. Update bin adalah feedback loop dari hasil observasi."
  },
  {
    title: "29. Wave Radius dan Surf Tick",
    code: "SiKicaw.DoWarMovement, DoDuelMovement, WaveDanger",
    math: "radius = waveSpeed * (TurnNumber - FireTurn); ticks = (distToWaveSource - radius) / waveSpeed",
    symbols: "FireTurn = turn saat musuh diperkirakan menembak; waveSpeed = speed peluru musuh.",
    purpose: "Memilih wave yang akan segera mencapai bot dan menilai posisi mana yang berbahaya.",
    example: "waveSpeed=14, selisih turn=20 -> radius=280. Jika jarak sumber wave 350, ticks=(350-280)/14=5 tick.",
    strategy: "Forecasting ancaman. Candidate movement dipilih berdasarkan bahaya beberapa tick ke depan."
  },
  {
    title: "30. Wave Danger",
    code: "SiKicaw.WaveDanger",
    math: "danger += exp(-(spread^2)/2500) * proximity^2",
    symbols: "spread = selisih angle posisi kandidat dengan bearing wave; proximity = 1 - max(0,diff)/(waveSpeed*16).",
    purpose: "Memberi skor bahaya lebih tinggi pada posisi yang dekat dengan jalur tembakan musuh dan dekat dengan radius wave saat ini.",
    example: "spread=20, diff kecil sehingga proximity=0.8. danger=exp(-400/2500)*0.64=0.545.",
    strategy: "Cost function probabilistik untuk wave surfing."
  },
  {
    title: "31. Anti-Gravity Angle",
    code: "SiKicaw.CalcAntiGravityAngle",
    math: "sumX += cos(fleeAngle) * (1/(d+1)); sumY += sin(fleeAngle) * (1/(d+1)); angle=atan2(sumY,sumX)",
    symbols: "fleeAngle = arah menjauh dari musuh; d = jarak ke musuh.",
    purpose: "Menghasilkan arah kabur gabungan dari beberapa musuh, dengan musuh dekat memberi pengaruh lebih besar.",
    example: "Musuh dekat d=99 memberi bobot 0.01, musuh jauh d=399 memberi bobot 0.0025. Musuh dekat empat kali lebih dominan.",
    strategy: "Heuristic vector field. Ini bukan BFS, tetapi mirip potential field dalam route planning."
  },
  {
    title: "32. Enemy Threat Risk",
    code: "SiKicaw.CalcWarRisk, CalcDuelRisk",
    math: "threat = 1/(dist^2); risk += threat * energyFactor * rushMultiplier * scale",
    symbols: "energyFactor war=0.5+enemyEnergy/120; duel=0.5+enemyEnergy/150; rushMultiplier=1.8 jika musuh mengarah dan cepat.",
    purpose: "Menaikkan risiko kandidat yang dekat dengan musuh kuat atau musuh yang sedang rush.",
    example: "dist=100, energy=60 war -> energyFactor=1.0, rush=1.8, scale=140000. risk=0.0001*1*1.8*140000=25.2.",
    strategy: "Heuristic cost. Kandidat dengan risiko tinggi akan kalah pada argmin risk."
  },
  {
    title: "33. Contact Risk",
    code: "SiKicaw.ContactRisk",
    math: "distance < 85 -> 12000; <120 -> 3000; <170 -> 700; lainnya 0",
    symbols: "distance = jarak kandidat ke musuh.",
    purpose: "Memberi penalti diskrit agar bot tidak memilih posisi terlalu dekat dan rawan tabrakan.",
    example: "Jika jarak kandidat ke musuh 110, contact risk = 3000.",
    strategy: "Hard penalty. Ini mirip constraint pada branch and bound: state berbahaya dibuat sangat mahal."
  },
  {
    title: "34. Wall dan Corner Penalty",
    code: "SiKicaw.CalcWarRisk, CalcDuelRisk",
    math: "jika wDist < WallMargin: risk += (WallMargin - wDist)*9; jika cDist < 180: risk += (180-cDist)*4.5",
    symbols: "wDist = jarak ke dinding terdekat; cDist = jarak ke sudut arena terdekat.",
    purpose: "Mencegah bot terjebak di dinding atau sudut yang membatasi ruang gerak.",
    example: "WallMargin=62, wDist=40 -> penalty=(62-40)*9=198. cDist=150 -> penalty=30*4.5=135.",
    strategy: "Cost function untuk route planning lokal."
  },
  {
    title: "35. Perpendicular Movement Reward",
    code: "SiKicaw.CalcWarRisk, CalcDuelRisk",
    math: "risk -= sin(perp*pi/180) * 100",
    symbols: "perp = beda sudut antara arah kandidat dan arah menuju musuh/target.",
    purpose: "Memberi reward pada gerakan perpendicular, karena gerak menyamping lebih sulit ditembak daripada maju-mundur lurus.",
    example: "perp=90 derajat: sin(90)=1, risk turun 100. perp=0: reward 0.",
    strategy: "Heuristic evasion. Bot memilih gerak dengan expected hit chance musuh lebih rendah."
  },
  {
    title: "36. Preferred Duel Distance Reward",
    code: "SiKicaw.CalcDuelRisk",
    math: "risk -= max(0, 1 - abs(targetDist - PreferredDuelDist)/250) * 20",
    symbols: "PreferredDuelDist=300; targetDist = jarak kandidat ke target.",
    purpose: "Memberi reward saat posisi kandidat dekat dengan jarak duel ideal.",
    example: "targetDist=320. reward=max(0,1-20/250)*20=18.4, risk turun 18.4.",
    strategy: "Local optimization: menjaga jarak tempur optimal sambil tetap menghindar."
  },
  {
    title: "37. Enemy Angle Span",
    code: "SiKicaw.EnemyAngleSpan",
    math: "span = 360 - maxGapBetweenSortedEnemyAngles",
    symbols: "angles = daftar bearing dari kandidat ke semua musuh fresh; maxGap = celah sudut terbesar.",
    purpose: "Mengukur seberapa banyak arah kandidat dikepung musuh. Span besar berarti musuh tersebar mengelilingi bot.",
    example: "Angles 20,80,200. Gap terbesar 180, sehingga span=180. Jika musuh mengitari penuh, span makin besar.",
    strategy: "Heuristic untuk situasi war: posisi yang dikepung lebih mahal."
  },
  {
    title: "38. Wall Smoothing",
    code: "SiKicaw.WallSmooth",
    math: "ulang sampai 25 kali: proyeksi 130 px; jika keluar margin, angle += 5 atau -5",
    symbols: "WallMargin=62; angle = kandidat arah gerak; moveDir menentukan arah koreksi.",
    purpose: "Mencari sudut alternatif yang tetap dekat arah awal tetapi tidak menabrak dinding.",
    example: "Angle awal 0 membuat x proyeksi keluar. Iterasi menjadi 5,10,15 sampai titik proyeksi masuk margin.",
    strategy: "Backtracking ringan/repair heuristic: kandidat tidak langsung dibuang, tetapi diperbaiki terbatas."
  },
  {
    title: "39. War Risk Total",
    code: "SiKicaw.CalcWarRisk",
    math: "risk = 180*WaveDanger + enemyThreat + contactRisk + crowdRisk + wallPenalty + cornerPenalty + spanPenalty - rewards",
    symbols: "crowdRisk=160000/(distToCrowd^2+1); spanPenalty=enemyAngleSpan*0.4; rewards termasuk jarak dari crowd dan target lemah.",
    purpose: "Menilai kandidat posisi pada mode war ketika ancaman datang dari banyak musuh.",
    example: "Wave=0.5 -> 90, enemyThreat=60, wall=50, reward=70. Total sekitar 130.",
    strategy: "Argmin risk. Ini analog cost minimization seperti Uniform Cost Search pada ruang kandidat lokal."
  },
  {
    title: "40. Duel Risk Total",
    code: "SiKicaw.CalcDuelRisk",
    math: "risk = enemyThreat + contactRisk + wallPenalty + cornerPenalty + 35*WaveDanger + distancePenalty - perpendicularReward - preferredDistanceReward",
    symbols: "distancePenalty naik jika target terlalu dekat (<140) atau terlalu jauh (>500).",
    purpose: "Menilai kandidat posisi duel dengan fokus menjaga jarak, menghindari wave, dan bergerak menyamping.",
    example: "enemyThreat=30, wall=0, wave=0.4*35=14, target terlalu dekat=220, reward perpendicular=100. Total=164.",
    strategy: "Heuristic evaluation function untuk movement AI."
  },
  {
    title: "41. Candidate Selection",
    code: "SiAyam.ChooseBestMovementByScore, SiKicaw DoWarMovement/DoDuelMovement",
    math: "best = argmax(score(candidate)) atau best = argmin(risk(candidate))",
    symbols: "candidate = posisi hasil proyeksi; score semakin besar semakin baik; risk semakin kecil semakin baik.",
    purpose: "Mengubah banyak kandidat menjadi satu aksi gerak.",
    example: "Skor SiAyam [1010,1070,990,1035] memilih kandidat kedua. Risk SiKicaw [80,55,120] memilih kandidat kedua.",
    strategy: "Greedy Best First pada kandidat lokal. Tidak menjamin optimum global, tetapi cepat untuk real-time battle."
  }
];

function initUI() {
  const sidebar = $("#sidebar");
  $("#navToggle").addEventListener("click", () => sidebar.classList.toggle("open"));
  $$("nav a").forEach((link) => link.addEventListener("click", () => sidebar.classList.remove("open")));

  $("#themeToggle").addEventListener("click", () => {
    document.body.classList.toggle("light");
    $("#themeToggle").textContent = document.body.classList.contains("light") ? "Light mode" : "Dark mode";
  });

  window.addEventListener("scroll", () => {
    const max = document.documentElement.scrollHeight - innerHeight;
    $("#progress").style.width = `${Math.max(0, scrollY / max) * 100}%`;
  });

  $("#searchInput").addEventListener("input", (event) => {
    const term = event.target.value.trim().toLowerCase();
    $$(".bot-section, #rumus, #algoritma, #kompleksitas, #perbandingan").forEach((section) => {
      const text = `${section.textContent} ${section.dataset.search || ""}`.toLowerCase();
      section.classList.toggle("hidden-by-search", term && !text.includes(term));
    });
  });

  $$("[data-code]").forEach((card) => {
    $("[data-copy]", card).addEventListener("click", async (event) => {
      await navigator.clipboard.writeText($("code", card).textContent);
      event.target.textContent = "Copied";
      setTimeout(() => event.target.textContent = "Copy Code", 900);
    });
    $("[data-expand]", card).addEventListener("click", (event) => {
      card.classList.toggle("expanded");
      event.target.textContent = card.classList.contains("expanded") ? "Collapse" : "Expand";
    });
  });

  // Lightweight syntax highlighting keeps the site dependency-free.
  const paintCode = (text) => text
    .replace(/\b(private|public|static|double|var|foreach|if|return|new|null|continue|class|record)\b/g, '<span class="tok-key">$1</span>')
    .replace(/\b(\d+(?:\.\d+)?)\b/g, '<span class="tok-num">$1</span>');
  $$("pre code").forEach((code) => {
    const escaped = code.textContent
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;");
    code.innerHTML = escaped.split("\n").map((line) => {
      const commentAt = line.indexOf("//");
      if (commentAt < 0) return paintCode(line);
      const codePart = line.slice(0, commentAt);
      const comment = line.slice(commentAt);
      return `${paintCode(codePart)}<span class="tok-comment">${comment}</span>`;
    }).join("\n");
  });
}

function renderFormulas() {
  $("#formulaGrid").innerHTML = formulas.map((item, index) => `
    <article class="formula-card" data-formula="${index}">
      <strong>${item.title}</strong>
      <p class="formula-code"><b>Lokasi kode:</b> ${item.code}</p>
      <div class="math">${item.math}</div>
      <p><b>Simbol:</b> ${item.symbols}</p>
      <p><b>Fungsi di bot:</b> ${item.purpose}</p>
      <p><b>Contoh:</b> ${item.example}</p>
      <p><b>Strategi algoritma:</b> ${item.strategy}</p>
      <div class="formula-control">
        <input type="range" min="1" max="100" value="${35 + (index % 5) * 9}" aria-label="Ubah parameter visual ${item.title}">
        <output></output>
        <div class="formula-bar"><span></span></div>
      </div>
    </article>
  `).join("");

  // Each formula card exposes a tiny parameter explorer. The value is a
  // normalized visual proxy so students can see how cost/score changes.
  $$(".formula-card").forEach((card) => {
    const input = $("input", card);
    const output = $("output", card);
    const bar = $(".formula-bar span", card);
    const update = () => {
      const value = Number(input.value);
      const normalized = Math.round(Math.sqrt(value / 100) * 100);
      output.value = `${normalized}%`;
      bar.style.width = `${normalized}%`;
    };
    input.addEventListener("input", update);
    update();
  });
}

function typeSubtitle() {
  const el = $("#typingText");
  const text = el.textContent;
  el.textContent = "";
  let i = 0;
  const tick = () => {
    el.textContent = text.slice(0, i++);
    if (i <= text.length) requestAnimationFrame(() => setTimeout(tick, 18));
  };
  tick();
}

function canvasSetup(canvas) {
  const ctx = canvas.getContext("2d");
  const scale = devicePixelRatio || 1;
  const cssWidth = canvas.width;
  const cssHeight = canvas.height;
  canvas.width = cssWidth * scale;
  canvas.height = cssHeight * scale;
  canvas.style.width = `${cssWidth}px`;
  canvas.style.height = `${cssHeight}px`;
  ctx.scale(scale, scale);
  return ctx;
}

function drawHeroRadar() {
  const canvas = $("#heroRadar");
  const ctx = canvasSetup(canvas);
  let angle = 0;
  const palette = {
    grid: "rgba(39,111,134,.24)",
    sweep: "rgba(39,111,134,.18)",
    bot: "#1f2933",
    a: "#8b2f3c",
    b: "#a76528",
    c: "#276f86"
  };
  function frame() {
    const w = 420, h = 420, cx = w / 2, cy = h / 2;
    ctx.clearRect(0, 0, w, h);
    ctx.strokeStyle = palette.grid;
    ctx.lineWidth = 1;
    for (let r = 54; r <= 190; r += 46) {
      ctx.beginPath(); ctx.arc(cx, cy, r, 0, Math.PI * 2); ctx.stroke();
    }
    for (let a = 0; a < Math.PI * 2; a += Math.PI / 6) {
      ctx.beginPath(); ctx.moveTo(cx, cy); ctx.lineTo(cx + Math.cos(a) * 190, cy + Math.sin(a) * 190); ctx.stroke();
    }
    const grad = ctx.createRadialGradient(cx, cy, 0, cx, cy, 190);
    grad.addColorStop(0, palette.sweep);
    grad.addColorStop(1, "rgba(39,111,134,0)");
    ctx.fillStyle = grad;
    ctx.beginPath(); ctx.moveTo(cx, cy); ctx.arc(cx, cy, 190, angle, angle + 0.42); ctx.closePath(); ctx.fill();
    [[palette.a, 305, 170], [palette.b, 154, 292], [palette.c, 260, 286]].forEach(([c, x, y]) => {
      ctx.fillStyle = c; ctx.beginPath(); ctx.arc(x, y, 6, 0, Math.PI * 2); ctx.fill();
    });
    ctx.fillStyle = palette.bot; ctx.fillRect(cx - 8, cy - 8, 16, 16);
    angle += 0.018;
    requestAnimationFrame(frame);
  }
  frame();
}

function drawParticles() {
  const canvas = $("#particles");
  const ctx = canvas.getContext("2d");
  let points = [];
  function resize() {
    canvas.width = innerWidth * devicePixelRatio;
    canvas.height = innerHeight * devicePixelRatio;
    canvas.style.width = `${innerWidth}px`;
    canvas.style.height = `${innerHeight}px`;
    ctx.setTransform(devicePixelRatio, 0, 0, devicePixelRatio, 0, 0);
    points = Array.from({ length: Math.min(90, Math.floor(innerWidth / 18)) }, () => ({
      x: Math.random() * innerWidth,
      y: Math.random() * innerHeight,
      vx: (Math.random() - 0.5) * 0.35,
      vy: (Math.random() - 0.5) * 0.35
    }));
  }
  addEventListener("resize", resize);
  resize();
  function frame() {
    ctx.clearRect(0, 0, innerWidth, innerHeight);
    ctx.fillStyle = "rgba(39,111,134,.18)";
    points.forEach((p) => {
      p.x = (p.x + p.vx + innerWidth) % innerWidth;
      p.y = (p.y + p.vy + innerHeight) % innerHeight;
      ctx.fillRect(p.x, p.y, 2, 2);
    });
    requestAnimationFrame(frame);
  }
  frame();
}

function battleSim() {
  const canvas = $("#battleCanvas");
  const ctx = canvasSetup(canvas);
  let t = 0;
  $("#resetBattle").addEventListener("click", () => t = 0);
  function frame() {
    t += 0.025;
    ctx.clearRect(0, 0, 640, 420);
    ctx.strokeStyle = "rgba(39,111,134,.12)";
    for (let x = 0; x < 640; x += 40) { ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, 420); ctx.stroke(); }
    for (let y = 0; y < 420; y += 40) { ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(640, y); ctx.stroke(); }
    const bot = { x: 320 + Math.cos(t * 1.2) * 80, y: 220 + Math.sin(t * 1.5) * 50 };
    const enemy = { x: 150 + Math.cos(t * 0.7) * 90, y: 150 + Math.sin(t * 0.9) * 65 };
    const enemy2 = { x: 470 + Math.sin(t * 0.6) * 70, y: 240 + Math.cos(t * 0.8) * 80 };
    const radar = t * 4;
    ctx.fillStyle = "#1f2933"; ctx.fillRect(bot.x - 10, bot.y - 10, 20, 20);
    ctx.strokeStyle = "rgba(39,111,134,.45)";
    ctx.beginPath(); ctx.moveTo(bot.x, bot.y); ctx.lineTo(bot.x + Math.cos(radar) * 130, bot.y + Math.sin(radar) * 130); ctx.stroke();
    [enemy, enemy2].forEach((e, i) => {
      ctx.fillStyle = i ? "#a76528" : "#8b2f3c";
      ctx.beginPath(); ctx.arc(e.x, e.y, 11, 0, Math.PI * 2); ctx.fill();
      ctx.strokeStyle = "rgba(139,47,60,.18)";
      ctx.beginPath(); ctx.arc(e.x, e.y, 45 + ((t * 35) % 90), 0, Math.PI * 2); ctx.stroke();
    });
    const aim = Math.atan2(enemy.y - bot.y, enemy.x - bot.x);
    ctx.strokeStyle = "#a76528"; ctx.beginPath(); ctx.moveTo(bot.x, bot.y); ctx.lineTo(enemy.x, enemy.y); ctx.stroke();
    const bulletPhase = (t * 1.8) % 1;
    ctx.fillStyle = "#a76528";
    ctx.beginPath();
    ctx.arc(bot.x + Math.cos(aim) * bulletPhase * 210, bot.y + Math.sin(aim) * bulletPhase * 210, 5, 0, Math.PI * 2);
    ctx.fill();
    requestAnimationFrame(frame);
  }
  frame();
}

function pathSim() {
  const canvas = $("#pathCanvas");
  const ctx = canvasSetup(canvas);
  const cols = 16, rows = 10, cell = 38, ox = 16, oy = 20;
  const walls = new Set(["4,1","4,2","4,3","4,4","8,4","9,4","10,4","11,4","11,5","11,6","6,7","7,7","8,7"]);
  const start = [1, 1], goal = [14, 8];
  let algo = "bfs", step = 0, order = [];
  function key(x, y) { return `${x},${y}`; }
  function h(x, y) { return Math.abs(goal[0] - x) + Math.abs(goal[1] - y); }
  function compute() {
    const open = [{ p: start, cost: 0 }], seen = new Set([key(...start)]);
    const result = [];
    while (open.length && result.length < 90) {
      if (algo === "dfs") open.sort((a, b) => b.cost - a.cost);
      if (algo === "astar") open.sort((a, b) => (a.cost + h(...a.p)) - (b.cost + h(...b.p)));
      if (algo === "greedy") open.sort((a, b) => h(...a.p) - h(...b.p));
      const cur = algo === "dfs" ? open.pop() : open.shift();
      const [x, y] = cur.p;
      result.push(cur.p);
      if (x === goal[0] && y === goal[1]) break;
      [[1,0],[-1,0],[0,1],[0,-1]].forEach(([dx, dy]) => {
        const nx = x + dx, ny = y + dy, k = key(nx, ny);
        if (nx < 0 || ny < 0 || nx >= cols || ny >= rows || walls.has(k) || seen.has(k)) return;
        seen.add(k); open.push({ p: [nx, ny], cost: cur.cost + 1 });
      });
    }
    order = result; step = 0;
  }
  $$(".segmented button").forEach((button) => button.addEventListener("click", () => {
    $$(".segmented button").forEach((b) => b.classList.remove("active"));
    button.classList.add("active");
    algo = button.dataset.algo;
    compute();
  }));
  compute();
  setInterval(() => { step = (step + 1) % Math.max(order.length, 1); }, 160);
  function frame() {
    ctx.clearRect(0, 0, 640, 420);
    for (let y = 0; y < rows; y++) for (let x = 0; x < cols; x++) {
      const k = key(x, y);
      ctx.fillStyle = walls.has(k) ? "rgba(139,47,60,.28)" : "rgba(39,111,134,.06)";
      ctx.fillRect(ox + x * cell, oy + y * cell, cell - 3, cell - 3);
    }
    order.slice(0, step).forEach(([x, y], i) => {
      ctx.fillStyle = `rgba(39,111,134,${0.14 + i / Math.max(order.length, 1) * 0.48})`;
      ctx.fillRect(ox + x * cell, oy + y * cell, cell - 3, cell - 3);
    });
    ctx.fillStyle = "#1f2933"; ctx.fillRect(ox + start[0] * cell, oy + start[1] * cell, cell - 3, cell - 3);
    ctx.fillStyle = "#a76528"; ctx.fillRect(ox + goal[0] * cell, oy + goal[1] * cell, cell - 3, cell - 3);
    requestAnimationFrame(frame);
  }
  frame();
}

document.addEventListener("DOMContentLoaded", () => {
  initUI();
  renderFormulas();
  typeSubtitle();
  drawParticles();
  drawHeroRadar();
  battleSim();
  pathSim();
});
