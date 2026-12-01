using System.Collections;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Roh penanam sebagai billboard sprite 2D dengan animasi dari kode.
    ///  Calm  : kecil, pucat, goyang pelan. Bersihkan / tanam / siram (siram = hujan dari langit).
    ///  Scary : saat ada intruder di peta. Lebih besar, gelap, mata merah, bergetar; meneror intruder saat menahan klik.
    ///  Teleport: bayangan meregang & memudar di titik asal, semburan partikel di kedua titik, roh "pop" muncul di tujuan.
    /// Slot sprite opsional: kosong = placeholder prosedural.
    public class SpiritPlanterAvatar : MonoBehaviour, IPlanterAvatar
    {
        [SerializeField] Sprite calmSprite, scarySprite;
        [SerializeField] float scaryScale = 1.5f;
        [SerializeField] float transitionSeconds = 0.8f;
        [SerializeField] float rainRadius = 1.8f;
        [SerializeField] float appearSeconds = 0.3f;

        BillboardActor bb;
        SpiritMode mode;
        float form;                     // 0 = tenang, 1 = seram (halus)
        bool moving, working;
        PlanterAction action;
        Vector3 actionPoint;
        float appearTimer = -1f;        // >= 0 selama animasi muncul setelah teleport

        void Awake()
        {
            bb = GetComponentInChildren<BillboardActor>();
            if (!bb) bb = gameObject.AddComponent<BillboardActor>();
            if (!calmSprite) calmSprite = PlaceholderSprites.Make(new Color(0.85f, 0.93f, 1f, 0.92f), new Color(0.1f, 0.15f, 0.35f), true);
            if (!scarySprite) scarySprite = PlaceholderSprites.Make(new Color(0.1f, 0.04f, 0.16f, 0.96f), new Color(1f, 0.1f, 0.1f), true);
            bb.Setup(calmSprite, Color.white, 1f);
            actionPoint = transform.position;
        }

        void Update()
        {
            float goal = mode == SpiritMode.Scary ? 1f : 0f;
            form = Mathf.MoveTowards(form, goal, Time.deltaTime / Mathf.Max(0.05f, transitionSeconds));

            // Animasi muncul setelah teleport: skala 0 -> overshoot -> 1, sambil memudar masuk.
            float pop = 1f, fadeIn = 1f;
            if (appearTimer >= 0f)
            {
                float t = Mathf.Clamp01(appearTimer / Mathf.Max(0.01f, appearSeconds));
                pop = EaseOutBack(t);
                fadeIn = Mathf.Clamp01(t * 2f);
                appearTimer += Time.deltaTime;
                if (appearTimer >= appearSeconds) appearTimer = -1f;
            }

            bb.SetSprite(form >= 0.5f ? scarySprite : calmSprite);
            bb.SetScale(Mathf.Lerp(1f, scaryScale, form) * pop);
            float flicker = 1f - form * 0.25f * (0.5f + 0.5f * Mathf.Sin(Time.time * 23f));
            bb.SetTint(new Color(1f, 1f, 1f, flicker * fadeIn));
            bb.ExtraShake = form * 0.03f;

            BillboardPose pose = working
                ? (action == PlanterAction.Shoo ? BillboardPose.Scare : BillboardPose.Work)
                : (moving ? BillboardPose.Move : BillboardPose.Idle);
            bb.SetPose(pose);
        }

        public void SetMoving(bool m) => moving = m;
        public void SetMode(SpiritMode m) => mode = m;
        public void SetActionPoint(Vector3 p) => actionPoint = p;

        public void BeginAction(PlanterAction a, float duration)
        {
            working = true; action = a;
            if (a == PlanterAction.Water) RainEffect.Spawn(actionPoint, rainRadius, duration);
        }

        public void EndAction(PlanterAction a) => working = false;

        public void OnTeleported(Vector3 from, Vector3 to)
        {
            bool scary = mode == SpiritMode.Scary;
            StartCoroutine(Afterimage(from));
            TeleportEffect.Spawn(from, scary);
            TeleportEffect.Spawn(to, scary);
            bb.ResetTracking();
            moving = false;
            appearTimer = 0f;
        }

        /// Bayangan di titik asal: meregang ke atas, menyempit, lalu memudar.
        IEnumerator Afterimage(Vector3 pos)
        {
            var go = new GameObject("Spirit afterimage");
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = bb.Renderer.sprite;
            sr.flipX = bb.Renderer.flipX;
            go.AddComponent<BillboardFacer>();
            Vector3 s0 = bb.Renderer.transform.lossyScale;

            const float dur = 0.3f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                sr.color = new Color(1f, 1f, 1f, 0.8f * (1f - k));
                go.transform.localScale = new Vector3(s0.x * Mathf.Lerp(1f, 0.2f, k), s0.y * Mathf.Lerp(1f, 1.6f, k), s0.z);
                yield return null;
            }
            Destroy(go);
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
