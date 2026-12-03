#ifndef SOG_LEAF_FILL_INCLUDED
#define SOG_LEAF_FILL_INCLUDED

// Diisi oleh LeafCoverGlobals.cs (global, satu nilai untuk SEMUA pohon):
//   x = aktif (0/1)   y = tutupan daun 0..1   z = arah (+1 daun tumbuh, -1 daun gugur)
// Belum diisi / tidak aktif (mis. di editor, prefab mode) = daun terlihat penuh.
float4 _SOG_Leaf;

// Return >= 0 terlihat, < 0 harus di-clip.
//   posY = tinggi vertex di OBJECT space; bottom/top = rentang tinggi daun di object space.
//   Gugur  : daun hilang dari bawah ke atas (yang tersisa = bagian atas).
//   Tumbuh : daun terisi dari bawah ke atas.
// Tepi tegas (fill / wipe), bukan fade.
float SOG_LeafVisible(float posY, float bottom, float top)
{
    if (_SOG_Leaf.x < 0.5) return 1.0;
    float cover = _SOG_Leaf.y;
    if (cover <= 0.001) return -1.0;
    float t = saturate((posY - bottom) / max(0.0001, top - bottom));
    return _SOG_Leaf.z > 0.0 ? (cover - t) : (t - (1.0 - cover));
}

// Untuk node Custom Function (File) di Shader Graph:
//   Name: SOG_LeafVisible, Inputs: PositionOSY(Float) Bottom(Float) Top(Float), Output: Visible(Float).
//   Sambungkan step(0, Visible) ke Alpha, aktifkan Alpha Clipping (threshold 0.5).
void SOG_LeafVisible_float(float PositionOSY, float Bottom, float Top, out float Visible)
{
    Visible = SOG_LeafVisible(PositionOSY, Bottom, Top);
}

#endif
