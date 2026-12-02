using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Pemilik jam musim (berdasarkan GameClock). Satu-satunya yang memanggil TreeGlobals.Apply (shader pohon).
    /// Modul lain cukup subscribe ke SeasonChanged. Tidak lagi memicu spawn intruder.
    public class SeasonManager : MonoBehaviour
    {
        public int Index { get; private set; }
        public int TotalSeasonsElapsed { get; private set; }
        public int SeasonCount => seasons.Length;
        public SeasonProfile Current => seasons[Index];
        public float Progress01 { get; private set; }
        public bool Paused { get; set; }

        /// (indexMusimBaru, profil). Dipanggil SETIAP pergantian musim.
        public event System.Action<int, SeasonProfile> SeasonChanged;

        SeasonProfile[] seasons;
        GameConfig cfg;
        GameClock clock;
        float timer;
        SeasonProfile blendFrom;
        float blendT = 1f;

        public void Init(GameConfig config, GameClock gameClock, SeasonProfile[] profiles)
        {
            cfg = config; clock = gameClock; seasons = profiles; Index = 0; timer = 0f;
            blendFrom = Current; blendT = 1f;
            PushGlobals(Current, Current, 1f);
        }

        float DurationOf(SeasonProfile p) => p.durationSeconds > 0f ? p.durationSeconds : cfg.SeasonLengthSeconds;

        void Update()
        {
            if (seasons == null || Paused) return;

            float dt = clock.DeltaTime;
            float dur = DurationOf(Current);
            timer += dt;
            Progress01 = Mathf.Clamp01(timer / dur);
            if (timer >= dur) Advance();

            if (blendT < 1f)
            {
                blendT = cfg.seasonBlendSeconds <= 0f ? 1f : Mathf.Min(1f, blendT + dt / cfg.seasonBlendSeconds);
                PushGlobals(blendFrom, Current, blendT);
            }
        }

        /// Pindah ke musim berikutnya sekarang (dipakai timer, dan tombol debug).
        public void Advance()
        {
            blendFrom = Current;
            Index = (Index + 1) % seasons.Length;
            TotalSeasonsElapsed++;
            timer = 0f; Progress01 = 0f; blendT = 0f;
            SeasonChanged?.Invoke(Index, Current);
        }

        static void PushGlobals(SeasonProfile a, SeasonProfile b, float t)
        {
            TreeGlobals.Apply(
                Color.Lerp(a.seasonTint, b.seasonTint, t),
                Color.Lerp(a.shadowTint, b.shadowTint, t),
                Color.Lerp(a.rimColor, b.rimColor, t),
                Color.Lerp(a.hazeColor, b.hazeColor, t),
                Mathf.Lerp(a.hazeStart, b.hazeStart, t),
                Mathf.Lerp(a.hazeEnd, b.hazeEnd, t),
                Mathf.Lerp(a.hazeStrength, b.hazeStrength, t),
                Mathf.Lerp(a.windAmplitude, b.windAmplitude, t),
                Mathf.Lerp(a.windSpeed, b.windSpeed, t));
        }
    }
}
