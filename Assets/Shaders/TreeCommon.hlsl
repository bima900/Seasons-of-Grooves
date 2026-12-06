#ifndef TREE_COMMON_INCLUDED
#define TREE_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// ---- Global (diisi dari TreeGlobals.Apply) -> satu sumber untuk semua LOD ----
float4 _TreeSeasonTint;   // rgb: tint daun per musim
float4 _TreeWind;         // x: amplitudo, y: kecepatan
float4 _TreeShadowTint;   // rgb: warna area teduh (pastel, bukan hitam)
float4 _TreeRimColor;     // rgb: warna rim glow
float4 _TreeHazeColor;    // rgb: warna kabut jauh (samakan dg skybox)
float4 _TreeHaze;         // x: jarak mulai, y: jarak penuh, z: kekuatan maks
float4 _TreeDayNight;     // rgb: pengali cahaya sekitar (siang = putih), a = 1 jika sudah diisi (DayNightController)

// ---- Per-instance (MaterialPropertyBlock, lihat TreeVisual.cs) ----
UNITY_INSTANCING_BUFFER_START(Props)
    UNITY_DEFINE_INSTANCED_PROP(float, _Stage) // 0..3
    UNITY_DEFINE_INSTANCED_PROP(float, _Burn)  // 0..1 menghitam
    UNITY_DEFINE_INSTANCED_PROP(float, _Age)   // 0..1 menguning
UNITY_INSTANCING_BUFFER_END(Props)

float3 TreeDayNightMul()
{
    return lerp(float3(1, 1, 1), _TreeDayNight.rgb, step(0.001, _TreeDayNight.a));
}

// Dither cross-fade LODGroup
void TreeLODFade(float4 positionCS)
{
#if defined(LOD_FADE_CROSSFADE)
    float f = unity_LODFade.x;
    float n = InterleavedGradientNoise(positionCS.xy, 0);
    clip(f - (f >= 0 ? n : -n));
#endif
}

float TreeWindOffset(float3 pivotWS, float phase)
{
    return sin(_Time.y * _TreeWind.y + pivotWS.x * 0.7 + pivotWS.z * 0.9 + phase * 6.2831) * _TreeWind.x;
}

// ---- Warna state: daun dan batang terpisah ----
float3 TreeLeafState(float3 col, float burn, float age)
{
    // alpha 0 = global belum diisi -> pakai putih supaya tidak hitam
    col *= lerp(float3(1,1,1), _TreeSeasonTint.rgb, step(0.001, _TreeSeasonTint.a));
    col = lerp(col, float3(0.95, 0.78, 0.25), age * 0.8);
    return lerp(col, float3(0.05, 0.045, 0.05), burn);
}

float3 TreeTrunkState(float3 col, float burn)
{
    return lerp(col, float3(0.04, 0.035, 0.04), burn);
}

// ---- Pencahayaan dreamy: wrap lighting, teduh berwarna, rim glow, translucency ----
float3 TreeSoftLight(float3 albedo, float3 N, float3 V, float wrap, float rimPower, float translucency)
{
    Light l = GetMainLight();
    N = normalize(N);
    float ndl = saturate((dot(N, l.direction) + wrap) / (1.0 + wrap));
    float3 shadowTint = lerp(float3(0.45, 0.42, 0.6), _TreeShadowTint.rgb, step(0.001, _TreeShadowTint.a)) * TreeDayNightMul();
    float3 c = albedo * lerp(shadowTint, l.color, ndl);

    float rim = pow(1.0 - saturate(dot(N, V)), rimPower);
    c += _TreeRimColor.rgb * rim * TreeDayNightMul();

    float back = pow(saturate(dot(V, -l.direction)), 4.0);
    c += albedo * l.color * back * translucency;
    return c;
}

// ---- Kabut jarak: menyamarkan beda mesh vs billboard dan menambah nuansa dreamy ----
float3 TreeHaze(float3 col, float3 posWS)
{
    float d = distance(_WorldSpaceCameraPos, posWS);
    float t = smoothstep(_TreeHaze.x, _TreeHaze.y, d) * _TreeHaze.z;
    return lerp(col, _TreeHazeColor.rgb * TreeDayNightMul(), t);
}

#endif
