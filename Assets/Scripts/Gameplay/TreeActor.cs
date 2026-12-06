using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    public enum TreeDeathCause { Aged, Burned, Chopped }

    /// Logika satu pohon: tumbuh 4 tahap (dipercepat hujan), menua (timer per pohon), bisa terbakar / ditebang.
    /// Tampilan: PREFAB PER TAHAP (visualPrefabs[0..3] = Benih, Tunas, Muda, Dewasa). Saat tahap berganti, prefab
    /// lama diganti prefab tahap baru (dengan animasi muncul). Tanpa prefab sama sekali = pohon placeholder
    /// (anak-anak objek ini) yang diskalakan per tahap. Tutupan daun musiman dibaca shader dari global.
    public class TreeActor : MonoBehaviour
    {
        public static readonly List<TreeActor> Burning = new List<TreeActor>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Burning.Clear();

        public HexTile Tile { get; private set; }
        public int Stage { get; private set; }             // 0..3 (Benih, Tunas, Muda, Dewasa)
        public float StageTimer => stageTimer;
        public float AgeSeconds { get; private set; }      // detik game sejak ditanam
        public float Hp { get; private set; }
        public float FireMeter { get; private set; }       // intensitas api; dikurangi brush hujan
        public bool IsBurning { get; private set; }
        public bool IsDead => dead;
        public bool IsMature => Stage >= 3;

        public event System.Action<TreeActor, TreeDeathCause> Died;
        public event System.Action<TreeActor> BurningChanged;
        /// (pohon, tahap baru). Dipanggil tiap naik tahap (dipakai dekorasi). Tidak dipanggil saat Restore.
        public event System.Action<TreeActor, int> StageChanged;

        static readonly float[] FallbackScale = { 0.25f, 0.5f, 0.8f, 1f };

        GameConfig cfg;
        GameClock clock;
        SeasonManager seasons;
        WeatherSystem weather;
        GameObject[] visualPrefabs;       // null = mode placeholder
        float visualScale = 1f;
        GameObject visualInstance, currentPrefab;
        TreeVisual visual;
        float popT = 1f;
        float lastAge;
        GameObject firePrefab, fireInstance;
        Vector3 fireBaseScale = Vector3.one;
        float stageTimer;
        bool dead;

        public void Init(HexTile tile, GameConfig config, GameClock gameClock, SeasonManager seasonManager,
                         WeatherSystem weatherSystem, GameObject fireEffect, GameObject[] stagePrefabs, float scale)
        {
            Tile = tile; cfg = config; clock = gameClock; seasons = seasonManager; weather = weatherSystem;
            firePrefab = fireEffect; visualPrefabs = stagePrefabs; visualScale = scale;
            Hp = cfg.treeMaxHp; FireMeter = 0f;
            RefreshVisual(false);
            ApplyBurn(); ApplyAge(0f);
        }

        void OnDestroy() => Burning.Remove(this);

        void Update()
        {
            if (dead || clock == null) return;

            // Animasi muncul prefab tahap baru (waktu nyata).
            if (popT < 1f && visualInstance)
            {
                popT = Mathf.Min(1f, popT + Time.deltaTime / Mathf.Max(0.05f, cfg.treePopSeconds));
                visualInstance.transform.localScale = Vector3.one * (visualScale * Mathf.Max(0.01f, EaseOutBack(popT)));
            }

            float dt = clock.DeltaTime;
            if (dt <= 0f) return;

            // Umur: timer per pohon, mulai saat ditanam (3 siklus x 4 musim).
            AgeSeconds += dt;
            float life = cfg.TreeLifespanSeconds;
            if (AgeSeconds >= life) { Die(TreeDeathCause.Aged); return; }

            // Tumbuh berhenti selama terbakar. Pengali musim (salju melambat) x pengali hujan (hujan mempercepat).
            if (!IsBurning && Stage < 3)
            {
                float mult = (seasons != null ? seasons.Current.growthMultiplier : 1f)
                           * (weather != null ? weather.GrowthMultiplier : 1f);
                stageTimer += dt * mult;
                if (stageTimer >= cfg.growthSecondsPerStage)
                {
                    stageTimer -= cfg.growthSecondsPerStage;
                    Stage++;
                    RefreshVisual(true);
                    StageChanged?.Invoke(this, Stage);
                }
            }

            // Daun menguning sepanjang durasi satu musim terakhir.
            float lastStart = life - cfg.SeasonLengthSeconds;
            if (AgeSeconds >= lastStart) ApplyAge(Mathf.InverseLerp(lastStart, life, AgeSeconds));
        }

        // ---------------------------------------------------------------- save / load
        public TreeSave Capture() => new TreeSave
        {
            stage = Stage, stageTimer = stageTimer, age = AgeSeconds, hp = Hp,
            fireMeter = FireMeter, burning = IsBurning
        };

        /// Pulihkan keadaan persis (dipanggil setelah Init). Tidak memicu StageChanged.
        public void Restore(TreeSave d)
        {
            Stage = Mathf.Clamp(d.stage, 0, 3);
            stageTimer = d.stageTimer;
            AgeSeconds = d.age;
            Hp = Mathf.Clamp(d.hp, 0.01f, cfg.treeMaxHp);
            RefreshVisual(false); ApplyBurn();

            float life = cfg.TreeLifespanSeconds, lastStart = life - cfg.SeasonLengthSeconds;
            ApplyAge(AgeSeconds >= lastStart ? Mathf.InverseLerp(lastStart, life, AgeSeconds) : 0f);

            if (d.burning) Ignite(d.fireMeter);
        }

        // ---------------------------------------------------------------- aksi dari luar
        /// meter < 0 = penuh (api baru). Restore memberi meter yang tersimpan.
        public void Ignite(float meter = -1f)
        {
            if (dead || IsBurning) return;
            IsBurning = true;
            FireMeter = meter < 0f ? cfg.fireMeterMax : Mathf.Min(meter, cfg.fireMeterMax);
            Burning.Add(this);
            fireInstance = firePrefab
                ? Instantiate(firePrefab, transform.position, Quaternion.identity, transform)
                : BuildFirePlaceholder();
            fireBaseScale = fireInstance.transform.localScale;
            if (FireMeter < cfg.fireMeterMax)
                fireInstance.transform.localScale = fireBaseScale * Mathf.Lerp(0.4f, 1f, FireMeter / cfg.fireMeterMax);
            BurningChanged?.Invoke(this);
        }

        /// Dipanggil FireSystem tiap tick api.
        public void BurnTick(float damage)
        {
            if (dead || !IsBurning) return;
            Hp -= damage;
            ApplyBurn();
            if (Hp <= 0f) Die(TreeDeathCause.Burned);
        }

        /// Siram: kurangi meter api. Return true kalau api padam.
        public bool ApplyWater(float amount)
        {
            if (dead || !IsBurning) return false;
            FireMeter -= amount;
            if (FireMeter <= 0f) { Extinguish(); return true; }
            if (fireInstance)
                fireInstance.transform.localScale = fireBaseScale * Mathf.Lerp(0.4f, 1f, FireMeter / cfg.fireMeterMax);
            return false;
        }

        public void Extinguish()
        {
            if (dead || !IsBurning) return;
            IsBurning = false;
            FireMeter = 0f;
            Burning.Remove(this);
            if (fireInstance) Destroy(fireInstance);
            BurningChanged?.Invoke(this);
        }

        /// Penebang: pohon langsung hilang, petak jadi Residue (tunggul).
        public void Chop() => Die(TreeDeathCause.Chopped);

        void Die(TreeDeathCause cause)
        {
            if (dead) return;
            dead = true;
            IsBurning = false;
            Burning.Remove(this);
            if (Died != null) Died.Invoke(this, cause);
            else Destroy(gameObject);   // tidak ada pemilik yang menangani
        }

        // ---------------------------------------------------------------- tampilan
        GameObject PickPrefab(int stage)
        {
            if (visualPrefabs == null || visualPrefabs.Length == 0) return null;
            stage = Mathf.Clamp(stage, 0, visualPrefabs.Length - 1);
            if (visualPrefabs[stage]) return visualPrefabs[stage];
            for (int i = stage - 1; i >= 0; i--) if (visualPrefabs[i]) return visualPrefabs[i];
            for (int i = stage + 1; i < visualPrefabs.Length; i++) if (visualPrefabs[i]) return visualPrefabs[i];
            return null;
        }

        /// Pasang prefab untuk tahap saat ini (atau skalakan placeholder).
        void RefreshVisual(bool pop)
        {
            if (visualPrefabs == null)
            {
                transform.localScale = Vector3.one * (FallbackScale[Mathf.Clamp(Stage, 0, 3)] * visualScale);
                return;
            }

            GameObject prefab = PickPrefab(Stage);
            if (!prefab) return;

            if (prefab != currentPrefab || !visualInstance)
            {
                if (visualInstance) { visualInstance.SetActive(false); Destroy(visualInstance); }
                visualInstance = Instantiate(prefab, transform);
                visualInstance.transform.localPosition = Vector3.zero;
                visualInstance.transform.localRotation = Quaternion.identity;
                visualInstance.transform.localScale = Vector3.one * visualScale;
                currentPrefab = prefab;
                visual = visualInstance.GetComponentInChildren<TreeVisual>();
                if (pop) { popT = 0f; visualInstance.transform.localScale = Vector3.one * (visualScale * 0.01f); }
                ApplyBurn();
                if (visual) visual.SetAge(lastAge);
            }
            if (visual) visual.SetStage(Stage);
        }

        void ApplyBurn()
        {
            // Konvensi TreeVisual.SetBurn: 1 - HP/maks.
            if (visual) visual.SetBurn(1f - Hp / cfg.treeMaxHp);
        }

        void ApplyAge(float a)
        {
            lastAge = a;
            if (visual) visual.SetAge(a);
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        GameObject BuildFirePlaceholder()
        {
            var f = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(f.GetComponent<Collider>());
            f.name = "Fire (placeholder)";
            f.transform.SetParent(transform, false);
            f.transform.localPosition = Vector3.up * 1.5f;
            f.transform.localScale = Vector3.one * 1.2f;
            f.GetComponent<Renderer>().material.color = new Color(1f, 0.45f, 0.05f);
            return f;
        }
    }
}
