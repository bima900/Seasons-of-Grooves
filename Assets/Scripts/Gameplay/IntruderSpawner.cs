using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Spawn satu per satu (GDD 7.1), tidak ada wave:
    ///  - syarat: pohon dewasa >= minMatureToSpawn DAN kerapatan < densityThreshold (80%)
    ///  - timer spawnIntervalSeconds (detik game); timer di-reset penuh kalau syarat tidak terpenuhi
    ///  - maks aktif = min(dewasa / 5, 6)
    ///  - peringatan singkat sebelum muncul; tipe intruder mengikuti musim aktif
    public class IntruderSpawner : MonoBehaviour
    {
        HexGrid grid;
        TerrainHexBinder terrain;
        SeasonManager seasons;
        GameConfig cfg;
        GameClock clock;
        ForestStats stats;
        Transform root;

        float timer, warnTimer;
        IntruderDefinition pendingDef;
        Vector2 pendingXZ;

        public bool Warning { get; private set; }
        public Vector3 PendingPosition { get; private set; }
        public float Timer01 => Mathf.Clamp01(timer / Mathf.Max(0.01f, cfg.spawnIntervalSeconds));
        public float DensityThreshold => cfg.densityThreshold;
        public bool CanSpawn => stats.Mature >= cfg.minMatureToSpawn && stats.Density < cfg.densityThreshold;
        public int MaxActive => Mathf.Min(stats.Mature / Mathf.Max(1, cfg.matureTreesPerIntruder), cfg.maxIntruders);

        /// Dipanggil saat peringatan dimulai (untuk terompet / ikon di tepi peta).
        public event System.Action<Vector3> WarningStarted;

        public void Init(GameConfig config, HexGrid hexGrid, TerrainHexBinder terrainBinder,
                         SeasonManager seasonManager, GameClock gameClock, ForestStats forest)
        {
            cfg = config; grid = hexGrid; terrain = terrainBinder; seasons = seasonManager; clock = gameClock; stats = forest;
            root = new GameObject("Intruders").transform;
            root.SetParent(transform, false);
        }

        void Update()
        {
            if (grid == null) return;

            if (!CanSpawn) { timer = 0f; Warning = false; return; }

            float dt = clock.DeltaTime;
            if (Warning)
            {
                warnTimer -= dt;
                if (warnTimer <= 0f) { Spawn(pendingDef, pendingXZ); Warning = false; timer = 0f; }
                return;
            }

            timer = Mathf.Min(timer + dt, cfg.spawnIntervalSeconds);
            if (timer < cfg.spawnIntervalSeconds) return;
            if (Intruder.Active.Count >= MaxActive) return;       // tunggu slot kosong

            var def = seasons.Current.intruder;
            if (def) StartWarning(def);
        }

        // ------------------------------------------------------------ save / load
        public SpawnerSave Capture() => new SpawnerSave
        {
            timer = timer, warnTimer = warnTimer, warning = Warning, pendingX = pendingXZ.x, pendingZ = pendingXZ.y
        };

        public void Restore(SpawnerSave d)
        {
            timer = d.timer; warnTimer = d.warnTimer;
            pendingXZ = new Vector2(d.pendingX, d.pendingZ);
            Warning = d.warning;
            if (Warning)
            {
                pendingDef = seasons.Current.intruder;
                if (!pendingDef) Warning = false;
                else PendingPosition = new Vector3(pendingXZ.x, terrain.SampleHeight(pendingXZ.x, pendingXZ.y), pendingXZ.y);
            }
        }

        public void ClearIntruders()
        {
            foreach (var i in new System.Collections.Generic.List<Intruder>(Intruder.Active))
            {
                Intruder.Active.Remove(i);
                if (i) Destroy(i.gameObject);
            }
        }

        public void RestoreIntruder(IntruderSave d)
        {
            var def = FindDefinition(d.defName, (IntruderKind)d.kind);
            if (!def) return;
            var intruder = Spawn(def, new Vector2(d.pos.x, d.pos.z));
            intruder.Restore(d);
        }

        IntruderDefinition FindDefinition(string defName, IntruderKind kind)
        {
            IntruderDefinition byKind = null;
            foreach (var p in seasons.Profiles)
            {
                if (!p || !p.intruder) continue;
                if (p.intruder.displayName == defName) return p.intruder;
                if (byKind == null && p.intruder.kind == kind) byKind = p.intruder;
            }
            return byKind;
        }

        void StartWarning(IntruderDefinition def)
        {
            pendingDef = def;
            pendingXZ = PickEdge();
            PendingPosition = new Vector3(pendingXZ.x, terrain.SampleHeight(pendingXZ.x, pendingXZ.y), pendingXZ.y);
            Warning = true;
            warnTimer = cfg.spawnWarningSeconds;
            WarningStarted?.Invoke(PendingPosition);
        }

        /// Debug: munculkan intruder musim ini sekarang.
        public void ForceSpawn()
        {
            var def = seasons.Current.intruder;
            if (def) Spawn(def, PickEdge());
        }

        Vector2 PickEdge()
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = grid.WorldRadius + cfg.spawnMargin;
            Vector2 xz = grid.Origin + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
            return terrain.ClampToBounds(xz, 2f);
        }

        Intruder Spawn(IntruderDefinition def, Vector2 xz)
        {
            Vector3 pos = new Vector3(xz.x, terrain.SampleHeight(xz.x, xz.y) + def.groundOffset, xz.y);

            GameObject go = def.prefab ? Instantiate(def.prefab, pos, Quaternion.identity, root) : BuildPlaceholder(def, pos);
            go.name = def.displayName;

            var intruder = go.GetComponent<Intruder>();
            if (!intruder) intruder = AddBehaviour(go, def.kind);
            if (def.prefab && !go.GetComponent<IntruderAnimatorDriver>() && go.GetComponentInChildren<Animator>())
                go.AddComponent<IntruderAnimatorDriver>();

            intruder.Init(def, grid, terrain, clock);
            return intruder;
        }

        static Intruder AddBehaviour(GameObject go, IntruderKind kind)
        {
            switch (kind)
            {
                case IntruderKind.Chopper: return go.AddComponent<ChopperIntruder>();
                default: return go.AddComponent<ArsonistIntruder>();
            }
        }

        /// Billboard sprite 2D (pivot di kaki). Animasi stretch/goyang dari BillboardActor.
        GameObject BuildPlaceholder(IntruderDefinition def, Vector3 pos)
        {
            var holder = new GameObject("Intruder (billboard)");
            holder.transform.SetParent(root, false);
            holder.transform.position = pos;

            Sprite sprite = def.sprite ? def.sprite : PlaceholderSprites.Make(def.placeholderColor, Color.black, false);
            holder.AddComponent<BillboardActor>().Setup(sprite, Color.white, def.placeholderScale * 0.8f);
            return holder;
        }
    }
}
