using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Satu musim: warna global shader pohon, intruder musim ini, dan pengali pertumbuhan.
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

        [Header("Global shader pohon (TreeGlobals.Apply)")]
        public Color seasonTint = Color.white;
        public Color shadowTint = new Color(0.45f, 0.42f, 0.6f, 1f);
        public Color rimColor = new Color(0.25f, 0.2f, 0.15f, 1f);
        public Color hazeColor = new Color(0.75f, 0.82f, 0.9f, 1f);
        public float hazeStart = 25f, hazeEnd = 80f, hazeStrength = 0.6f;
        public float windAmplitude = 0.05f, windSpeed = 1.5f;

        /// Placeholder 4 musim sesuai GDD 7.4: Plain & Autumn = Pembakar, Spring & Winter = Penebang.
        public static SeasonProfile[] CreateDefaults()
        {
            var arsonist = IntruderDefinition.CreateDefault(IntruderKind.Arsonist, "Pembakar", new Color(0.95f, 0.4f, 0.1f));
            var chopper = IntruderDefinition.CreateDefault(IntruderKind.Chopper, "Penebang", new Color(0.5f, 0.35f, 0.2f));

            SeasonProfile Make(string n, Color tint, Color haze, IntruderDefinition who, float growth)
            {
                var p = CreateInstance<SeasonProfile>();
                p.name = n; p.displayName = n; p.seasonTint = tint; p.hazeColor = haze;
                p.intruder = who; p.growthMultiplier = growth;
                return p;
            }

            return new[]
            {
                Make("Plain",  Color.white,                 new Color(0.75f, 0.82f, 0.90f), arsonist, 1f),
                Make("Spring", new Color(0.85f, 1f, 0.8f),  new Color(0.80f, 0.92f, 0.85f), chopper,  1f),
                Make("Autumn", new Color(1f, 0.65f, 0.3f),  new Color(0.90f, 0.75f, 0.60f), arsonist, 1f),
                Make("Winter", new Color(0.85f, 0.92f, 1f), new Color(0.85f, 0.90f, 0.97f), chopper,  0.82f),
            };
        }
    }
}
