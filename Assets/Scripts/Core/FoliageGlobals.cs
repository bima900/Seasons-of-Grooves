using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Palet vegetasi per musim. Semua tint DIKALIKAN di atas warna material (dan seasonTint untuk daun/rumput/semak).
    /// Putih = tidak mengubah apa-apa.
    [System.Serializable]
    public class FoliagePalette
    {
        public Color grassTint = Color.white;   // rumput + batang bunga (Grass_Cross)
        public Color bushTint  = Color.white;   // semak (Bush_Mesh, Bush_Billboard)
        public Color leafTint  = Color.white;   // daun pohon (Tree_Leaf_Mesh, Tree_Leaf_Billboard)
        public Color petalTint = Color.white;   // kelopak (Flower_Petal)
        [Tooltip("Porsi bunga yang mekar. 0 = tidak ada kelopak, 1 = semua mekar. Tiap bunga punya ambang acak sendiri.")]
        [Range(0f, 1f)] public float flowerBloom = 1f;
    }
}

/// Global shader vegetasi. Dipanggil SeasonManager.PushGlobals bersama TreeGlobals.Apply.
public static class FoliageGlobals
{
    static readonly int GrassId = Shader.PropertyToID("_GrassTint");
    static readonly int BushId  = Shader.PropertyToID("_BushTint");
    static readonly int LeafId  = Shader.PropertyToID("_LeafTint");
    static readonly int PetalId = Shader.PropertyToID("_PetalTint");
    static readonly int BloomId = Shader.PropertyToID("_FlowerBloom");

    public static void Apply(Color grassTint, Color bushTint, Color leafTint, Color petalTint, float flowerBloom)
    {
        grassTint.a = 1f; bushTint.a = 1f; leafTint.a = 1f; petalTint.a = 1f;   // alpha 1 = "sudah diisi" bagi shader
        Shader.SetGlobalColor(GrassId, grassTint);
        Shader.SetGlobalColor(BushId, bushTint);
        Shader.SetGlobalColor(LeafId, leafTint);
        Shader.SetGlobalColor(PetalId, petalTint);
        Shader.SetGlobalVector(BloomId, new Vector4(flowerBloom, 1f, 0f, 0f));
    }
}
