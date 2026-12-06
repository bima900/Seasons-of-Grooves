using UnityEngine;

namespace SeasonsOfGrooves
{
    public enum PrecipitationType { None, Rain, Snow }

    /// Satu musim: warna global shader pohon, intruder, pertumbuhan, cuaca, dan tutupan daun.
    /// Jumlah musim bebas (urutan array di SeasonManager = urutan siklus).
    [CreateAssetMenu(menuName = "Seasons of Grooves/Season Profile", fileName = "Season")]
    public class SeasonProfile : ScriptableObject
    {
        public string displayName = "Season";
        [Tooltip("0 = pakai GameConfig.SeasonLengthSeconds (hari x detik per hari). " +
                 "Catatan: umur pohon selalu dihitung dari GameConfig, bukan dari nilai ini.")]
        [Min(0f)] public float durationSeconds = 0f;

        [Header("Mekanik")]
        [Tooltip("1 = normal. Salju: 0.82 (lebih lambat 18%).")]
        [Range(0.3f, 1.5f)] public float growthMultiplier = 1f;
        [Tooltip("Intruder yang muncul selama musim ini (Pembakar atau Penebang).")]
        public IntruderDefinition intruder;

        [Header("Cuaca (presipitasi)")]
        [Tooltip("None = tidak pernah hujan/salju. Hanya musim yang memang basah yang diberi Rain.")]
        public PrecipitationType precipitation = PrecipitationType.None;
        [Tooltip("Porsi waktu musim yang diisi presipitasi (0-1). Musim benar-benar basah: 0.3-0.5.")]
        [Range(0f, 1f)] public float precipitationChance = 0f;
        [Tooltip("Durasi satu episode hujan/salju (detik game): min, max.")]
        public Vector2 episodeSeconds = new Vector2(60f, 150f);
        [Tooltip("Pengali pertumbuhan SAAT HUJAN. Salju selalu tanpa efek.")]
        [Min(1f)] public float rainGrowthMultiplier = 1f;

        [Header("Daun")]
        [Tooltip("Tutupan daun di AKHIR musim (1 = lebat, 0 = gundul). Awal musim = akhir musim sebelumnya. " +
                 "Turun = daun memudar lewat alpha cutoff 0.5 -> 1 (gugur); naik = daun muncul lewat alpha cutoff 1 -> 0.5 (tumbuh). " +
                 "Disarankan 0 untuk gundul penuh (tidak ada lompatan visual antar arah).")]
        [Range(0f, 1f)] public float leafCoverEnd = 1f;

        [Header("Global shader pohon (TreeGlobals.Apply)")]
        public Color seasonTint = Color.white;
        public Color shadowTint = new Color(0.45f, 0.42f, 0.6f, 1f);
        public Color rimColor = new Color(0.25f, 0.2f, 0.15f, 1f);
        public Color hazeColor = new Color(0.75f, 0.82f, 0.9f, 1f);
        public float hazeStart = 25f, hazeEnd = 80f, hazeStrength = 0.6f;
        public float windAmplitude = 0.05f, windSpeed = 1.5f;

        [Header("Palet vegetasi (dikalikan di atas warna material dan seasonTint)")]
        public FoliagePalette foliage = new FoliagePalette();

        /// Placeholder 4 musim. Plain = kering (tanpa hujan), Spring & Autumn = basah, Winter = salju.
        public static SeasonProfile[] CreateDefaults()
        {
            var arsonist = IntruderDefinition.CreateDefault(IntruderKind.Arsonist, "Pembakar", new Color(0.95f, 0.4f, 0.1f));
            var chopper = IntruderDefinition.CreateDefault(IntruderKind.Chopper, "Penebang", new Color(0.5f, 0.35f, 0.2f));

            SeasonProfile Make(string n, Color tint, Color haze, IntruderDefinition who, float growth,
                               PrecipitationType pt, float chance, float rainGrowth, float leafEnd)
            {
                var p = CreateInstance<SeasonProfile>();
                p.name = n; p.displayName = n; p.seasonTint = tint; p.hazeColor = haze;
                p.intruder = who; p.growthMultiplier = growth;
                p.precipitation = pt; p.precipitationChance = chance; p.rainGrowthMultiplier = rainGrowth;
                p.leafCoverEnd = leafEnd;
                return p;
            }

            return new[]
            {
                Make("Plain",  Color.white,                 new Color(0.75f, 0.82f, 0.90f), arsonist, 1f,    PrecipitationType.None, 0f,    1f,   1f),
                Make("Spring", new Color(0.85f, 1f, 0.8f),  new Color(0.80f, 0.92f, 0.85f), chopper,  1f,    PrecipitationType.Rain, 0.40f, 1.5f, 1f),
                Make("Autumn", new Color(1f, 0.65f, 0.3f),  new Color(0.90f, 0.75f, 0.60f), arsonist, 1f,    PrecipitationType.Rain, 0.30f, 1.3f, 0f),
                Make("Winter", new Color(0.85f, 0.92f, 1f), new Color(0.85f, 0.90f, 0.97f), chopper,  0.82f, PrecipitationType.Snow, 0.35f, 1f,   0f),
            };
        }
    }
}
