using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Membuat daftar petak hex secara prosedural dari medan Terrain.
    /// Sebuah petak lolos bila: di dalam Terrain, di atas minTileHeight (air), cukup landai dan rata,
    /// tidak ada pohon Terrain di dalamnya, dan tidak ada collider rintangan (batu/props) di dalamnya.
    /// Hasil deterministik: medan yang sama selalu menghasilkan grid yang sama.
    public static class GridGenerator
    {
        static readonly Collider[] hits = new Collider[16];

        public static List<HexCoord> Generate(HexGrid grid, GameConfig cfg, TerrainHexBinder terrain)
        {
            Physics.SyncTransforms();

            float size = grid.TileSize;
            bool hasTerrain = terrain != null && terrain.HasTerrain;
            int R = cfg.gridRadius;
            float probeR = size * cfg.obstacleProbeFactor;

            // Titik sampel: pusat + cincin tengah + cincin sudut (sama dengan mesh overlay).
            var offsets = new Vector2[13];
            float inset = 1f - cfg.tileGap;
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.Deg2Rad * (60f * i - 30f);
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                offsets[1 + i] = d * (size * inset * 0.5f);
                offsets[7 + i] = d * (size * inset);
            }

            HashSet<HexCoord> treeBlocked = hasTerrain && cfg.treesBlockTiles ? CollectTreeBlocked(grid, terrain) : null;

            var accepted = new List<HexCoord>();
            var heights = new float[13];
            int total = 0, nOut = 0, nLow = 0, nSlope = 0, nStep = 0, nTree = 0, nObst = 0, nIso = 0, nCap = 0;

            for (int q = -R; q <= R; q++)
            {
                int r1 = Mathf.Max(-R, -q - R), r2 = Mathf.Min(R, -q + R);
                for (int r = r1; r <= r2; r++)
                {
                    total++;
                    var c = new HexCoord(q, r);
                    Vector2 xz = grid.CoordToWorldXZ(c);

                    bool outside = false;
                    float minH = float.MaxValue, maxH = float.MinValue, maxSlope = 0f;
                    for (int i = 0; i < 13; i++)
                    {
                        float x = xz.x + offsets[i].x, z = xz.y + offsets[i].y;
                        if (terrain != null && !terrain.Contains(x, z)) { outside = true; break; }
                        float h = terrain != null ? terrain.SampleHeight(x, z) : 0f;
                        heights[i] = h;
                        if (h < minH) minH = h;
                        if (h > maxH) maxH = h;
                        if (hasTerrain) maxSlope = Mathf.Max(maxSlope, terrain.SampleSteepness(x, z));
                    }

                    if (outside) { nOut++; continue; }
                    if (hasTerrain && minH < cfg.minTileHeight) { nLow++; continue; }
                    if (maxSlope > cfg.maxSlopeDegrees) { nSlope++; continue; }
                    if (maxH - minH > cfg.maxHeightVariation) { nStep++; continue; }
                    if (treeBlocked != null && treeBlocked.Contains(c)) { nTree++; continue; }
                    if (HasObstacle(xz, offsets, heights, probeR, cfg.obstacleMask)) { nObst++; continue; }
                    accepted.Add(c);
                }
            }

            if (cfg.removeIsolatedTiles && accepted.Count > 1)
            {
                var set = new HashSet<HexCoord>(accepted);
                accepted.RemoveAll(c =>
                {
                    for (int i = 0; i < 6; i++) if (set.Contains(c.Neighbor(i))) return false;
                    nIso++;
                    return true;
                });
            }

            if (cfg.maxTiles > 0 && accepted.Count > cfg.maxTiles)
            {
                accepted.Sort((a, b) =>
                    (grid.CoordToWorldXZ(a) - grid.Origin).sqrMagnitude.CompareTo(
                    (grid.CoordToWorldXZ(b) - grid.Origin).sqrMagnitude));
                nCap = accepted.Count - cfg.maxTiles;
                accepted.RemoveRange(cfg.maxTiles, nCap);
            }

            Debug.Log($"[SeasonsOfGrooves] Grid prosedural: {accepted.Count} petak dari {total} kandidat. Ditolak: " +
                      $"luar terrain {nOut}, terlalu rendah {nLow}, miring {nSlope}, tidak rata {nStep}, " +
                      $"pohon terrain {nTree}, rintangan {nObst}, terisolasi {nIso}, melebihi batas {nCap}.");
            if (accepted.Count == 0)
                Debug.LogError("[SeasonsOfGrooves] Tidak ada petak yang lolos. Longgarkan maxSlopeDegrees / maxHeightVariation, " +
                               "turunkan minTileHeight, atau pindahkan pusat grid ke area datar.");
            else if (total > 0 && nObst > total * 0.5f)
                Debug.LogWarning("[SeasonsOfGrooves] Banyak petak ditolak karena rintangan. Cek obstacleMask: " +
                                 "collider selain batu (mis. bidang air, trigger besar) juga dianggap rintangan.");
            return accepted;
        }

        static bool HasObstacle(Vector2 xz, Vector2[] offsets, float[] heights, float probeR, LayerMask mask)
        {
            for (int i = 0; i < offsets.Length; i++)
            {
                // Bola duduk di atas permukaan (dasar bola = tanah + 0,15 m) supaya tidak menjangkau ke bawah tanah.
                var p = new Vector3(xz.x + offsets[i].x, heights[i] + probeR + 0.15f, xz.y + offsets[i].y);
                int n = Physics.OverlapSphereNonAlloc(p, probeR, hits, mask, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                    if (!(hits[k] is TerrainCollider)) return true;
            }
            return false;
        }

        static HashSet<HexCoord> CollectTreeBlocked(HexGrid grid, TerrainHexBinder terrain)
        {
            var set = new HashSet<HexCoord>();
            float reach = grid.TileSize * 0.95f, reachSqr = reach * reach;
            foreach (var p in terrain.TreeWorldPositions())
            {
                var c0 = grid.WorldToCoord(p.x, p.z);
                Block(set, grid, c0, p, reachSqr);
                for (int i = 0; i < 6; i++) Block(set, grid, c0.Neighbor(i), p, reachSqr);
            }
            return set;
        }

        static void Block(HashSet<HexCoord> set, HexGrid grid, HexCoord c, Vector3 p, float reachSqr)
        {
            Vector2 cc = grid.CoordToWorldXZ(c);
            float dx = p.x - cc.x, dz = p.z - cc.y;
            if (dx * dx + dz * dz <= reachSqr) set.Add(c);
        }
    }
}
