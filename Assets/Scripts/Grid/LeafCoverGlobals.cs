using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Mengirim tutupan daun (0..1) ke semua shader daun lewat satu global: _LeafCover.
    /// Shader: cutoff virtual = lerp(1, _Cutoff(0.5), tutupan)
    ///   gugur  (tutupan 1 -> 0): cutoff 0.5 -> 0.9 (dissolve alpha), lalu 0.9 -> 1 (dither fade-out seluruh daun)
    ///   tumbuh (tutupan 0 -> 1): kebalikannya (dither fade-in dulu, lalu cutoff 0.9 -> 0.5)
    /// Nilai tutupan berasal dari SeasonManager.LeafCover01 (ikut GameClock, jadi ikut percepatan 1x/2x).
    /// Signature sama dengan versi lama, jadi SeasonManager tidak perlu diubah. HAPUS LeafCoverGlobals.cs yang lama.
    public static class LeafCoverGlobals
    {
        static readonly int Id = Shader.PropertyToID("_SOG_Leaf");
        static Material crown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { crown = null; Disable(); }

        static readonly int CoverId = Shader.PropertyToID("_LeafCover");

        /// Cutoff tempat dissolve alpha berganti menjadi fade dither (gaya cross-fade LOD). 0.5 = lebat, 1 = gundul.
        public static float FadeStartCutoff = 0.9f;

        /// "shedding" tidak lagi dipakai (arah ditentukan oleh naik/turunnya cover); dipertahankan agar kompatibel.
        public static void Apply(float cover01, bool shedding)
        {
            Shader.SetGlobalVector(CoverId, new Vector4(Mathf.Clamp01(cover01), 1f, FadeStartCutoff, 0f));
        }

        /// y = 0: shader menganggap belum diisi -> daun lebat penuh.
        public static void Disable() => Shader.SetGlobalVector(CoverId, Vector4.zero);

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
