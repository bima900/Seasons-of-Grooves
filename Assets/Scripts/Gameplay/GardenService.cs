using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Aturan main di satu tempat: apa yang boleh dilakukan pada sebuah petak.
    /// Penanam (atau UI/AI lain) cukup memanggil metode di sini.
    public class GardenService : MonoBehaviour
    {
        HexGrid grid;
        GameConfig cfg;
        GameClock clock;
        SeasonManager seasons;
        WeatherSystem weather;
        GameObject firePrefab;
        GameObject[] visualPrefabs;     // 4 tahap, sudah memakai prefab cadangan; null = pohon placeholder
        Transform treeRoot;

        public event System.Action<TreeActor, TreeDeathCause> TreeDied;
        public event System.Action<TreeActor> TreePlanted;
        /// Semua pohon dihapus sekaligus (saat memuat save).
        public event System.Action TreesCleared;

        /// stagePrefabs = prefab per tahap (Benih, Tunas, Muda, Dewasa); slot kosong memakai fallbackTree
        /// (prefab tunggal lama), lalu tahap terdekat. Semua kosong = pohon placeholder.
        public void Init(GameConfig config, HexGrid hexGrid, GameClock gameClock, SeasonManager seasonManager,
                         WeatherSystem weatherSystem, GameObject fallbackTree, GameObject[] stagePrefabs, GameObject fireEffect)
        {
            cfg = config; grid = hexGrid; clock = gameClock; seasons = seasonManager; weather = weatherSystem;
            firePrefab = fireEffect;
            treeRoot = new GameObject("Trees").transform;
            treeRoot.SetParent(transform, false);

            var resolved = new GameObject[4];
            bool any = false;
            for (int i = 0; i < 4; i++)
            {
                GameObject p = stagePrefabs != null && i < stagePrefabs.Length ? stagePrefabs[i] : null;
                resolved[i] = p ? p : fallbackTree;
                if (resolved[i]) any = true;
            }
            visualPrefabs = any ? resolved : null;
        }

        public bool CanClear(HexTile t) => t != null && (t.state == TileState.Overgrown || t.state == TileState.Residue);
        public bool CanPlant(HexTile t) => t != null && t.state == TileState.Clear;
        public bool CanWater(HexTile t) => t != null && t.IsBurning;

        public bool Clear(HexTile t)
        {
            if (!CanClear(t)) return false;
            grid.SetState(t, TileState.Clear);
            return true;
        }

        public TreeActor Plant(HexTile t)
        {
            if (!CanPlant(t)) return null;
            t.treeSeed = Random.Range(int.MinValue, int.MaxValue);   // offset, putaran, skala acak baru tiap penanaman
            return SpawnTree(t);
        }

        /// Membuat pohon di petak lalu memulihkan keadaannya dari save (tanpa syarat CanPlant).
        /// t.treeSeed harus sudah diisi dari save supaya posisi pohon sama persis.
        public TreeActor RestoreTree(HexTile t, TreeSave data)
        {
            if (t == null || t.tree != null) return null;
            var a = SpawnTree(t);
            a.Restore(data);
            return a;
        }

        /// Hapus semua pohon sekarang (dipakai saat memuat save).
        public void ClearAllTrees()
        {
            foreach (var t in grid.Tiles)
            {
                var a = t.tree;
                if (a == null) continue;
                a.Died -= OnTreeDied;
                a.BurningChanged -= OnBurningChanged;
                TreeActor.Burning.Remove(a);
                t.tree = null;
                Destroy(a.gameObject);
            }
            TreesCleared?.Invoke();
        }

        TreeActor SpawnTree(HexTile t)
        {
            // Variasi deterministik dari seed petak: offset di dalam petak, putaran, dan skala.
            var rng = new System.Random(t.treeSeed);
            float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float rad = Mathf.Sqrt((float)rng.NextDouble()) * cfg.treeOffsetFactor * grid.TileSize;
            float x = t.center.x + Mathf.Cos(ang) * rad, z = t.center.z + Mathf.Sin(ang) * rad;
            var pos = new Vector3(x, grid.GroundHeight(x, z), z);
            float yaw = (float)(rng.NextDouble() * 360.0);
            float scale = Mathf.Lerp(1f - cfg.treeScaleJitter, 1f + cfg.treeScaleJitter, (float)rng.NextDouble());

            var go = new GameObject($"Tree {t.coord}");
            go.transform.SetParent(treeRoot, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (visualPrefabs == null) BuildPlaceholderChildren(go.transform);

            var actor = go.AddComponent<TreeActor>();
            t.tree = actor;
            grid.SetState(t, TileState.Planted);
            actor.Init(t, cfg, clock, seasons, weather, firePrefab, visualPrefabs, scale);
            actor.Died += OnTreeDied;
            actor.BurningChanged += OnBurningChanged;
            TreePlanted?.Invoke(actor);
            return actor;
        }

        /// Satu sapuan hujan: kurangi meter api. Saat hujan, sapuan lebih efektif. Return true kalau api padam.
        public bool ApplyWater(HexTile t)
        {
            if (!CanWater(t)) return false;
            float mult = weather != null ? weather.ExtinguishMultiplier : 1f;
            return t.tree.ApplyWater(cfg.waterPerStroke * mult);
        }

        void OnBurningChanged(TreeActor a) => grid.RefreshVisual(a.Tile);   // murah: hanya warna overlay

        void OnTreeDied(TreeActor a, TreeDeathCause cause)
        {
            a.Died -= OnTreeDied;
            a.BurningChanged -= OnBurningChanged;
            HexTile t = a.Tile;
            t.tree = null;
            Destroy(a.gameObject);
            grid.SetState(t, TileState.Residue);      // abu / tunggul / sisa: harus dibersihkan sebelum tanam lagi
            TreeDied?.Invoke(a, cause);
        }

        void BuildPlaceholderChildren(Transform root)
        {
            Transform Part(PrimitiveType type, Vector3 localPos, Vector3 scale, Color c, Material shared = null)
            {
                var p = GameObject.CreatePrimitive(type);
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(root, false);
                p.transform.localPosition = localPos;
                p.transform.localScale = scale;
                var r = p.GetComponent<Renderer>();
                if (shared) r.sharedMaterial = shared; else r.material.color = c;
                return p.transform;
            }
            Part(PrimitiveType.Cylinder, new Vector3(0f, 1f, 0f), new Vector3(0.35f, 1f, 0.35f), new Color(0.4f, 0.27f, 0.15f));

            // Tajuk memakai shader LeafFill (daun hilang dari bawah saat musim gugur). Tanpa shader: warna biasa.
            var green = new Color(0.2f, 0.6f, 0.2f);
            Part(PrimitiveType.Sphere, new Vector3(0f, 2.6f, 0f), Vector3.one * 2.2f, green,
                 LeafCoverGlobals.PlaceholderCrownMaterial(green));
        }
    }
}
