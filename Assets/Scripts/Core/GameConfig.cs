using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Semua angka tuning di satu tempat. Buat via: Create > Seasons of Grooves > Game Config.
    /// Kalau tidak ada asset, GameBootstrap memakai nilai default di bawah.
    [CreateAssetMenu(menuName = "Seasons of Grooves/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        [Header("Grid hexagonal")]
        [Min(1)] public int gridRadius = 6;
        [Tooltip("Circumradius petak (pusat -> sudut) dalam meter. Lebar petak = tileSize * 1.73.")]
        [Min(0.5f)] public float tileSize = 3f;
        [Range(0f, 0.4f)] public float tileGap = 0.06f;
        [Tooltip("Petak dalam radius ini dari pusat dimulai sudah bersih. 0 = hanya petak tengah.")]
        [Min(0)] public int startClearRadius = 0;

        [Header("Integrasi Unity Terrain")]
        [Tooltip("Ratakan terrain di bawah tiap hex.")]
        public bool flattenTerrain = true;
        [Tooltip("Lebar zona landai di dalam tepi hex (0 = tebing tegas).")]
        [Range(0f, 0.6f)] public float edgeBlend = 0.25f;
        [Tooltip("Klon TerrainData saat Play supaya asset terrain asli tidak ter-edit.")]
        public bool cloneTerrainData = true;
        [Tooltip("Tinggi dunia minimum pusat petak saat terrain diratakan. SampleScene punya bidang air di y=3, " +
                 "jadi 3.5 menjaga grid tetap di atas air. Turunkan/naikkan sesuai terrain-mu.")]
        public float minTileHeight = 3.5f;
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

        [Header("Musim")]
        [Min(1f)] public float seasonDuration = 60f;
        [Min(0f)] public float seasonBlendSeconds = 3f;
        [Tooltip("Pohon gugur setelah melewati sekian musim (termasuk musim saat ditanam).")]
        [Min(1)] public int seasonsToLive = 4;

        [Header("Pohon")]
        [Min(1f)] public float growthSecondsPerStage = 15f;   // stage 0 -> 3
        [Min(1f)] public float treeMaxHp = 100f;

        [Header("Api")]
        public float burnDamagePerSecond = 8f;
        [Min(0.1f)] public float fireSpreadInterval = 2f;
        [Range(0f, 1f)] public float fireSpreadChance = 0.2f;

        [Header("Penanam")]
        public float planterMoveSpeed = 7f;
        public float workReach = 1.4f;
        public float clearSeconds = 1.2f, plantSeconds = 0.8f, waterSeconds = 1f, shooSeconds = 0.4f;
        public float shooRadius = 3.5f;

        [Header("Intruder")]
        public int waveBaseCount = 2;
        [Tooltip("Tambahan jumlah per siklus 4 musim yang sudah lewat.")]
        public int waveGrowthPerYear = 1;
        public int waveMaxCount = 8;
        [Tooltip("Jarak spawn di luar tepi grid (meter).")]
        public float spawnMargin = 6f;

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
