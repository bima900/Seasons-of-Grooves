using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Roh penanam sebagai billboard sprite 2D dengan animasi dari kode.
    ///  Calm  : kecil, pucat, goyang pelan. Bersihkan / tanam / siram (siram = hujan dari langit).
    ///  Scary : saat ada intruder di peta. Lebih besar, gelap, mata merah, bergetar; meneror intruder saat menahan klik.
    /// Slot sprite opsional: kosong = placeholder prosedural.
    public class SpiritPlanterAvatar : MonoBehaviour, IPlanterAvatar
    {
        [SerializeField] Sprite calmSprite, scarySprite;
        [SerializeField] float scaryScale = 1.5f;
        [SerializeField] float transitionSeconds = 0.8f;
        [SerializeField] float rainRadius = 1.8f;

        BillboardActor bb;
        SpiritMode mode;
        float form;                     // 0 = tenang, 1 = seram (halus)
        bool moving, working;
        PlanterAction action;
        Vector3 actionPoint;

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

            bb.SetSprite(form >= 0.5f ? scarySprite : calmSprite);
            bb.SetScale(Mathf.Lerp(1f, scaryScale, form));
            float flicker = 1f - form * 0.25f * (0.5f + 0.5f * Mathf.Sin(Time.time * 23f));
            bb.SetTint(new Color(1f, 1f, 1f, flicker));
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
    }
}
