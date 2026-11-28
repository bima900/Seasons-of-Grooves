using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    public enum TreeDeathCause { Aged, Burned, Gnawed }

    /// Logika satu pohon: tumbuh 4 tahap, menua per musim, bisa terbakar / digerogoti.
    /// Tampilan diserahkan ke TreeVisual (kalau ada di prefab); tanpa TreeVisual dipakai skala sederhana.
    public class TreeActor : MonoBehaviour
    {
        public static readonly List<TreeActor> Burning = new List<TreeActor>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Burning.Clear();

        public HexTile Tile { get; private set; }
        public int Stage { get; private set; }             // 0..3
        public int SeasonsLived { get; private set; }      // jumlah pergantian musim yang sudah dilewati
        public float Hp { get; private set; }
        public bool IsBurning { get; private set; }
        public bool IsMature => Stage >= 3;

        public event System.Action<TreeActor, TreeDeathCause> Died;
        public event System.Action<TreeActor> BurningChanged;

        static readonly float[] FallbackScale = { 0.25f, 0.5f, 0.8f, 1f };

        GameConfig cfg;
        SeasonManager seasons;
        TreeVisual visual;
        GameObject firePrefab, fireInstance;
        float stageTimer;
        bool dead;

        bool InLastSeason => SeasonsLived >= cfg.seasonsToLive - 1;

        public void Init(HexTile tile, GameConfig config, SeasonManager seasonManager, GameObject fireEffect)
        {
            Tile = tile; cfg = config; seasons = seasonManager; firePrefab = fireEffect;
            Hp = cfg.treeMaxHp;
            visual = GetComponentInChildren<TreeVisual>();
            seasons.SeasonChanged += OnSeasonChanged;
            ApplyStage(); ApplyBurn(); ApplyAge(0f);
        }

        void OnDestroy()
        {
            if (seasons) seasons.SeasonChanged -= OnSeasonChanged;
            Burning.Remove(this);
        }

        void Update()
        {
            if (dead) return;
            float dt = Time.deltaTime;

            if (IsBurning)
            {
                Hp -= cfg.burnDamagePerSecond * dt;
                ApplyBurn();
                if (Hp <= 0f) { Die(TreeDeathCause.Burned); return; }
            }
            else if (Stage < 3)
            {
                stageTimer += dt;
                if (stageTimer >= cfg.growthSecondsPerStage) { stageTimer = 0f; Stage++; ApplyStage(); }
            }

            if (InLastSeason) ApplyAge(seasons.Progress01);   // menguning selama musim terakhir
        }

        void OnSeasonChanged(int idx, SeasonProfile p)
        {
            if (dead) return;
            SeasonsLived++;
            if (SeasonsLived >= cfg.seasonsToLive) Die(TreeDeathCause.Aged);
        }

        // ---------------------------------------------------------------- aksi dari luar
        public void Ignite()
        {
            if (dead || IsBurning) return;
            IsBurning = true;
            Burning.Add(this);
            if (firePrefab) fireInstance = Instantiate(firePrefab, transform.position, Quaternion.identity, transform);
            else fireInstance = BuildFirePlaceholder();
            BurningChanged?.Invoke(this);
        }

        public void Extinguish()
        {
            if (dead || !IsBurning) return;
            IsBurning = false;
            Burning.Remove(this);
            if (fireInstance) Destroy(fireInstance);
            BurningChanged?.Invoke(this);
        }

        public void Damage(float amount)
        {
            if (dead) return;
            Hp -= amount;
            ApplyBurn();
            if (Hp <= 0f) Die(TreeDeathCause.Gnawed);
        }

        void Die(TreeDeathCause cause)
        {
            if (dead) return;
            dead = true;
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
            // Konvensi TreeVisual.SetBurn: 1 - HP/100 (di sini dinormalisasi ke treeMaxHp).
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
