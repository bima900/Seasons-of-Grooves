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

        public SeasonProfile Previous => seasons[(Index - 1 + seasons.Length) % seasons.Length];

        /// Tutupan daun 0..1 (1 = lebat, 0 = gundul). Awal musim = akhir musim sebelumnya, akhir musim = leafCoverEnd.
        public float LeafCover01
        {
            get
            {
                if (seasons == null) return 1f;
                if (TotalSeasonsElapsed == 0) return Current.leafCoverEnd;   // musim pertama: mulai stabil
                return Mathf.Lerp(Previous.leafCoverEnd, Current.leafCoverEnd, Progress01);
            }
        }

        /// 0..1: seberapa banyak musim ini MENGGUGURKAN daun (0 = tidak sama sekali).
        public float LeafShed01 => seasons == null ? 0f : Mathf.Max(0f, Previous.leafCoverEnd - Current.leafCoverEnd);

        /// true = musim ini mengurangi daun (alpha cutoff naik); false = daun tumbuh (alpha cutoff turun).
        public bool LeafShedding => seasons != null && Current.leafCoverEnd < Previous.leafCoverEnd;

        public System.Collections.Generic.IReadOnlyList<SeasonProfile> Profiles => seasons;
        public float Timer => timer;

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
            LeafCoverGlobals.Apply(LeafCover01, LeafShedding);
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
            LeafCoverGlobals.Apply(LeafCover01, LeafShedding);

            if (blendT < 1f)
            {
                blendT = cfg.seasonBlendSeconds <= 0f ? 1f : Mathf.Min(1f, blendT + dt / cfg.seasonBlendSeconds);
                PushGlobals(blendFrom, Current, blendT);
            }
        }

        void OnDestroy() => LeafCoverGlobals.Disable();

        /// Pulihkan musim dari save (tanpa memicu SeasonChanged).
        public void Restore(int index, float seasonTimer, int totalElapsed)
        {
            Index = Mathf.Clamp(index, 0, seasons.Length - 1);
            TotalSeasonsElapsed = totalElapsed;
            timer = seasonTimer;
            Progress01 = Mathf.Clamp01(timer / DurationOf(Current));
            blendFrom = Previous; blendT = 1f;
            PushGlobals(Current, Current, 1f);
            LeafCoverGlobals.Apply(LeafCover01, LeafShedding);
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

            FoliageGlobals.Apply(
                Color.Lerp(a.foliage.grassTint, b.foliage.grassTint, t),
                Color.Lerp(a.foliage.bushTint, b.foliage.bushTint, t),
                Color.Lerp(a.foliage.leafTint, b.foliage.leafTint, t),
                Color.Lerp(a.foliage.petalTint, b.foliage.petalTint, t),
                Mathf.Lerp(a.foliage.flowerBloom, b.foliage.flowerBloom, t));
        }
    }
}
