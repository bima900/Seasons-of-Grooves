using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Siang-malam dengan satu Directional Light sebagai sumber cahaya (matahari lalu bulan).
    /// Fase memakai progres musim (SeasonManager.Progress01, yang berjalan dari GameClock), jadi otomatis ikut
    /// jeda, percepatan, penurunan kecepatan otomatis, dan save/load. N siklus per musim: ubah cyclesPerSeason (6 atau 8).
    ///
    /// Fase 0..1: 0 = matahari terbit, 0.25 = tengah hari, 0.5 = matahari terbenam, 0.75 = tengah malam.
    /// Yang dikirim ke shader: warna + intensitas Light (dibaca GetMainLight) dan global _TreeDayNight
    /// (pengali cahaya sekitar untuk warna teduh, rim, dan kabut).
    [ExecuteAlways]
    public class DayNightController : MonoBehaviour
    {
        [Header("Sumber")]
        [SerializeField] SeasonManager season;
        [SerializeField] Light sun;

        [Header("Siklus")]
        [Tooltip("Jumlah siklus siang-malam dalam SATU musim. 6 atau 8. Tiap siklus = 1/N durasi musim.")]
        [Min(1)] public int cyclesPerSeason = 6;
        [Tooltip("Fase saat game dimulai (0.05 = pagi hari).")]
        [Range(0f, 1f)] public float startPhase = 0.05f;

        [Header("Gerak cahaya")]
        [Range(5f, 85f)] public float maxElevation = 55f;
        [Range(0f, 30f)] public float minElevation = 6f;   // tidak pernah tepat horizontal
        public float baseYaw = 30f;
        [Range(0f, 90f)] public float yawSweep = 70f;

        [Header("Warna dan intensitas (sumbu X = fase 0..1)")]
        public Gradient lightColor;
        public AnimationCurve lightIntensity;
        [Tooltip("Pengali cahaya sekitar: warna teduh, rim, dan kabut dikalikan nilai ini.")]
        public Gradient ambientMultiplier;

        [Header("Skybox (opsional)")]
        [SerializeField] Material skyboxMaterial;
        [SerializeField] string skyTintProperty = "_Tint";
        public Gradient skyTint;

        [Header("Ambient Unity")]
        [Tooltip("Jika Environment Lighting Source = Skybox, ambient (terrain, objek Lit) di-refresh sekian detik NYATA sekali. 0 = mati.")]
        [Min(0f)] public float ambientRefreshSeconds = 1f;

        [Header("Pratinjau")]
        public bool useManualPhase;
        [Range(0f, 1f)] public float manualPhase = 0.25f;

        public float Phase01 { get; private set; }
        public bool IsNight => Phase01 >= 0.5f;

        static readonly int DayNightId = Shader.PropertyToID("_TreeDayNight");
        static readonly int SunDirId   = Shader.PropertyToID("_SkySunDir");
        static readonly int MoonDirId  = Shader.PropertyToID("_SkyMoonDir");
        static readonly int SunColorId = Shader.PropertyToID("_SkySunColor");
        static readonly int SkyNightId = Shader.PropertyToID("_SkyNight");
        float nextEnvRefresh;
        Material skyInstance;

        void Reset() => BuildDefaults();

        void OnEnable()
        {
            if (lightColor == null || lightIntensity == null || lightIntensity.length == 0) BuildDefaults();
            if (Application.isPlaying && skyboxMaterial)
            {
                skyInstance = new Material(skyboxMaterial);
                RenderSettings.skybox = skyInstance;
            }
        }

        void OnDisable()
        {
            Shader.SetGlobalVector(DayNightId, Vector4.zero); // alpha 0 = shader kembali ke siang
            Shader.SetGlobalVector(SunDirId, Vector4.zero);   // w = 0: skybox menyembunyikan matahari/bulan
            Shader.SetGlobalVector(MoonDirId, Vector4.zero);
            Shader.SetGlobalVector(SkyNightId, Vector4.zero);
            if (skyInstance) Destroy(skyInstance);
        }

        void Update()
        {
            if (season == null && Application.isPlaying) season = FindFirstObjectByType<SeasonManager>();

            float p;
            if (!Application.isPlaying || useManualPhase || season == null) p = manualPhase;
            else p = Mathf.Repeat(season.Progress01 * cyclesPerSeason + startPhase, 1f);
            Apply(p);

            if (Application.isPlaying && ambientRefreshSeconds > 0f && Time.unscaledTime >= nextEnvRefresh)
            {
                DynamicGI.UpdateEnvironment();
                nextEnvRefresh = Time.unscaledTime + ambientRefreshSeconds;
            }
        }

        public void Apply(float p)
        {
            Phase01 = p;

            if (sun)
            {
                float arc = Mathf.Abs(Mathf.Sin(p * Mathf.PI * 2f));            // matahari: fase 0..0.5, bulan: 0.5..1
                float elev = Mathf.Lerp(minElevation, maxElevation, arc);
                float yaw = baseYaw + Mathf.Lerp(-yawSweep, yawSweep, Mathf.Repeat(p * 2f, 1f)) + (IsNight ? 180f : 0f);
                sun.transform.rotation = Quaternion.Euler(elev, yaw, 0f);
                sun.color = lightColor.Evaluate(p);
                sun.intensity = lightIntensity.Evaluate(p);
            }

            Color a = ambientMultiplier.Evaluate(p);
            Shader.SetGlobalVector(DayNightId, new Vector4(a.r, a.g, a.b, 1f));

            // ---- global skybox (Sky_Dreamy) ----
            float s = Mathf.Sin(p * Mathf.PI * 2f);                              // tinggi matahari: -1..1
            float sunElev = s * maxElevation;                                      // bertanda; negatif = di bawah horizon
            float skyYaw = baseYaw + Mathf.Lerp(-yawSweep, yawSweep, Mathf.Repeat(p * 2f, 1f));
            Vector3 toSun = ToBody(sunElev, skyYaw);
            Vector3 toMoon = ToBody(-sunElev, skyYaw + 180f);                         // bulan berlawanan dengan matahari
            Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, 1f));
            Shader.SetGlobalVector(MoonDirId, new Vector4(toMoon.x, toMoon.y, toMoon.z, 1f));
            Shader.SetGlobalColor(SunColorId, lightColor.Evaluate(p));
            float night = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.2f, 0.15f, s));
            Shader.SetGlobalVector(SkyNightId, new Vector4(night, 1f, 0f, 0f));

            if (skyInstance && skyInstance.HasProperty(skyTintProperty))
                skyInstance.SetColor(skyTintProperty, skyTint.Evaluate(p));
        }

        // Arah MENUJU benda langit dari elevasi/yaw (konvensi sama dengan rotasi Light: forward = arah cahaya).
        static Vector3 ToBody(float elevDeg, float yawDeg) => -(Quaternion.Euler(elevDeg, yawDeg, 0f) * Vector3.forward);

        // ---------- nilai bawaan (palet pastel dreamy) ----------
        [ContextMenu("Reset ke nilai bawaan")]
        void BuildDefaults()
        {
            lightColor = MakeGradient(
                (0.00f, new Color(1.00f, 0.75f, 0.65f)),   // fajar
                (0.12f, new Color(1.00f, 0.93f, 0.82f)),
                (0.30f, new Color(1.00f, 0.97f, 0.90f)),   // siang
                (0.44f, new Color(1.00f, 0.85f, 0.65f)),
                (0.50f, new Color(1.00f, 0.55f, 0.40f)),   // senja
                (0.58f, new Color(0.55f, 0.62f, 1.00f)),   // bulan terbit
                (0.78f, new Color(0.45f, 0.55f, 0.95f)),   // tengah malam
                (1.00f, new Color(1.00f, 0.75f, 0.65f)));

            ambientMultiplier = MakeGradient(
                (0.00f, new Color(0.85f, 0.75f, 0.85f)),
                (0.12f, Color.white),
                (0.42f, new Color(1.00f, 0.95f, 0.90f)),
                (0.50f, new Color(0.90f, 0.65f, 0.75f)),
                (0.58f, new Color(0.45f, 0.45f, 0.70f)),
                (0.75f, new Color(0.30f, 0.36f, 0.62f)),
                (1.00f, new Color(0.85f, 0.75f, 0.85f)));

            skyTint = MakeGradient(
                (0.00f, new Color(1.00f, 0.80f, 0.75f)),
                (0.15f, Color.white),
                (0.42f, new Color(1.00f, 0.95f, 0.90f)),
                (0.50f, new Color(1.00f, 0.60f, 0.50f)),
                (0.58f, new Color(0.35f, 0.38f, 0.65f)),
                (0.75f, new Color(0.15f, 0.18f, 0.38f)),
                (1.00f, new Color(1.00f, 0.80f, 0.75f)));

            lightIntensity = new AnimationCurve(
                new Keyframe(0.00f, 0.35f), new Keyframe(0.08f, 0.80f), new Keyframe(0.25f, 1.15f),
                new Keyframe(0.42f, 0.80f), new Keyframe(0.50f, 0.08f), new Keyframe(0.58f, 0.20f),
                new Keyframe(0.75f, 0.35f), new Keyframe(0.95f, 0.20f), new Keyframe(1.00f, 0.35f));
            for (int i = 0; i < lightIntensity.length; i++) lightIntensity.SmoothTangents(i, 0f);
        }

        static Gradient MakeGradient(params (float t, Color c)[] keys)
        {
            var ck = new GradientColorKey[keys.Length];
            for (int i = 0; i < keys.Length; i++) ck[i] = new GradientColorKey(keys[i].c, keys[i].t);
            var g = new Gradient();
            g.SetKeys(ck, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }
    }
}
