using UnityEngine;

/// Global: dipanggil sistem musim/waktu (dan sekali saat start).
public static class TreeGlobals
{
    static readonly int SeasonTintId = Shader.PropertyToID("_TreeSeasonTint");
    static readonly int WindId       = Shader.PropertyToID("_TreeWind");
    static readonly int ShadowTintId = Shader.PropertyToID("_TreeShadowTint");
    static readonly int RimColorId   = Shader.PropertyToID("_TreeRimColor");
    static readonly int HazeColorId  = Shader.PropertyToID("_TreeHazeColor");
    static readonly int HazeId       = Shader.PropertyToID("_TreeHaze");

    public static void Apply(
        Color seasonTint,
        Color shadowTint,
        Color rimColor,
        Color hazeColor,
        float hazeStart = 25f, float hazeEnd = 80f, float hazeStrength = 0.6f,
        float windAmplitude = 0.05f, float windSpeed = 1.5f)
    {
        Shader.SetGlobalColor(SeasonTintId, seasonTint);
        Shader.SetGlobalColor(ShadowTintId, shadowTint);
        Shader.SetGlobalColor(RimColorId, rimColor);
        Shader.SetGlobalColor(HazeColorId, hazeColor);
        Shader.SetGlobalVector(HazeId, new Vector4(hazeStart, hazeEnd, hazeStrength, 0));
        Shader.SetGlobalVector(WindId, new Vector4(windAmplitude, windSpeed, 0, 0));
    }
}

/// Prefab:
///   Root (LODGroup + TreeVisual)
///     MeshRoot (diskalakan per tahap)
///       Leaf   (Tree_Leaf_Mesh)   ┐ LOD0
///       Trunk  (Tree_Trunk_Mesh)  ┘
///     LeafBillboard  (Quad, Tree_Leaf_Billboard)   ┐ LOD1
///     TrunkBillboard (Quad, Tree_Trunk_Billboard)  ┘
/// Masukkan SEMUA renderer ke array "renderers".
[RequireComponent(typeof(LODGroup))]
public class TreeVisual : MonoBehaviour
{
    [SerializeField] Renderer[] renderers;
    [SerializeField] Transform meshRoot;
    [SerializeField] float[] stageScale = { 0.25f, 0.5f, 0.8f, 1f };

    static readonly int StageId = Shader.PropertyToID("_Stage");
    static readonly int BurnId  = Shader.PropertyToID("_Burn");
    static readonly int AgeId   = Shader.PropertyToID("_Age");

    MaterialPropertyBlock mpb;
    int stage;
    float burn, age;

    void Awake() => Apply();

    public void SetStage(int s) { stage = Mathf.Clamp(s, 0, 3); Apply(); }
    public void SetBurn(float b) { burn = Mathf.Clamp01(b); Apply(); }  // 1 - HP/100
    public void SetAge(float a)  { age = Mathf.Clamp01(a); Apply(); }   // musim terakhir

    void Apply()
    {
        mpb ??= new MaterialPropertyBlock();
        mpb.SetFloat(StageId, stage);
        mpb.SetFloat(BurnId, burn);
        mpb.SetFloat(AgeId, age);
        foreach (var r in renderers) if (r) r.SetPropertyBlock(mpb);
        if (meshRoot) meshRoot.localScale = Vector3.one * stageScale[stage];
    }
}

/// Taruh satu di scene. Mengisi global shader, termasuk di edit mode (Scene view).
/// Nanti sistem musim cukup memanggil TreeGlobals.Apply(...) dengan tint musim.
[ExecuteAlways]
public class TreeGlobalsDriver : MonoBehaviour
{
    public Color seasonTint = Color.white;
    public Color shadowTint = new Color(0.45f, 0.42f, 0.6f, 1f);
    public Color rimColor   = new Color(0.25f, 0.2f, 0.15f, 1f);
    public Color hazeColor  = new Color(0.75f, 0.82f, 0.9f, 1f);
    public float hazeStart = 25f, hazeEnd = 80f, hazeStrength = 0.6f;
    public float windAmplitude = 0.05f, windSpeed = 1.5f;

    void OnEnable() => Push();
    void OnValidate() => Push();

    void Push() => TreeGlobals.Apply(seasonTint, shadowTint, rimColor, hazeColor,
        hazeStart, hazeEnd, hazeStrength, windAmplitude, windSpeed);
}
