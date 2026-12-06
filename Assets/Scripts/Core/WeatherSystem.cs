using UnityEngine;

namespace SeasonsOfGrooves
{
    public enum WeatherKind { Clear, Rain, Snow }

    /// Cuaca berbasis musim (SeasonProfile.precipitation).
    ///  - Hanya musim dengan precipitation != None yang punya hujan/salju; episode acak, sepanjang
    ///    precipitationChance dari waktu musim.
    ///  - HUJAN mempercepat pertumbuhan pohon (GrowthMultiplier, naik-turun mengikuti fade).
    ///  - SALJU murni visual, tanpa efek.
    ///  - Hujan TIDAK memadamkan api (brush hujan tetap satu-satunya cara).
    /// Penjadwalan memakai waktu game (ikut 1x/2x); fade visual memakai waktu nyata.
    public class WeatherSystem : MonoBehaviour
    {
        GameConfig cfg;
        GameClock clock;
        SeasonManager seasons;
        Transform follow;
        PrecipitationVisual visual;
        float timer;
        bool inEpisode;
        float activeRainMultiplier = 1f;

        /// Episode yang sedang berlangsung (Clear di antara episode).
        public WeatherKind Kind { get; private set; }
        /// Jenis yang sedang ditampilkan (tetap sampai fade-out selesai).
        public WeatherKind DisplayKind { get; private set; }
        public float Intensity01 { get; private set; }
        public bool IsRaining => DisplayKind == WeatherKind.Rain && Intensity01 > 0.05f;
        public float GrowthMultiplier =>
            DisplayKind == WeatherKind.Rain ? Mathf.Lerp(1f, activeRainMultiplier, Intensity01) : 1f;

        /// Hujan memperlambat api menyebar (salju tanpa efek).
        public float FireSpreadMultiplier =>
            DisplayKind == WeatherKind.Rain ? Mathf.Lerp(1f, cfg.rainSpreadMultiplier, Intensity01) : 1f;
        /// Hujan membuat sapuan brush hujan lebih efektif (salju tanpa efek).
        public float ExtinguishMultiplier =>
            DisplayKind == WeatherKind.Rain ? Mathf.Lerp(1f, cfg.rainWaterMultiplier, Intensity01) : 1f;

        public event System.Action<WeatherKind> Changed;

        public WeatherSave Capture() => new WeatherSave
        {
            kind = (int)Kind, display = (int)DisplayKind, inEpisode = inEpisode,
            timer = Mathf.Min(timer, 1e9f), intensity = Intensity01, rainMultiplier = activeRainMultiplier
        };

        public void Restore(WeatherSave d)
        {
            Kind = (WeatherKind)d.kind;
            DisplayKind = (WeatherKind)d.display;
            inEpisode = d.inEpisode;
            timer = d.timer;
            Intensity01 = d.intensity;
            activeRainMultiplier = Mathf.Max(1f, d.rainMultiplier);
        }

        public void Init(GameConfig config, GameClock gameClock, SeasonManager seasonManager)
        {
            cfg = config; clock = gameClock; seasons = seasonManager;
            var go = new GameObject("Precipitation");
            go.transform.SetParent(transform, false);
            visual = go.AddComponent<PrecipitationVisual>();
            visual.Build();

            seasons.SeasonChanged += OnSeasonChanged;
            ScheduleGap(seasons.Current, true);
        }

        void OnDestroy() { if (seasons) seasons.SeasonChanged -= OnSeasonChanged; }

        /// Titik yang diikuti area hujan/salju (fokus kamera). null = posisi kamera.
        public void SetFollow(Transform t) => follow = t;

        /// Debug: mulai / hentikan episode presipitasi musim ini.
        public void ForceEpisode()
        {
            var p = seasons.Current;
            if (p.precipitation == PrecipitationType.None)
            {
                Debug.Log($"[SeasonsOfGrooves] Musim {p.displayName} tidak punya presipitasi.");
                return;
            }
            if (inEpisode) { EndEpisode(); ScheduleGap(p, false); }
            else StartEpisode(p);
        }

        void OnSeasonChanged(int idx, SeasonProfile p)
        {
            EndEpisode();
            ScheduleGap(p, true);
        }

        void Update()
        {
            if (seasons == null) return;

            var p = seasons.Current;
            float dt = clock.DeltaTime;
            if (p.precipitation != PrecipitationType.None && p.precipitationChance > 0.001f && dt > 0f)
            {
                timer -= dt;
                if (timer <= 0f)
                {
                    if (inEpisode) { EndEpisode(); ScheduleGap(p, false); }
                    else StartEpisode(p);
                }
            }

            float target = Kind != WeatherKind.Clear ? 1f : 0f;
            Intensity01 = Mathf.MoveTowards(Intensity01, target, Time.deltaTime / Mathf.Max(0.1f, cfg.weatherFadeSeconds));
            if (Kind == WeatherKind.Clear && Intensity01 <= 0f) DisplayKind = WeatherKind.Clear;

            UpdateVisual();
        }

        void ScheduleGap(SeasonProfile p, bool first)
        {
            float c = Mathf.Clamp01(p.precipitationChance);
            if (p.precipitation == PrecipitationType.None || c <= 0.001f) { timer = float.MaxValue; return; }

            // Rata-rata jeda dari target porsi waktu: chance = episode / (episode + jeda).
            float epAvg = (p.episodeSeconds.x + p.episodeSeconds.y) * 0.5f;
            float gap = c >= 0.999f ? 0f : epAvg * (1f - c) / c;
            gap *= Random.Range(0.5f, 1.5f);
            if (first) gap *= Random.value;       // episode pertama bisa mulai lebih awal di musim
            timer = Mathf.Max(0.1f, gap);
        }

        void StartEpisode(SeasonProfile p)
        {
            inEpisode = true;
            Kind = p.precipitation == PrecipitationType.Rain ? WeatherKind.Rain : WeatherKind.Snow;
            DisplayKind = Kind;
            activeRainMultiplier = Mathf.Max(1f, p.rainGrowthMultiplier);
            float lo = Mathf.Max(1f, Mathf.Min(p.episodeSeconds.x, p.episodeSeconds.y));
            float hi = Mathf.Max(lo, Mathf.Max(p.episodeSeconds.x, p.episodeSeconds.y));
            timer = Random.Range(lo, hi);
            Changed?.Invoke(Kind);
        }

        void EndEpisode()
        {
            if (!inEpisode) return;
            inEpisode = false;
            Kind = WeatherKind.Clear;
            Changed?.Invoke(Kind);
        }

        void UpdateVisual()
        {
            if (!visual) return;
            Camera cam = Camera.main;
            Transform f = follow ? follow : (cam ? cam.transform : null);
            if (!f) return;

            Vector3 center = f.position;
            float dist = cam ? Vector3.Distance(cam.transform.position, center) : 40f;
            float size = Mathf.Clamp(dist * 1.3f, 40f, 130f);
            visual.SetState(DisplayKind, Intensity01, center, size, cfg.rainDensity, cfg.snowDensity);
        }
    }
}
