using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Dekorasi (semak & bunga) di dalam petak.
    ///  - Muncul saat pohon di petak mencapai tahap decorFromStage (default 2 = Muda/remaja).
    ///  - TETAP ada setelah pohon gugur, ditebang, atau petak disapu/ditanam ulang.
    ///  - HILANG hanya saat petak terkena api (pohonnya menyala). Tidak tumbuh lagi sebelum pohon
    ///    berikutnya mencapai tahap itu.
    /// Prefab dekorasi sebaiknya ber-LODGroup: LOD0 mesh 3D sederhana, LOD1 dan LOD2 billboard 2D.
    /// SpriteRenderer pada prefab otomatis diberi BillboardFacer. Slot kosong = placeholder prosedural.
    public class DecorationService : MonoBehaviour
    {
        GameConfig cfg;
        HexGrid grid;
        TerrainHexBinder terrain;
        GardenService garden;
        GameObject[] bushPrefabs, flowerPrefabs;
        Transform root;
        readonly Dictionary<HexTile, List<GameObject>> decor = new Dictionary<HexTile, List<GameObject>>();

        public int TilesWithDecor => decor.Count;

        public void Init(GameConfig config, HexGrid hexGrid, TerrainHexBinder terrainBinder, GardenService gardenService,
                         GameObject[] bushes, GameObject[] flowers)
        {
            cfg = config; grid = hexGrid; terrain = terrainBinder; garden = gardenService;
            bushPrefabs = bushes; flowerPrefabs = flowers;
            root = new GameObject("Decorations").transform;
            root.SetParent(transform, false);
            garden.TreePlanted += OnTreePlanted;
            garden.TreeDied += OnTreeDied;
            garden.TreesCleared += ClearAll;
        }

        void OnDestroy()
        {
            if (garden) { garden.TreePlanted -= OnTreePlanted; garden.TreeDied -= OnTreeDied; garden.TreesCleared -= ClearAll; }
        }

        // ------------------------------------------------------------ event pohon
        void OnTreePlanted(TreeActor a)
        {
            a.StageChanged += OnStageChanged;
            a.BurningChanged += OnBurningChanged;
            if (a.Stage >= cfg.decorFromStage) EnsureDecor(a.Tile);
        }

        void OnTreeDied(TreeActor a, TreeDeathCause cause)
        {
            a.StageChanged -= OnStageChanged;
            a.BurningChanged -= OnBurningChanged;
            // Dekorasi tidak ikut hilang; hanya api yang menghapusnya (sudah ditangani saat pohon menyala).
        }

        void OnStageChanged(TreeActor a, int stage)
        {
            if (stage >= cfg.decorFromStage) EnsureDecor(a.Tile);
        }

        void OnBurningChanged(TreeActor a)
        {
            if (a.IsBurning) BurnDecor(a.Tile);
        }

        // ------------------------------------------------------------ API
        public void EnsureDecor(HexTile t)
        {
            if (t == null || t.hasDecor) return;
            t.hasDecor = true;
            t.decorSeed = Random.Range(int.MinValue, int.MaxValue);
            Spawn(t);
        }

        /// Bangun ulang dekorasi dari seed (untuk load game).
        public void Restore(HexTile t)
        {
            if (t == null || !t.hasDecor || decor.ContainsKey(t)) return;
            Spawn(t);
        }

        public void BurnDecor(HexTile t)
        {
            if (t == null || !t.hasDecor) return;
            t.hasDecor = false;
            if (decor.TryGetValue(t, out var list))
            {
                decor.Remove(t);
                StartCoroutine(BurnAway(list));
            }
        }

        /// Hapus semua dekorasi (saat memuat save). Penanda hasDecor petak direset; save yang mengisinya lagi.
        public void ClearAll()
        {
            foreach (var kv in decor)
            {
                foreach (var go in kv.Value) if (go) Destroy(go);
                kv.Key.hasDecor = false;
            }
            decor.Clear();
        }

        // ------------------------------------------------------------ spawn
        void Spawn(HexTile t)
        {
            var rng = new System.Random(t.decorSeed);
            var list = new List<GameObject>();
            var placed = new List<Vector2>();
            int bushes = rng.Next(cfg.bushMin, Mathf.Max(cfg.bushMin, cfg.bushMax) + 1);
            int flowers = rng.Next(cfg.flowerMin, Mathf.Max(cfg.flowerMin, cfg.flowerMax) + 1);
            for (int i = 0; i < bushes; i++) Place(t, DecorKind.Bush, rng, placed, list);
            for (int i = 0; i < flowers; i++) Place(t, DecorKind.Flower, rng, placed, list);
            decor[t] = list;
        }

        void Place(HexTile t, DecorKind kind, System.Random rng, List<Vector2> placed, List<GameObject> list)
        {
            float size = grid.TileSize;
            float rMin = size * cfg.decorInnerFactor, rMax = Mathf.Max(rMin + 0.1f, size * cfg.decorOuterFactor);
            float minSqr = cfg.decorSpacing * cfg.decorSpacing;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                float rad = Mathf.Sqrt(Mathf.Lerp(rMin * rMin, rMax * rMax, (float)rng.NextDouble()));
                var p = new Vector2(t.center.x + Mathf.Cos(ang) * rad, t.center.z + Mathf.Sin(ang) * rad);

                bool ok = true;
                foreach (var q in placed) if ((q - p).sqrMagnitude < minSqr) { ok = false; break; }
                if (!ok) continue;

                placed.Add(p);
                list.Add(SpawnOne(kind, p, rng));
                return;
            }
        }

        GameObject SpawnOne(DecorKind kind, Vector2 p, System.Random rng)
        {
            GameObject[] pool = kind == DecorKind.Bush ? bushPrefabs : flowerPrefabs;
            GameObject prefab = pool != null && pool.Length > 0 ? pool[rng.Next(pool.Length)] : null;

            GameObject go;
            if (prefab)
            {
                go = Instantiate(prefab, root);
                foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
                    if (!sr.GetComponent<BillboardFacer>()) sr.gameObject.AddComponent<BillboardFacer>();
            }
            else
            {
                go = DecorPlaceholders.Create(kind, rng);
                go.transform.SetParent(root, false);
            }

            float y = terrain != null ? terrain.SampleHeight(p.x, p.y) : 0f;
            float yaw = (float)(rng.NextDouble() * 360.0);
            float scale = Mathf.Lerp(0.8f, 1.25f, (float)rng.NextDouble());
            go.transform.SetPositionAndRotation(new Vector3(p.x, y, p.y), Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale *= scale;
            return go;
        }

        IEnumerator BurnAway(List<GameObject> list)
        {
            var scales = new Vector3[list.Count];
            for (int i = 0; i < list.Count; i++) scales[i] = list[i] ? list[i].transform.localScale : Vector3.zero;
            const float dur = 0.5f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = 1f - t / dur;
                for (int i = 0; i < list.Count; i++) if (list[i]) list[i].transform.localScale = scales[i] * k;
                yield return null;
            }
            foreach (var go in list) if (go) Destroy(go);
        }
    }
}
