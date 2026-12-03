using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Daun berguguran dari pohon selama musim yang menggugurkan daun (SeasonProfile.leafCoverEnd turun,
    /// default: Autumn). Satu ParticleSystem bersama; tiap daun di-Emit dari tajuk pohon acak.
    /// Laju mengikuti jumlah pohon x leafFallRatePerTree x LeafShed01, dibatasi leafFallMaxPerSecond.
    public class LeafFallService : MonoBehaviour
    {
        GameConfig cfg;
        GameClock clock;
        SeasonManager seasons;
        GardenService garden;
        ParticleSystem ps;
        Material mat;
        float budget;
        readonly List<TreeActor> trees = new List<TreeActor>();

        static readonly Color[] Palette =
        {
            new Color(0.95f, 0.55f, 0.15f), new Color(0.95f, 0.75f, 0.2f),
            new Color(0.75f, 0.35f, 0.12f), new Color(0.6f, 0.4f, 0.15f)
        };

        public void Init(GameConfig config, GameClock gameClock, SeasonManager seasonManager, GardenService gardenService)
        {
            cfg = config; clock = gameClock; seasons = seasonManager; garden = gardenService;
            Build();
            garden.TreePlanted += OnPlanted;
            garden.TreeDied += OnDied;
            garden.TreesCleared += OnCleared;
        }

        void OnDestroy()
        {
            if (garden) { garden.TreePlanted -= OnPlanted; garden.TreeDied -= OnDied; garden.TreesCleared -= OnCleared; }
        }

        void OnPlanted(TreeActor a) => trees.Add(a);
        void OnDied(TreeActor a, TreeDeathCause c) => trees.Remove(a);
        void OnCleared() => trees.Clear();

        void Update()
        {
            if (!ps || trees.Count == 0) return;
            float shed = seasons.LeafShed01;
            float dt = clock.DeltaTime;
            if (shed <= 0.001f || dt <= 0f) return;

            float rate = Mathf.Min(cfg.leafFallMaxPerSecond, trees.Count * cfg.leafFallRatePerTree * shed);
            budget += rate * dt;
            int n = Mathf.Min((int)budget, 200);
            budget -= n;

            for (int i = 0; i < n; i++)
            {
                var t = trees[Random.Range(0, trees.Count)];
                if (!t || t.Stage < 1) continue;

                // Daun jatuh dari batas isi: daun yang baru saja hilang (dari bawah ke atas).
                float cover = seasons.LeafCover01;
                float h = (Mathf.Lerp(cfg.leafCrownBottom, cfg.leafCrownTop, 1f - cover) + Random.Range(0f, 0.3f))
                          * t.transform.lossyScale.y;
                Vector2 o = Random.insideUnitCircle * (0.4f + t.Stage * 0.25f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = t.transform.position + new Vector3(o.x, h, o.y),
                    velocity = new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.3f, 0.3f)),
                    startColor = Palette[Random.Range(0, Palette.Length)],
                    startSize = Random.Range(0.12f, 0.22f),
                    startLifetime = Random.Range(3f, 4.5f)
                };
                ps.Emit(ep, 1);
            }
        }

        void Build()
        {
            mat = new Material(Shader.Find("Sprites/Default")) { name = "Leaf (runtime)", hideFlags = HideFlags.HideAndDontSave };
            mat.mainTexture = LeafTexture();

            var go = new GameObject("Falling leaves");
            go.transform.SetParent(transform, false);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 4f;
            main.startSpeed = 0f;
            main.startSize = 0.16f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 2000;

            var em = ps.emission; em.rateOverTime = 0f;          // hanya lewat Emit()
            var sh = ps.shape; sh.enabled = false;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

            var n = ps.noise;
            n.enabled = true;
            n.strength = 0.6f;
            n.frequency = 0.4f;
            n.scrollSpeed = 0.3f;
            n.quality = ParticleSystemNoiseQuality.Low;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play();
        }

        static Texture2D LeafTexture()
        {
            const int n = 16;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = ((x + 0.5f) / n * 2f - 1f) / 0.45f, dy = ((y + 0.5f) / n * 2f - 1f) / 0.9f;
                    px[y * n + x] = dx * dx + dy * dy <= 1f ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
