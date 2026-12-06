using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Grid hexagonal (bentuk keseluruhan juga hexagon). Pointy-top, koordinat aksial.
    /// Tidak tahu apa-apa soal gameplay: hanya geometri, state petak, dan visual overlay/props.
    public class HexGrid : MonoBehaviour
    {
        const float Sqrt3 = 1.7320508f;

        public GameConfig Config { get; private set; }
        public int Radius { get; private set; }
        /// Circumradius petak (pusat -> sudut) dalam meter.
        public float TileSize { get; private set; }
        /// Pusat grid di bidang XZ dunia.
        public Vector2 Origin { get; private set; }
        /// Jari-jari kasar seluruh grid dalam meter (untuk spawn / despawn / kamera).
        public float WorldRadius { get; private set; }
        /// Petak terdekat ke Origin (titik mulai roh dan fokus kamera). null kalau tidak ada petak yang lolos.
        public HexTile AnchorTile { get; private set; }
        public Vector3 AnchorPosition => AnchorTile != null
            ? AnchorTile.center
            : new Vector3(Origin.x, terrain != null ? terrain.SampleHeight(Origin.x, Origin.y) : 0f, Origin.y);

        public IReadOnlyCollection<HexTile> Tiles => tiles.Values;
        public event System.Action<HexTile> TileChanged;

        readonly Dictionary<HexCoord, HexTile> tiles = new Dictionary<HexCoord, HexTile>();
        readonly Dictionary<HexTile, Mesh> overlays = new Dictionary<HexTile, Mesh>();
        readonly Dictionary<HexTile, GameObject> props = new Dictionary<HexTile, GameObject>();

        TerrainHexBinder terrain;
        Material overlayMaterial;
        GameObject[] overgrownPrefabs;
        GameObject residuePrefab;
        Transform overlayRoot, propRoot;
        static readonly Color[] colorBuf = new Color[13];
        HexTile hover;

        // ------------------------------------------------------------ build
        public void Build(GameConfig cfg, TerrainHexBinder terrainBinder, Vector2 originXZ,
                          Material overlayMat, GameObject[] overgrownProps, GameObject residueProp)
        {
            Config = cfg; terrain = terrainBinder; Origin = originXZ;
            Radius = cfg.gridRadius; TileSize = cfg.tileSize;
            overlayMaterial = overlayMat; overgrownPrefabs = overgrownProps; residuePrefab = residueProp;

            overlayRoot = new GameObject("Tile Overlays").transform; overlayRoot.SetParent(transform, false);
            propRoot = new GameObject("Tile Props").transform; propRoot.SetParent(transform, false);

            // Grid prosedural: hanya petak yang datar, di atas air, dan bebas rintangan (lihat GridGenerator).
            var coords = GridGenerator.Generate(this, cfg, terrain);
            float anchorSqr = float.MaxValue, maxDist = 0f;
            foreach (var c in coords)
            {
                var t = new HexTile(c);
                Vector2 xz = CoordToWorldXZ(c);
                float y = terrain != null ? terrain.SampleHeight(xz.x, xz.y) : 0f;
                t.center = new Vector3(xz.x, y, xz.y);
                t.state = TileState.Overgrown;
                tiles.Add(c, t);

                float sqr = (xz - Origin).sqrMagnitude;
                if (sqr < anchorSqr) { anchorSqr = sqr; AnchorTile = t; }
                maxDist = Mathf.Max(maxDist, Mathf.Sqrt(sqr));
            }
            WorldRadius = tiles.Count > 0 ? maxDist + TileSize : cfg.gridRadius * TileSize * Sqrt3 * 0.5f + TileSize;

            if (AnchorTile != null)
                foreach (var t in tiles.Values)
                    if (HexCoord.Distance(t.coord, AnchorTile.coord) <= cfg.startClearRadius) t.state = TileState.Clear;

            if (terrain != null && terrain.HasTerrain && cfg.flattenTerrain && tiles.Count > 0)
                terrain.FlattenToGrid(this, cfg);

            if (cfg.showOverlay) BuildOverlays();
            foreach (var t in tiles.Values) ApplyState(t);
        }
        // ------------------------------------------------------------ geometri
        public Vector2 CoordToWorldXZ(HexCoord c) =>
            new Vector2(Origin.x + TileSize * Sqrt3 * (c.q + c.r * 0.5f),
                        Origin.y + TileSize * 1.5f * c.r);

        public HexCoord WorldToCoord(float x, float z)
        {
            float px = x - Origin.x, pz = z - Origin.y;
            float fq = (Sqrt3 / 3f * px - 1f / 3f * pz) / TileSize;
            float fr = (2f / 3f * pz) / TileSize;
            return HexCoord.Round(fq, fr);
        }

        /// 0 di pusat petak, 1 tepat di tepi hexagon, >1 di luar.
        public float NormalizedHexDistance(float dx, float dz)
        {
            float ax = Mathf.Abs(dx), az = Mathf.Abs(dz);
            return Mathf.Max(ax / (TileSize * 0.8660254f), (ax + Sqrt3 * az) / (Sqrt3 * TileSize));
        }

        public bool TryGetTile(HexCoord c, out HexTile tile) => tiles.TryGetValue(c, out tile);

        public HexTile GetTileAtWorld(Vector3 p) =>
            tiles.TryGetValue(WorldToCoord(p.x, p.z), out var t) ? t : null;

        public IEnumerable<HexTile> Neighbors(HexTile t)
        {
            for (int i = 0; i < 6; i++)
                if (tiles.TryGetValue(t.coord.Neighbor(i), out var n)) yield return n;
        }

        // ------------------------------------------------------------ state
        public void SetState(HexTile t, TileState s)
        {
            t.state = s;
            ApplyState(t);
            TileChanged?.Invoke(t);
        }

        /// Dipanggil saat state petak berubah: warna overlay + props + cat terrain.
        void ApplyState(HexTile t)
        {
            UpdateOverlayColor(t);
            UpdateProp(t);
            if (terrain != null) terrain.PaintTile(this, t, Config.LayerFor(t.state));
        }

        /// Murah: hanya warna overlay. Dipakai saat pohon mulai/berhenti terbakar (state tidak berubah),
        /// supaya props tidak di-spawn ulang dan terrain tidak di-cat ulang.
        public void RefreshVisual(HexTile t) => UpdateOverlayColor(t);

        /// Sorot petak di bawah kursor (null = tidak ada). Murah: hanya warna overlay dua petak.
        public void SetHover(HexTile t)
        {
            if (t == hover) return;
            var old = hover;
            hover = t;
            if (old != null) UpdateOverlayColor(old);
            if (t != null) UpdateOverlayColor(t);
        }

        /// Tinggi permukaan di titik dunia (Terrain bila ada, selain itu 0).
        public float GroundHeight(float x, float z) => terrain != null ? terrain.SampleHeight(x, z) : 0f;

        // ------------------------------------------------------------ props (semak / sisa pohon)
        void UpdateProp(HexTile t)
        {
            if (props.TryGetValue(t, out var old) && old) Destroy(old);
            props.Remove(t);

            GameObject prefab = null;
            if (t.state == TileState.Overgrown && overgrownPrefabs != null && overgrownPrefabs.Length > 0)
                prefab = overgrownPrefabs[Random.Range(0, overgrownPrefabs.Length)];
            else if (t.state == TileState.Residue)
                prefab = residuePrefab;
            if (!prefab) return;

            var go = Instantiate(prefab, t.center, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), propRoot);
            props[t] = go;
        }

        // ------------------------------------------------------------ overlay (hex menempel di terrain)
        void BuildOverlays()
        {
            if (!overlayMaterial)
            {
                // Sprites/Default mendukung vertex color + transparansi tanpa setup tambahan di URP.
                var sh = Shader.Find("Sprites/Default");
                overlayMaterial = new Material(sh) { name = "HexOverlay (runtime)" };
            }

            foreach (var t in tiles.Values)
            {
                var mesh = BuildTileMesh(t);
                overlays[t] = mesh;
                var go = new GameObject($"Hex {t.coord}");
                go.transform.SetParent(overlayRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = overlayMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        /// Mesh 13 titik (pusat + cincin tengah + cincin sudut) yang tiap titiknya
        /// di-sample ke tinggi terrain, sehingga overlay mengikuti kontur.
        Mesh BuildTileMesh(HexTile t)
        {
            float inset = 1f - Config.tileGap;
            var pos2 = new Vector2[13];
            pos2[0] = Vector2.zero;
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.Deg2Rad * (60f * i - 30f);           // sudut pointy-top
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                pos2[1 + i] = dir * (TileSize * inset * 0.5f);       // cincin tengah
                pos2[7 + i] = dir * (TileSize * inset);              // cincin sudut
            }

            var verts = new Vector3[13];
            for (int i = 0; i < 13; i++)
            {
                float wx = t.center.x + pos2[i].x, wz = t.center.z + pos2[i].y;
                float y = terrain != null ? terrain.SampleHeight(wx, wz) : t.center.y;
                verts[i] = new Vector3(wx, y + Config.overlayLift, wz);
            }

            var tris = new List<int>(36 * 3);
            void Tri(int a, int b, int c)
            {
                // pastikan menghadap atas (Unity: front face = searah jarum jam dari depan)
                Vector2 ab = pos2[b] - pos2[a], ac = pos2[c] - pos2[a];
                float crossY = -(ab.x * ac.y - ab.y * ac.x);
                if (crossY < 0f) { tris.Add(a); tris.Add(c); tris.Add(b); }
                else { tris.Add(a); tris.Add(b); tris.Add(c); }
            }
            for (int i = 0; i < 6; i++)
            {
                int n = (i + 1) % 6;
                Tri(0, 1 + i, 1 + n);
                Tri(1 + i, 7 + i, 7 + n);
                Tri(1 + i, 7 + n, 1 + n);
            }

            // Verts sudah di world-space; objek overlay berada di origin dunia.
            var mesh = new Mesh { name = $"Hex {t.coord}" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            var colors = new Color[13];
            mesh.colors = colors;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void UpdateOverlayColor(HexTile t)
        {
            if (!overlays.TryGetValue(t, out var mesh)) return;
            Color c = t.IsBurning ? Config.colorBurning : Config.ColorFor(t.state);
            if (t == hover) { c = Color.Lerp(c, Color.white, 0.45f); c.a = Mathf.Max(c.a, 0.5f); }
            for (int i = 0; i < 13; i++) colorBuf[i] = c;
            mesh.colors = colorBuf;   // setter menyalin array, buffer aman dipakai ulang
        }
    }
}
