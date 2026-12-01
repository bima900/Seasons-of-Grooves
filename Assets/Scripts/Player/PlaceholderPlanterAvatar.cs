using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Avatar sementara (kapsul): berubah warna per aksi dan "berdenyut" saat bekerja.
    public class PlaceholderPlanterAvatar : MonoBehaviour, IPlanterAvatar
    {
        Renderer rend;
        Vector3 baseScale;
        Color baseColor;
        bool acting;

        void Awake()
        {
            rend = GetComponentInChildren<Renderer>();
            if (rend) { baseScale = rend.transform.localScale; baseColor = rend.material.color; }
        }

        void Update()
        {
            if (!rend) return;
            float k = acting ? 1f + 0.12f * Mathf.Sin(Time.time * 18f) : 1f;
            rend.transform.localScale = new Vector3(baseScale.x * k, baseScale.y / k, baseScale.z * k);
        }

        public void SetMoving(bool moving) { }

        public void BeginAction(PlanterAction action, float duration)
        {
            acting = true;
            if (!rend) return;
            switch (action)
            {
                case PlanterAction.Clear: rend.material.color = new Color(0.8f, 0.6f, 0.3f); break;
                case PlanterAction.Plant: rend.material.color = new Color(0.3f, 0.8f, 0.3f); break;
                case PlanterAction.Water: rend.material.color = new Color(0.3f, 0.6f, 1f); break;
                case PlanterAction.Shoo: rend.material.color = new Color(1f, 0.9f, 0.3f); break;
            }
        }

        public void EndAction(PlanterAction action)
        {
            acting = false;
            if (rend) rend.material.color = baseColor;
        }
    }
}
