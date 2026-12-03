using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Tajuk placeholder: mengecil dan menjadi cokelat saat daun gugur.
    public class PlaceholderLeafCover : MonoBehaviour, ILeafCoverReceiver
    {
        static readonly Color Bare = new Color(0.4f, 0.3f, 0.2f);
        Renderer rend;
        Vector3 baseScale;
        Color leaf;

        void Awake()
        {
            rend = GetComponent<Renderer>();
            baseScale = transform.localScale;
            if (rend) leaf = rend.material.color;
        }

        public void SetLeafCover(float cover01)
        {
            transform.localScale = baseScale * Mathf.Lerp(0.3f, 1f, cover01);
            if (rend) rend.material.color = Color.Lerp(Bare, leaf, cover01);
        }
    }
}
