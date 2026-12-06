using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Semua angka tuning di satu tempat. Buat via: Create > Seasons of Grooves > Game Config.
    /// Kalau tidak ada asset, GameBootstrap memakai nilai default di bawah.
    /// Semua satuan waktu = DETIK GAME (ikut percepatan 1x/2x lewat GameClock), kecuali dinyatakan "nyata".
    [CreateAssetMenu(menuName = "Seasons of Grooves/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        [Header("Grid hexagonal")]
        [Tooltip("Circumradius petak (pusat -> sudut) dalam meter. Lebar petak = tileSize * 1.73.")]
        [Min(0.5f)] public float tileSize = 3f;
        [Range(0f, 0.4f)] public float tileGap = 0.06f;
        [Tooltip("Petak dalam jarak (hex) ini dari petak tengah dimulai sudah bersih. 0 = hanya petak tengah.")]
        [Min(0)] public int startClearRadius = 0;

        [Header("Grid prosedural")]
        [Tooltip("Radius PEMINDAIAN dari pusat (bukan bentuk akhir). Bentuk akhir mengikuti medan yang lolos syarat.")]
        [Min(1)] public int gridRadius = 14;
        [Tooltip("Batas jumlah petak (diambil yang terdekat ke pusat). 0 = tanpa batas. GDD: 400.")]
        [Min(0)] public int maxTiles = 400;
        [Tooltip("Petak ditolak kalau ada titik dengan kemiringan lebih dari ini (derajat).")]
        [Range(1f, 60f)] public float maxSlopeDegrees = 12f;
        [Tooltip("Petak ditolak kalau selisih tinggi terendah-tertinggi di dalamnya melebihi ini (meter).")]
        [Min(0f)] public float maxHeightVariation = 0.8f;
        [Tooltip("Petak ditolak kalau titik terendahnya di bawah tinggi ini (mis. di bawah air). Hanya berlaku bila ada Terrain.")]
        public float minTileHeight = 3.5f;
        [Tooltip("Layer yang dianggap rintangan (batu, dll). Sebaiknya hanya layer khusus 'Obstacle'. Collider Terrain selalu diabaikan.")]
        public LayerMask obstacleMask = ~0;
        [Tooltip("Radius bola deteksi rintangan, sebagai pecahan tileSize.")]
        [Range(0.2f, 0.7f)] public float obstacleProbeFactor = 0.45f;
        [Tooltip("Pohon yang dicat di Terrain (TreeInstance) juga menghalangi petak.")]
        public bool treesBlockTiles = true;
        [Tooltip("Buang petak yang tidak punya tetangga sama sekali.")]
        public bool removeIsolatedTiles = true;

        [Header("Integrasi Unity Terrain")]
        [Tooltip("Ratakan terrain di bawah petak yang lolos. Default mati: grid prosedural mengikuti medan apa adanya.")]
        public bool flattenTerrain = false;
        [Tooltip("Lebar zona landai di dalam tepi hex (0 = tebing tegas). Hanya bila flattenTerrain aktif.")]
        [Range(0f, 0.6f)] public float edgeBlend = 0.25f;
        [Tooltip("Klon TerrainData saat Play supaya asset terrain asli tidak ter-edit.")]
        public bool cloneTerrainData = true;
        public bool showOverlay = true;
        public float overlayLift = 0.08f;
        [Tooltip("Index Terrain Layer untuk dicat per state. -1 = tidak dicat.")]
        public int layerOvergrown = -1, layerClear = -1, layerPlanted = -1, layerResidue = -1;

        [Header("Warna overlay (placeholder)")]
        public Color colorOvergrown = new Color(0.25f, 0.45f, 0.15f, 0.45f);
        public Color colorClear = new Color(0.78f, 0.65f, 0.42f, 0.30f);
        public Color colorPlanted = new Color(0.3f, 0.75f, 0.3f, 0.12f);
        public Color colorResidue = new Color(0.2f, 0.18f, 0.18f, 0.55f);
        public Color colorBurning = new Color(1f, 0.4f, 0.05f, 0.6f);

        [Header("Waktu (GDD bagian 17)")]
        [Min(1f)] public float secondsPerDay = 240f;            // 4 menit pada 1x
        [Min(1)] public int daysPerSeason = 3;                  // musim = 12 menit pada 1x
        [Tooltip("Pilihan kecepatan game (kelipatan waktu nyata), urut naik. Tombol siklus memutar semuanya; [ dan ] turun/naik satu tingkat.")]
        public float[] speedSteps = { 1f, 2f, 3f, 4f, 8f };
        [Tooltip("Batasi kecepatan saat ada api atau intruder aktif (lihat threatMaxSpeed).")]
        public bool autoSlowOnThreat = true;
        [Tooltip("Kecepatan maksimum saat ada api / intruder aktif bila autoSlowOnThreat menyala. 1 = turun ke 1x, 2 = turun ke 2x.")]
        [Min(0.1f)] public float threatMaxSpeed = 1f;
        [Min(0f)] public float seasonBlendSeconds = 3f;
        [Tooltip("Umur pohon dalam SIKLUS musim, dihitung sejak ditanam (3 siklus x 4 musim = 12 musim).")]
        [Min(1)] public int lifeCycles = 3;
        [Tooltip("Jumlah musim dalam satu siklus (samakan dengan jumlah SeasonProfile).")]
        [Min(1)] public int seasonsPerCycle = 4;

        public float SeasonLengthSeconds => secondsPerDay * daysPerSeason;
        public int SeasonsToLive => lifeCycles * seasonsPerCycle;
        public float TreeLifespanSeconds => SeasonsToLive * SeasonLengthSeconds;

        [Header("Pohon")]
        [Tooltip("Benih -> Tunas -> Muda -> Dewasa. GDD: 2 menit per tahap.")]
        [Min(1f)] public float growthSecondsPerStage = 120f;
        [Min(1f)] public float treeMaxHp = 100f;
        [Tooltip("Pohon digeser ACAK di dalam petak sejauh pecahan tileSize ini (0 = tepat di tengah).")]
        [Range(0f, 0.6f)] public float treeOffsetFactor = 0.25f;
        [Tooltip("Variasi skala visual pohon (+/-).")]
        [Range(0f, 0.4f)] public float treeScaleJitter = 0.1f;
        [Tooltip("Lama animasi muncul saat prefab tahap tumbuh berganti (detik nyata).")]
        public float treePopSeconds = 0.35f;

        [Header("Cuaca & daun (aturan per musim ada di SeasonProfile)")]
        [Tooltip("Kepadatan partikel hujan: partikel per detik per m2 area tampilan.")]
        public float rainDensity = 0.12f;
        public float snowDensity = 0.05f;
        [Tooltip("Detik NYATA untuk fade in/out cuaca (efek pertumbuhan ikut naik/turun mengikuti ini).")]
        [Min(0.1f)] public float weatherFadeSeconds = 3f;
        [Tooltip("Daun gugur per detik per pohon (Tunas ke atas) saat musim menggugurkan daun.")]
        public float leafFallRatePerTree = 0.25f;
        public float leafFallMaxPerSecond = 120f;
        [Tooltip("Rentang tinggi tajuk (meter, pohon dewasa) untuk menentukan dari mana daun jatuh saat daun hilang dari bawah.")]
        public float leafCrownBottom = 1.2f, leafCrownTop = 3.8f;

        [Header("Hujan & api (salju tanpa efek)")]
        [Tooltip("Pengali peluang api menyebar saat hujan penuh (1 = tanpa efek).")]
        [Range(0f, 1f)] public float rainSpreadMultiplier = 0.5f;
        [Tooltip("Pengali efektivitas sapuan brush hujan saat hujan penuh (1 = tanpa efek).")]
        [Min(1f)] public float rainWaterMultiplier = 1.6f;

        [Header("Dekorasi (semak & bunga)")]
        [Tooltip("Dekorasi muncul saat pohon mencapai tahap ini (0 Benih, 1 Tunas, 2 Muda/remaja, 3 Dewasa).")]
        [Range(0, 3)] public int decorFromStage = 2;
        [Min(0)] public int bushMin = 1, bushMax = 2;
        [Min(0)] public int flowerMin = 3, flowerMax = 5;
        [Tooltip("Zona penempatan dalam petak, sebagai pecahan tileSize (dalam = hindari pohon di tengah).")]
        [Range(0.1f, 0.9f)] public float decorInnerFactor = 0.3f, decorOuterFactor = 0.75f;
        [Min(0.1f)] public float decorSpacing = 0.7f;

        [Header("Api (GDD bagian 6)")]
        [Min(0.1f)] public float fireTickSeconds = 1f;
        public float burnDamagePerTick = 5f;
        [Min(1)] public int spreadEveryTicks = 4;
        [Tooltip("Peluang menyulut per tetangga menurut tahap TARGET: Benih, Tunas, Muda, Dewasa.")]
        public float[] spreadChanceByStage = { 0f, 0.13f, 0.24f, 0.37f };
        public float fireMeterMax = 100f;
        [Tooltip("Pengurangan meter api per satu aksi siram.")]
        public float waterPerStroke = 12f;

        [Header("Penanam / roh (waktu NYATA)")]
        public float planterMoveSpeed = 7f;
        public float workReach = 1.4f;
        public float clearSeconds = 1.2f, plantSeconds = 0.8f, waterSeconds = 0.6f;
        [Tooltip("Lama klik-tahan pada intruder sampai kabur (GDD: 2-3 detik).")]
        public float holdSecondsToRepel = 2.5f;
        [Tooltip("Radius klik pada intruder di layar (piksel).")]
        public float holdPickRadiusPx = 70f;
        [Tooltip("Klik / intruder yang lebih jauh dari ini (meter) membuat roh teleport, bukan berjalan.")]
        public bool teleportEnabled = true;
        [Min(1f)] public float teleportDistance = 25f;
        [Tooltip("Jeda minimum antar teleport (detik nyata).")]
        public float teleportCooldownSeconds = 0.4f;

        [Header("Intruder (GDD bagian 7)")]
        [Min(1f)] public float spawnIntervalSeconds = 120f;
        [Tooltip("Spawn butuh pohon dewasa minimal sekian.")]
        public int minMatureToSpawn = 5;
        [Tooltip("Maks aktif = dewasa / nilai ini, dibatasi maxIntruders.")]
        [Min(1)] public int matureTreesPerIntruder = 5;
        public int maxIntruders = 6;
        [Range(0.1f, 1f)] public float densityThreshold = 0.8f;
        [Tooltip("Jeda peringatan sebelum intruder muncul.")]
        public float spawnWarningSeconds = 3f;
        [Tooltip("Jarak spawn di luar tepi grid (meter).")]
        public float spawnMargin = 6f;

        [Header("Save / load")]
        public bool autosaveOnSeasonChange = true;
        [Tooltip("Nama file save manual (F5 simpan, F9 muat) di Application.persistentDataPath.")]
        public string manualSaveName = "save";
        public string autoSaveName = "autosave";

        [Header("Kamera bebas (Cinemachine) - gaya viewport 3D")]
        [Tooltip("Kecepatan terbang (m/detik) pada ketinggian ~15 m; otomatis naik saat kamera lebih tinggi.")]
        public float camPanSpeed = 18f;
        public float camFastMultiplier = 2.5f;
        [Tooltip("Derajat per piksel (melihat sekitar dan orbit).")]
        public float camOrbitSpeed = 0.2f;
        [Tooltip("true = mouse ke DEPAN mengarahkan kamera ke ATAS (mouse ke belakang = ke bawah). Berlaku untuk melihat sekitar dan orbit.")]
        public bool camMouseForwardLooksUp = true;
        [Tooltip("Pecahan perubahan jarak per notch scroll.")]
        public float camZoomSpeed = 0.1f;
        [Tooltip("Batas zoom: jarak kamera ke titik tanah di tengah layar (meter).")]
        public float camMinRadius = 3f, camMaxRadius = 150f;
        public float camStartPitch = 50f;
        [Tooltip("Batas pitch (derajat): x = paling atas (negatif = menengadah), y = paling bawah (menunduk).")]
        public Vector2 camPitchLimits = new Vector2(-60f, 88f);
        [Tooltip("Kamera tidak boleh lebih jauh dari tepi grid sekian meter.")]
        public float camMaxDistanceFromGrid = 150f;
        [Tooltip("Tinggi maksimum kamera di atas terrain (meter).")]
        public float camMaxHeightAboveTerrain = 250f;
        [Tooltip("Kunci & sembunyikan kursor saat tombol Look ditahan (seperti viewport 3D). Esc melepas di Editor.")]
        public bool camLockCursorWhileLooking = true;


        [Header("Kamera: kehalusan & kenyamanan")]
        [Tooltip("Waktu redam (detik). Makin besar makin melayang/lembut.")]
        [Min(0.01f)] public float camSmoothTime = 0.15f;
        [Tooltip("Alt + klik kanan + seret memutar di sekitar titik tanah di bawah kursor (mati = sekitar tengah layar).")]
        public bool camOrbitAroundCursor = true;
        [Tooltip("Scroll zoom mendekat/menjauh ke titik di bawah kursor (mati = ke tengah layar).")]
        public bool camZoomToCursor = true;
        [Tooltip("Tinggi minimum kamera di atas terrain (meter). 0 = matikan dan andalkan CinemachineDeoccluder.")]
        [Min(0f)] public float camMinHeightAboveTerrain = 1.5f;
        [Tooltip("Titik fokus (target Cinemachine / Deoccluder) diangkat sekian meter dari tanah.")]
        public float camFocusHeightOffset = 0.5f;
        [Tooltip("Field of view vertikal (derajat). 0 = pakai bawaan CinemachineCamera.")]
        public float camFieldOfView = 40f;
        [Tooltip("Billboard 2D: 0 = tegak (yaw saja), 1 = menghadap kamera penuh. Naikkan kalau terlihat gepeng dari atas.")]
        [Range(0f, 1f)] public float billboardPitchFollow = 0.6f;

        public int LayerFor(TileState s)
        {
            switch (s)
            {
                case TileState.Overgrown: return layerOvergrown;
                case TileState.Clear: return layerClear;
                case TileState.Planted: return layerPlanted;
                default: return layerResidue;
            }
        }

        public Color ColorFor(TileState s)
        {
            switch (s)
            {
                case TileState.Overgrown: return colorOvergrown;
                case TileState.Clear: return colorClear;
                case TileState.Planted: return colorPlanted;
                default: return colorResidue;
            }
        }
    }
}
