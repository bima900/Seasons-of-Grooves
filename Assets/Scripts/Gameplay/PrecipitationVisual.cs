using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Hujan dan salju: dua ParticleSystem dunia yang mengikuti titik fokus. Dibuat dari kode.
    /// Jumlah partikel mengikuti luas area pandang supaya kepadatan di layar tetap sama.
    public class PrecipitationVisual : MonoBehaviour
    {
        ParticleSystem rain, snow;
        Material mat;

        public void Build()
        {
            mat = new Material(Shader.Find("Sprites/Default")) { name = "Precipitation (runtime)", hideFlags = HideFlags.HideAndDontSave };
            mat.mainTexture = SoftDot();
            rain = MakeRain();
            snow = MakeSnow();
        }

        public void SetState(WeatherKind kind, float intensity, Vector3 center, float size, float rainDensity, float snowDensity)
        {
            if (!rain || !snow) return;
            rain.transform.position = center + Vector3.up * 18f;
            snow.transform.position = center + Vector3.up * 11f;
            float area = size * size;
            SetRate(rain, kind == WeatherKind.Rain ? rainDensity * area * intensity : 0f, size);
            SetRate(snow, kind == WeatherKind.Snow ? snowDensity * area * intensity : 0f, size);
        }

        static void SetRate(ParticleSystem ps, float rate, float size)
        {
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.scale = new Vector3(size, 0.5f, size);
        }

        ParticleSystem MakeRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            main.startColor = new Color(0.75f, 0.85f, 1f, 0.55f);
            main.gravityModifier = 3f;                    // jatuh ~18 m dalam 1,1 detik
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 8000;

            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(60f, 0.5f, 60f);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 2.5f;
            r.sharedMaterial = mat;
            ps.Play();
            return ps;
        }

        ParticleSystem MakeSnow()
        {
            var go = new GameObject("Snow");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 7f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.22f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.gravityModifier = 0.05f;                 // melayang pelan
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 6000;

            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(60f, 0.5f, 60f);

            var n = ps.noise;
            n.enabled = true;
            n.strength = 0.8f;
            n.frequency = 0.3f;
            n.scrollSpeed = 0.2f;
            n.quality = ParticleSystemNoiseQuality.Low;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play();
            return ps;
        }

        static Texture2D SoftDot()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
