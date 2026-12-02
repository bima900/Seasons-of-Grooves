using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    public enum TreeDeathCause { Aged, Burned, Chopped }

    /// Logika satu pohon: tumbuh 4 tahap, menua (timer per pohon), bisa terbakar / ditebang.
    /// Damage api per tick dan penyebaran dikendalikan FireSystem. Tampilan lewat TreeVisual (opsional).
    public class TreeActor : MonoBehaviour
    {
        public static readonly List<TreeActor> Burning = new List<TreeActor>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Burning.Clear();

        public HexTile Tile { get; private set; }
        public int Stage { get; private set; }             // 0..3 (Benih, Tunas, Muda, Dewasa)
        public float AgeSeconds { get; private set; }      // detik game sejak ditanam
        public float Hp { get; private set; }
        public float FireMeter { get; private set; }       // intensitas api; dikurangi brush hujan
        public bool IsBurning { get; private set; }
        public bool IsDead => dead;
        public bool IsMature => Stage >= 3;

        public event System.Action<TreeActor, TreeDeathCause> Died;
        public event System.Action<TreeActor> BurningChanged;
        /// (pohon, tahap baru). Dipanggil tiap naik tahap (dipakai dekorasi).
        public event System.Action<TreeActor, int> StageChanged;

        static readonly float[] FallbackScale = { 0.25f, 0.5f, 0.8f, 1f };

        GameConfig cfg;
        GameClock clock;
        SeasonManager seasons;
        TreeVisual visual;
        GameObject firePrefab, fireInstance;
        Vector3 fireBaseScale = Vector3.one;
        float stageTimer;
        bool dead;

        public void Init(HexTile tile, GameConfig config, GameClock gameClock, SeasonManager seasonManager, GameObject fireEffect)
        {
            Tile = tile; cfg = config; clock = gameClock; seasons = seasonManager; firePrefab = fireEffect;
            Hp = cfg.treeMaxHp;
            visual = GetComponentInChildren<TreeVisual>();
            ApplyStage(); ApplyBurn(); ApplyAge(0f);
        }

        void OnDestroy() => Burning.Remove(this);

        void Update()
        {
            if (dead || clock == null) return;
            float dt = clock.DeltaTime;
            if (dt <= 0f) return;

            // Umur: timer per pohon, mulai saat ditanam (GDD: 4 musim).
            AgeSeconds += dt;
            float life = cfg.TreeLifespanSeconds;
            if (AgeSeconds >= life) { Die(TreeDeathCause.Aged); return; }

            // Tumbuh berhenti selama terbakar; melambat di musim yang punya growthMultiplier < 1 (salju).
            if (!IsBurning && Stage < 3)
            {
                float mult = seasons != null ? seasons.Current.growthMultiplier : 1f;
                stageTimer += dt * mult;
                if (stageTimer >= cfg.growthSecondsPerStage)
                {
                    stageTimer -= cfg.growthSecondsPerStage;
                    Stage++;
                    ApplyStage();
                    StageChanged?.Invoke(this, Stage);
                }
            }

            // Daun menguning sepanjang durasi satu musim terakhir.
            float lastStart = life - cfg.SeasonLengthSeconds;
            if (AgeSeconds >= lastStart) ApplyAge(Mathf.InverseLerp(lastStart, life, AgeSeconds));
        }

        // ---------------------------------------------------------------- aksi dari luar
        public void Ignite()
        {
            if (dead || IsBurning) return;
            IsBurning = true;
            FireMeter = cfg.fireMeterMax;
            Burning.Add(this);
            fireInstance = firePrefab
                ? Instantiate(firePrefab, transform.position, Quaternion.identity, transform)
                : BuildFirePlaceholder();
            fireBaseScale = fireInstance.transform.localScale;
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
        void ApplyStage()
        {
            if (visual) visual.SetStage(Stage);
            else transform.localScale = Vector3.one * FallbackScale[Mathf.Clamp(Stage, 0, 3)];
        }

        void ApplyBurn()
        {
            // Konvensi TreeVisual.SetBurn: 1 - HP/maks.
            if (visual) visual.SetBurn(1f - Hp / cfg.treeMaxHp);
        }

        void ApplyAge(float a)
        {
            if (visual) visual.SetAge(a);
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
