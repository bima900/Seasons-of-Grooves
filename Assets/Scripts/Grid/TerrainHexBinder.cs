using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Jembatan antara grid hex dan Unity Terrain. Semua akses Terrain lewat sini
    /// supaya HexGrid/gameplay tidak bergantung langsung pada Terrain API.
    ///  - SampleHeight / Raycast / batas terrain
    ///  - FlattenToGrid: meratakan terrain di bawah tiap hex (plateau + tepi landai)
    ///  - PaintTile: mewarnai splatmap sesuai state petak (opsional, butuh Terrain Layers)
    public class TerrainHexBinder : MonoBehaviour
    {
        Terrain terrain;
        TerrainCollider terrainCollider;
        float fallbackY;

        public bool HasTerrain => terrain != null;

        public void Init(GameConfig cfg, Terrain explicitTerrain)
        {
            terrain = explicitTerrain ? explicitTerrain : Terrain.activeTerrain;
            if (!terrain)
            {
                Debug.LogWarning("[SeasonsOfGrooves] Tidak ada Terrain di scene. Grid memakai bidang datar y=0.");
                return;
            }

            terrainCollider = terrain.GetComponent<TerrainCollider>();

            // PENTING: TerrainData adalah asset. Mengubahnya saat Play Mode akan
            // MENIMPA asset aslinya di editor. Klon dulu supaya asset aman.
            if (cfg.cloneTerrainData)
            {
                var clone = Instantiate(terrain.terrainData);
                clone.name = terrain.terrainData.name + " (runtime)";
                terrain.terrainData = clone;
                if (terrainCollider) terrainCollider.terrainData = clone;
            }
        }

        /// Pusat terrain pada bidang XZ (default posisi grid).
        public Vector2 CenterXZ
        {
            get
            {
                if (!terrain) return Vector2.zero;
                Vector3 p = terrain.transform.position, s = terrain.terrainData.size;
                return new Vector2(p.x + s.x * 0.5f, p.z + s.z * 0.5f);
            }
        }

        public float SampleHeight(float x, float z) =>
            terrain ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : fallbackY;

        public bool Contains(float x, float z)
        {
            if (!terrain) return true;
            Vector3 p = terrain.transform.position, s = terrain.terrainData.size;
            return x >= p.x && x <= p.x + s.x && z >= p.z && z <= p.z + s.z;
        }

        public Vector2 ClampToBounds(Vector2 xz, float margin)
        {
            if (!terrain) return xz;
            Vector3 p = terrain.transform.position, s = terrain.terrainData.size;
            return new Vector2(Mathf.Clamp(xz.x, p.x + margin, p.x + s.x - margin),
                               Mathf.Clamp(xz.y, p.z + margin, p.z + s.z - margin));
        }

        /// Raycast kursor ke terrain (fallback: bidang datar). Hanya ke collider terrain,
        /// jadi pohon / objek lain tidak menghalangi klik.
        public bool Raycast(Ray ray, out Vector3 point)
        {
            if (terrainCollider && terrainCollider.Raycast(ray, out RaycastHit hit, 5000f))
            {
                point = hit.point; return true;
            }
            var plane = new Plane(Vector3.up, new Vector3(0f, fallbackY, 0f));
            if (plane.Raycast(ray, out float d)) { point = ray.GetPoint(d); return true; }
            point = default; return false;
        }

        public void WarnIfOutside(HexGrid grid)
        {
            float e = grid.WorldRadius;
            Vector2 o = grid.Origin;
            if (!Contains(o.x - e, o.y - e) || !Contains(o.x + e, o.y + e))
                Debug.LogWarning("[SeasonsOfGrooves] Grid melebihi batas Terrain. Kecilkan gridRadius/tileSize " +
                                 "atau perbesar Terrain; petak di luar batas tidak ikut diratakan.");
        }

        /// Kemiringan permukaan (derajat) di titik dunia.
        public float SampleSteepness(float x, float z)
        {
            if (!terrain) return 0f;
            var td = terrain.terrainData; Vector3 tp = terrain.transform.position, ts = td.size;
            return td.GetSteepness(Mathf.Clamp01((x - tp.x) / ts.x), Mathf.Clamp01((z - tp.z) / ts.z));
        }

        /// Posisi dunia semua pohon yang dicat di Terrain (TreeInstance).
        public System.Collections.Generic.IEnumerable<Vector3> TreeWorldPositions()
        {
            if (!terrain) yield break;
            var td = terrain.terrainData; Vector3 tp = terrain.transform.position, ts = td.size;
            foreach (var t in td.treeInstances) yield return tp + Vector3.Scale(t.position, ts);
        }

        // ------------------------------------------------------------ flatten
        /// Meratakan heightmap di bawah tiap petak ke tinggi pusat petak.
        /// Dihitung dari heightmap ASLI dalam satu pass (hasil tidak bergantung urutan petak).
        /// edgeBlend: lebar zona landai di dalam tepi hex; di tepi, tinggi kembali ke terrain asli
        /// sehingga petak bertetangga menyambung tanpa celah.
        public void FlattenToGrid(HexGrid grid, GameConfig cfg)
        {
            if (!terrain) return;
            var td = terrain.terrainData;
            Vector3 tp = terrain.transform.position, ts = td.size;
            int res = td.heightmapResolution;

            float extent = grid.WorldRadius + 1f;
            Vector2 c = grid.Origin;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((c.x - extent - tp.x) / ts.x * (res - 1)), 0, res - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((c.x + extent - tp.x) / ts.x * (res - 1)), 0, res - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt((c.y - extent - tp.z) / ts.z * (res - 1)), 0, res - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt((c.y + extent - tp.z) / ts.z * (res - 1)), 0, res - 1);
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            if (w < 2 || h < 2) return;

            float[,] heights = td.GetHeights(x0, y0, w, h);   // [y, x]
            for (int j = 0; j < h; j++)
            {
                float wz = tp.z + (y0 + j) / (float)(res - 1) * ts.z;
                for (int i = 0; i < w; i++)
                {
                    float wx = tp.x + (x0 + i) / (float)(res - 1) * ts.x;
                    HexCoord coord = grid.WorldToCoord(wx, wz);
                    if (!grid.TryGetTile(coord, out var tile)) continue;

                    Vector2 tc = grid.CoordToWorldXZ(coord);
                    float d = grid.NormalizedHexDistance(wx - tc.x, wz - tc.y);
                    float weight = cfg.edgeBlend <= 0.001f
                        ? 1f
                        : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - cfg.edgeBlend, 1f, d));

                    float target = Mathf.Clamp01((tile.center.y - tp.y) / ts.y);
                    heights[j, i] = Mathf.Lerp(heights[j, i], target, weight);
                }
            }
            td.SetHeights(x0, y0, heights);
        }

        // ------------------------------------------------------------ splatmap
        /// Mewarnai splatmap di bawah satu petak dengan Terrain Layer index `layer`.
        /// layer < 0 atau di luar jumlah layer terrain = dilewati (aman).
        public void PaintTile(HexGrid grid, HexTile tile, int layer)
        {
            if (!terrain || layer < 0) return;
            var td = terrain.terrainData;
            if (layer >= td.alphamapLayers) return;

            int res = td.alphamapResolution;
            Vector3 tp = terrain.transform.position, ts = td.size;
            float R = grid.TileSize;
            Vector2 c = grid.CoordToWorldXZ(tile.coord);

            int x0 = Mathf.Clamp(Mathf.FloorToInt((c.x - R - tp.x) / ts.x * res), 0, res - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((c.x + R - tp.x) / ts.x * res), 0, res - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt((c.y - R - tp.z) / ts.z * res), 0, res - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt((c.y + R - tp.z) / ts.z * res), 0, res - 1);
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            if (w < 1 || h < 1) return;

            float[,,] a = td.GetAlphamaps(x0, y0, w, h);       // [y, x, layer]
            int layers = a.GetLength(2);
            for (int j = 0; j < h; j++)
            {
                float wz = tp.z + (y0 + j + 0.5f) / res * ts.z;
                for (int i = 0; i < w; i++)
                {
                    float wx = tp.x + (x0 + i + 0.5f) / res * ts.x;
                    if (grid.WorldToCoord(wx, wz) != tile.coord) continue;
                    for (int l = 0; l < layers; l++) a[j, i, l] = l == layer ? 1f : 0f;
                }
            }
            td.SetAlphamaps(x0, y0, a);
        }
    }
}
