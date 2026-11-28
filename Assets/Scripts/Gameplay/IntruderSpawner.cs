using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Memunculkan gelombang intruder tiap musim BARU dimulai.
    public class IntruderSpawner : MonoBehaviour
    {
        HexGrid grid;
        TerrainHexBinder terrain;
        SeasonManager seasons;
        GameConfig cfg;
        Transform root;

        public void Init(GameConfig config, HexGrid hexGrid, TerrainHexBinder terrainBinder, SeasonManager seasonManager)
        {
            cfg = config; grid = hexGrid; terrain = terrainBinder; seasons = seasonManager;
            root = new GameObject("Intruders").transform;
            root.SetParent(transform, false);
            seasons.SeasonChanged += OnSeasonChanged;
        }

        void OnDestroy() { if (seasons) seasons.SeasonChanged -= OnSeasonChanged; }

        void OnSeasonChanged(int idx, SeasonProfile p) => SpawnWave(p);

        public int SpawnWave(SeasonProfile p)
        {
            if (p == null || p.intruderPool == null || p.intruderPool.Length == 0) return 0;
            int year = seasons.TotalSeasonsElapsed / Mathf.Max(1, seasons.SeasonCount);
            int count = Mathf.Min(cfg.waveMaxCount, cfg.waveBaseCount + year * cfg.waveGrowthPerYear + p.waveBonus);
            int spawned = 0;
            for (int i = 0; i < count; i++)
            {
                var def = p.intruderPool[Random.Range(0, p.intruderPool.Length)];
                if (def && Spawn(def)) spawned++;
            }
            return spawned;
        }

        bool Spawn(IntruderDefinition def)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = grid.WorldRadius + cfg.spawnMargin;
            Vector2 xz = grid.Origin + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
            xz = terrain.ClampToBounds(xz, 2f);
            Vector3 pos = new Vector3(xz.x, terrain.SampleHeight(xz.x, xz.y) + def.groundOffset, xz.y);

            GameObject go = def.prefab ? Instantiate(def.prefab, pos, Quaternion.identity, root) : BuildPlaceholder(def, pos);
            go.name = def.displayName;

            var intruder = go.GetComponent<Intruder>();
            if (!intruder) intruder = AddBehaviour(go, def.kind);
            if (def.prefab && !go.GetComponent<IntruderAnimatorDriver>() && go.GetComponentInChildren<Animator>())
                go.AddComponent<IntruderAnimatorDriver>();

            intruder.Init(def, grid, terrain);
            return true;
        }

        static Intruder AddBehaviour(GameObject go, IntruderKind kind)
        {
            switch (kind)
            {
                case IntruderKind.Gnawer: return go.AddComponent<GnawerIntruder>();
                default: return go.AddComponent<ArsonistIntruder>();
            }
        }

        GameObject BuildPlaceholder(IntruderDefinition def, Vector3 pos)
        {
            // Root di kaki (pivot = tanah), kapsul diangkat setengah tingginya.
            var holder = new GameObject("Intruder (placeholder)");
            holder.transform.SetParent(root, false);
            holder.transform.position = pos;

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(holder.transform, false);
            float s = def.placeholderScale * 0.8f;
            body.transform.localScale = Vector3.one * s;
            body.transform.localPosition = Vector3.up * s;      // tinggi kapsul default = 2 * scale
            body.GetComponent<Renderer>().material.color = def.placeholderColor;
            return holder;
        }
    }
}
