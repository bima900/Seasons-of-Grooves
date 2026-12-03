using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Mengirim tutupan daun musiman ke shader sebagai global (_SOG_Leaf), sekali per frame untuk SEMUA pohon.
    /// Shader daun (LeafFill.shader / Custom Function di Shader Graph) membaca nilai ini dan men-clip daun
    /// dari bawah ke atas. Saat tidak aktif (di luar Play), daun terlihat penuh.
    public static class LeafCoverGlobals
    {
        static readonly int Id = Shader.PropertyToID("_SOG_Leaf");
        static Material crown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { crown = null; Disable(); }

        public static void Apply(float cover01, bool shedding) =>
            Shader.SetGlobalVector(Id, new Vector4(1f, Mathf.Clamp01(cover01), shedding ? -1f : 1f, 0f));

        public static void Disable() => Shader.SetGlobalVector(Id, Vector4.zero);

        /// Material tajuk untuk pohon placeholder (bola primitif: tinggi object -0,5..0,5). null kalau shader tidak tersedia.
        public static Material PlaceholderCrownMaterial(Color tint)
        {
            if (crown) return crown;
            var sh = Shader.Find("SeasonsOfGrooves/LeafFill");
            if (!sh || !sh.isSupported) return null;
            crown = new Material(sh) { name = "Leaf (placeholder)", color = tint, enableInstancing = true, hideFlags = HideFlags.HideAndDontSave };
            crown.SetFloat("_LeafBottom", -0.5f);
            crown.SetFloat("_LeafTop", 0.5f);
            return crown;
        }
    }
}
