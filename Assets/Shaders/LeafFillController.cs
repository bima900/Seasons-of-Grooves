using UnityEngine;

public enum LeafPhase
{
    Full,        // daun penuh
    FillingOut,  // musim gugur: daun hilang dari BAWAH ke ATAS
    Bare,        // gundul
    FillingIn    // musim plain: daun muncul dari ATAS ke BAWAH
}

/// Satu per scene (musim bersifat global). Menggerakkan _LeafBottom di material daun mesh dan billboard.
/// Daun terlihat pada rentang [_LeafBottom, _LeafTop], dan _LeafTop selalu dikunci di puncak:
///   Fill out (bawah -> atas): _LeafBottom naik dari dasar ke puncak.
///   Fill in  (atas -> bawah): _LeafBottom turun dari puncak ke dasar.
public class LeafFillController : MonoBehaviour
{
    [Header("Material (shared, bukan instance)")]
    [SerializeField] Material leafMeshMaterial;
    [SerializeField] Material leafBillboardMaterial;

    [Header("Rentang daun, mesh 3D (object-space Y)")]
    [SerializeField] Vector2 meshRangeY = new Vector2(0f, 3f);

    [Header("Rentang daun, billboard (UV.y quad, 0 = kaki quad, 1 = puncak)")]
    [SerializeField] Vector2 billboardRangeV = new Vector2(0.3f, 1f);

    static readonly int BottomId = Shader.PropertyToID("_LeafBottom");
    static readonly int TopId    = Shader.PropertyToID("_LeafTop");

    /// t = 0..1 progres fase. Dipanggil tiap frame oleh sistem musim.
    public void Apply(LeafPhase phase, float t)
    {
        t = Mathf.Clamp01(t);
        float f; // 0 = daun dasar tampak penuh, 1 = tidak ada daun
        switch (phase)
        {
            case LeafPhase.Full:       f = 0f; break;
            case LeafPhase.FillingOut: f = t; break;        // dasar naik
            case LeafPhase.Bare:       f = 1f; break;
            case LeafPhase.FillingIn:  f = 1f - t; break;   // dasar turun
            default:                   f = 0f; break;
        }
        SetFraction(f);
    }

    /// f = 0: semua daun tampak. f = 1: tidak ada daun. (batas bawah daun naik seiring f)
    void SetFraction(float f)
    {
        Push(leafMeshMaterial, meshRangeY, f);
        Push(leafBillboardMaterial, billboardRangeV, f);
    }

    static void Push(Material m, Vector2 range, float f)
    {
        if (!m) return;
        float eps = 0.001f * Mathf.Max(0.01f, range.y - range.x);
        // f = 1 -> bottom sedikit di atas top supaya benar-benar kosong
        float bottom = f >= 1f ? range.y + eps : Mathf.Lerp(range.x - eps, range.y, f);
        m.SetFloat(BottomId, bottom);
        m.SetFloat(TopId, range.y);
    }

    // Isi _LeafBottom/_LeafTop sudah dilepas dari _Age (kuning) dan musim; keduanya tetap bisa dipakai bersamaan.
    void OnDisable() => SetFraction(0f); // reset supaya material asset tidak tertinggal gundul
}
