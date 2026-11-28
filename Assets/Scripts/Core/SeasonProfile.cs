using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Satu musim: warna global shader pohon + kumpulan intruder yang datang saat musim ini DIMULAI.
    /// Jumlah musim bebas (urutan array di SeasonManager = urutan siklus).
    [CreateAssetMenu(menuName = "Seasons of Grooves/Season Profile", fileName = "Season")]
    public class SeasonProfile : ScriptableObject
    {
        public string displayName = "Season";
        [Tooltip("0 = pakai GameConfig.seasonDuration.")]
        [Min(0f)] public float durationSeconds = 0f;

        [Header("Global shader pohon (TreeGlobals.Apply)")]
        public Color seasonTint = Color.white;
        public Color shadowTint = new Color(0.45f, 0.42f, 0.6f, 1f);
        public Color rimColor = new Color(0.25f, 0.2f, 0.15f, 1f);
        public Color hazeColor = new Color(0.75f, 0.82f, 0.9f, 1f);
        public float hazeStart = 25f, hazeEnd = 80f, hazeStrength = 0.6f;
        public float windAmplitude = 0.05f, windSpeed = 1.5f;

        [Header("Gelombang intruder saat musim ini mulai")]
        public IntruderDefinition[] intruderPool;
        public int waveBonus = 0;

        /// Placeholder 4 musim, SEMUA bisa diganti dengan asset sendiri.
        public static SeasonProfile[] CreateDefaults()
        {
            var arsonist = IntruderDefinition.CreateDefault(IntruderKind.Arsonist, "Pembakar", new Color(0.9f, 0.3f, 0.1f));
            var gnawer = IntruderDefinition.CreateDefault(IntruderKind.Gnawer, "Penggerogot", new Color(0.5f, 0.35f, 0.2f));

            SeasonProfile Make(string n, Color tint, Color haze, IntruderDefinition[] pool, int bonus)
            {
                var p = CreateInstance<SeasonProfile>();
                p.name = n; p.displayName = n; p.seasonTint = tint; p.hazeColor = haze;
                p.intruderPool = pool; p.waveBonus = bonus;
                return p;
            }

            return new[]
            {
                Make("Plain",  Color.white,                      new Color(0.75f, 0.82f, 0.90f), new[] { gnawer },           0),
                Make("Spring", new Color(0.85f, 1f, 0.8f),       new Color(0.80f, 0.92f, 0.85f), new[] { gnawer, gnawer, arsonist }, 0),
                Make("Autumn", new Color(1f, 0.65f, 0.3f),       new Color(0.90f, 0.75f, 0.60f), new[] { arsonist },          1),
                Make("Winter", new Color(0.85f, 0.92f, 1f),      new Color(0.85f, 0.90f, 0.97f), new[] { gnawer, arsonist }, 0),
            };
        }
    }
}
