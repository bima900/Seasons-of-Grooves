using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    public enum DecorKind { Bush, Flower }

    /// Dekorasi placeholder prosedural (dipakai kalau slot prefab kosong), lengkap dengan LODGroup:
    ///   LOD0 = mesh 3D sederhana, LOD1 = billboard 64 px, LOD2 = billboard 16 px, lalu di-cull.
    /// Pola yang sama dipakai untuk prefab buatan sendiri.
    public static class DecorPlaceholders
    {
        static Mesh sphereMesh, cylinderMesh;
        static Material defaultMat;
        static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
        static readonly Dictionary<(Color, bool, int), Sprite> sprites = new Dictionary<(Color, bool, int), Sprite>();

        static readonly Color[] FlowerColors =
        {
            new Color(1f, 0.85f, 0.3f), new Color(1f, 0.55f, 0.7f),
            new Color(0.8f, 0.6f, 1f), new Color(1f, 1f, 1f)
        };
        static readonly Color StemGreen = new Color(0.25f, 0.55f, 0.2f);
        static readonly Color BushA = new Color(0.22f, 0.5f, 0.2f), BushB = new Color(0.35f, 0.6f, 0.25f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            sphereMesh = null; cylinderMesh = null; defaultMat = null;
            mats.Clear(); sprites.Clear();
        }

        public static GameObject Create(DecorKind kind, System.Random rng)
        {
            EnsureAssets();
            bool bush = kind == DecorKind.Bush;
            var root = new GameObject(bush ? "Bush (placeholder)" : "Flower (placeholder)");
            Color c = bush ? Color.Lerp(BushA, BushB, (float)rng.NextDouble())
                           : FlowerColors[rng.Next(FlowerColors.Length)];

            // LOD0: mesh 3D sederhana
            var lod0 = new GameObject("LOD0").transform;
            lod0.SetParent(root.transform, false);
            var r0 = new List<Renderer>();
            if (bush)
                r0.Add(Part(lod0, sphereMesh, Mat(c), new Vector3(0f, 0.35f, 0f), new Vector3(0.9f, 0.7f, 0.9f)));
            else
            {
                r0.Add(Part(lod0, cylinderMesh, Mat(StemGreen), new Vector3(0f, 0.2f, 0f), new Vector3(0.04f, 0.2f, 0.04f)));
                r0.Add(Part(lod0, sphereMesh, Mat(c), new Vector3(0f, 0.45f, 0f), Vector3.one * 0.18f));
            }

            // LOD1 / LOD2: billboard 2D
            float scale = bush ? 1f : 0.75f;
            var s1 = Billboard(root.transform, "LOD1", GetSprite(c, !bush, 64), scale);
            var s2 = Billboard(root.transform, "LOD2", GetSprite(c, !bush, 16), scale);

            var lg = root.AddComponent<LODGroup>();
            float[] th = bush ? new[] { 0.12f, 0.04f, 0.012f } : new[] { 0.06f, 0.02f, 0.007f };
            lg.SetLODs(new[]
            {
                new LOD(th[0], r0.ToArray()),
                new LOD(th[1], new Renderer[] { s1 }),
                new LOD(th[2], new Renderer[] { s2 }),
            });
            lg.RecalculateBounds();
            return root;
        }

        // ------------------------------------------------------------ helper
        static void EnsureAssets()
        {
            if (sphereMesh && cylinderMesh && defaultMat) return;
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphereMesh = s.GetComponent<MeshFilter>().sharedMesh;
            defaultMat = s.GetComponent<Renderer>().sharedMaterial;
            Object.Destroy(s);
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinderMesh = c.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(c);
        }

        static Material Mat(Color c)
        {
            if (!mats.TryGetValue(c, out var m) || !m)
            {
                m = new Material(defaultMat) { color = c, enableInstancing = true, hideFlags = HideFlags.HideAndDontSave };
                mats[c] = m;
            }
            return m;
        }

        static MeshRenderer Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject("Mesh");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mr;
        }

        static SpriteRenderer Billboard(Transform parent, string name, Sprite sprite, float scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            go.AddComponent<BillboardFacer>();
            return sr;
        }

        /// Sprite 1x1 m, pivot tengah-bawah. size = resolusi tekstur (64 = LOD1, 16 = LOD2).
        static Sprite GetSprite(Color c, bool flower, int size)
        {
            var key = (c, flower, size);
            if (sprites.TryGetValue(key, out var cached) && cached) return cached;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = size >= 32 ? FilterMode.Bilinear : FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;   // -1..1
                    float ny = (y + 0.5f) / size;             // 0..1 dari bawah
                    Color col = new Color(0f, 0f, 0f, 0f);
                    if (flower)
                    {
                        if (Mathf.Abs(nx) < 0.05f && ny < 0.55f) col = StemGreen;
                        float d = Mathf.Sqrt(nx * nx + 4f * (ny - 0.68f) * (ny - 0.68f));
                        if (d < 0.3f) col = d < 0.1f ? new Color(1f, 0.9f, 0.3f) : c;
                    }
                    else
                    {
                        float e = nx * nx / 0.81f + (ny - 0.4f) * (ny - 0.4f) / 0.16f;
                        if (e <= 1f)
                            col = Color.Lerp(new Color(c.r * 0.7f, c.g * 0.7f, c.b * 0.7f, 1f), new Color(c.r, c.g, c.b, 1f),
                                             Mathf.Clamp01(ny / 0.8f));
                    }
                    px[y * size + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0f), size);
            sp.hideFlags = HideFlags.HideAndDontSave;
            sprites[key] = sp;
            return sp;
        }
    }
}
