using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Orientasi billboard bersama (karakter, dekorasi). Aman untuk kamera bebas yang bisa menunduk.
    public static class BillboardMath
    {
        /// 0 = tegak (yaw saja), 1 = menghadap kamera penuh (tanpa roll).
        public static float PitchFollow = 0.6f;

        public static Quaternion Facing(Camera cam)
        {
            Vector3 e = cam.transform.eulerAngles;
            float pitch = e.x > 180f ? e.x - 360f : e.x;
            return Quaternion.Euler(pitch * PitchFollow, e.y, 0f);
        }
    }

    /// Pasang di objek billboard (SpriteRenderer LOD1/LOD2 pada prefab dekorasi, dll).
    /// Semua instance diputar dalam SATU loop, dan hanya saat orientasi kamera berubah.
    public class BillboardFacer : MonoBehaviour
    {
        class Driver : MonoBehaviour { void LateUpdate() => TickAll(); }

        static readonly HashSet<BillboardFacer> all = new HashSet<BillboardFacer>();
        static Driver driver;
        static Quaternion lastQ;
        static bool hasLast;
        static int version;
        int applied = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { all.Clear(); driver = null; hasLast = false; version = 0; }

        void OnEnable()
        {
            applied = -1;
            all.Add(this);
            if (!driver)
            {
                driver = FindFirstObjectByType<Driver>();
                if (!driver)
                {
                    var go = new GameObject("BillboardDriver") { hideFlags = HideFlags.HideAndDontSave };
                    driver = go.AddComponent<Driver>();
                }
            }
        }

        void OnDisable() => all.Remove(this);

        static void TickAll()
        {
            if (all.Count == 0) return;
            var cam = Camera.main;
            if (!cam) return;
            Quaternion q = BillboardMath.Facing(cam);
            if (!hasLast || q != lastQ) { lastQ = q; hasLast = true; version++; }
            foreach (var b in all)
            {
                if (b.applied == version) continue;
                b.transform.rotation = q;
                b.applied = version;
            }
        }
    }
}
