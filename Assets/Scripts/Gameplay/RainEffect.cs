using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Tetesan air jatuh dari langit di atas titik target (aksi Water). Dibuat dari kode, hancur sendiri.
    public static class RainEffect
    {
        static Material mat;

        public static void Spawn(Vector3 center, float radius, float duration)
        {
            if (!mat) mat = new Material(Shader.Find("Sprites/Default")) { name = "RainDrop (runtime)" };

            var go = new GameObject("Rain (action)");
            go.transform.position = center + Vector3.up * 9f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);   // wajib sebelum ubah duration

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = Mathf.Max(0.1f, duration);
            main.startLifetime = 0.8f;
            main.startSpeed = 0f;
            main.startSize = 0.16f;
            main.startColor = new Color(0.55f, 0.75f, 1f, 0.85f);
            main.gravityModifier = 3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 70f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(radius * 2f, 0.1f, radius * 2f);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.12f;
            r.lengthScale = 2.2f;
            r.sharedMaterial = mat;

            ps.Play();
            Object.Destroy(go, duration + 1.2f);
        }
    }
}
