Shader "Hutan/Tree_Leaf_Billboard"
{
    // Atlas daun: 4 tahap dalam strip horizontal, alpha tepi sebaiknya lembut.
    Properties
    {
        _Atlas ("Atlas Daun (4 tahap)", 2D) = "white" {}
        _BottomTint ("Tint Bawah", Color) = (0.9,0.95,1,1)
        _TopTint ("Tint Atas", Color) = (1.1,1.1,1,1)
        _Columns ("Atlas: jumlah kolom (1 = tanpa potong)", Float) = 1
        _Rows ("Atlas: jumlah baris", Float) = 1
        _CropMin ("Crop min (U,V) di dalam cell", Vector) = (0,0,0,0)
        _CropMax ("Crop max (U,V) di dalam cell", Vector) = (1,1,0,0)
        _Cutoff ("Alpha Cutoff (daun lebat)", Range(0,1)) = 0.5
        _Tilt ("Condong ke arah kamera", Range(0,1)) = 0.35
        _PivotBottom ("Pivot: 0 = pusat quad, 1 = dasar quad", Range(0,1)) = 0
        _DebugQuad ("DEBUG: 1 = area quad, 2 = seluruh texture", Range(0,2)) = 0
        _Wrap ("Wrap Light", Range(0,1)) = 0.6
        _RimPower ("Rim Power", Range(1,8)) = 3
        _Translucency ("Translucency", Range(0,1)) = 0.35
        _GlowColor ("Glow Tepi", Color) = (1,0.95,0.8,1)
        _GlowStrength ("Glow Kekuatan", Range(0,1)) = 0.25
        _EdgeWidth ("Lebar Tepi Glow", Range(0.01,0.5)) = 0.2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "TreeCommon.hlsl"

            TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);

            CBUFFER_START(UnityPerMaterial)
                float4 _BottomTint;
                float4 _TopTint;
                float4 _GlowColor;
                float4 _Atlas_ST;
                float _Columns;
                float _Rows;
                float4 _CropMin;
                float4 _CropMax;
                float _Cutoff;
                float _Tilt;
                float _PivotBottom;
                float _DebugQuad;
                float _Wrap;
                float _RimPower;
                float _Translucency;
                float _GlowStrength;
                float _EdgeWidth;
            CBUFFER_END

            #define STAGE_COUNT 4.0

            // Atlas grid: Kolom x Baris, stage 0 = cell kiri-atas, lanjut ke kanan lalu ke bawah.
            // Tiling/Offset (_Atlas_ST) bekerja DI DALAM cell; area di luar cell dibuang (tidak bocor ke cell tetangga).
            float2 TreeAtlasUV(float2 uv, float stage, float2 grid, float4 st, float2 cropMin, float2 cropMax, out float inside)
            {
                stage = min(stage, grid.x * grid.y - 1.0); // atlas 1 gambar: semua stage memakai cell 0
                float2 c = uv * st.xy + st.zw;
                inside = (all(c >= 0.0) && all(c <= 1.0)) ? 1.0 : 0.0;
                c = saturate(c);
                c = lerp(cropMin, cropMax, c); // potong sub-area gambar (UV 0..1, titik 0,0 di kiri-bawah)
                float col = fmod(stage, grid.x);
                float rowFromTop = floor(stage / grid.x);
                float rowFromBottom = grid.y - 1.0 - rowFromTop;
                return (c + float2(col, rowFromBottom)) / grid;
            }

            float4 _LeafTint; // global dari FoliageGlobals (alpha 0 = belum diisi)
            float4 _LeafCover; // global dari LeafCoverGlobals: x = tutupan 0..1, y = 1 jika sudah diisi, z = cutoff awal fade dither
            // Mengembalikan (cutoff, fade).
            // Cutoff "virtual" bergerak linear 0.5 (lebat) -> 1 (gundul). Sampai fadeStart (0.9) = dissolve alpha cutoff biasa.
            // Dari fadeStart sampai 1 cutoff ditahan, dan seluruh daun memudar dengan dither (gaya cross-fade LOD).
            float2 LeafCutoffFade(float fullCutoff)
            {
                float cover = lerp(1.0, _LeafCover.x, _LeafCover.y);
                float fs = lerp(0.9, _LeafCover.z, step(0.001, _LeafCover.z));
                fs = clamp(fs, fullCutoff + 0.01, 0.999);
                float virt = lerp(1.0, fullCutoff, cover);
                float cut = min(virt, fs);
                float fade = 1.0 - saturate((virt - fs) / (1.0 - fs));
                return float2(cut, fade);
            }

            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 posCS : SV_POSITION; float2 uv : TEXCOORD0;
                float3 posWS : TEXCOORD1; float3 normalWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                float4x4 m = UNITY_MATRIX_M;
                float3 pivot = float3(m[0].w, m[1].w, m[2].w);
                float2 scale = float2(length(float3(m[0].x, m[1].x, m[2].x)),
                                      length(float3(m[0].y, m[1].y, m[2].y)));

                float3 right = normalize(float3(UNITY_MATRIX_V[0].x, 0, UNITY_MATRIX_V[0].z));
                float3 up = normalize(lerp(float3(0,1,0), UNITY_MATRIX_V[1].xyz, _Tilt));
                float3 toCam = normalize(_WorldSpaceCameraPos - pivot);

                // Posisi dari UV (0..1), BUKAN dari vertex mesh: tidak peduli ukuran/pivot mesh quad.
                // Quad selalu berukuran (scale.x, scale.y) dan berpusat di origin objek.
                float qx = v.uv.x - 0.5;
                float h = v.uv.y;
                float yLocal = lerp(v.uv.y - 0.5, h, _PivotBottom);
                float3 wp = pivot + right * (qx * scale.x) + up * (yLocal * scale.y);
                wp += right * TreeWindOffset(pivot, 0) * h * h;

                // Normal palsu berbentuk kubah supaya billboard terasa bervolume
                o.normalWS = normalize(right * qx * 1.4 + float3(0,1,0) * (h - 0.4) * 1.2 + toCam * 0.8);
                o.posWS = wp;
                o.posCS = TransformWorldToHClip(wp);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);

                float stage = floor(UNITY_ACCESS_INSTANCED_PROP(Props, _Stage) + 0.5);
                float inside;
                float2 uv = TreeAtlasUV(i.uv, stage, float2(_Columns, _Rows), _Atlas_ST, _CropMin.xy, _CropMax.xy, inside);
                half4 tex = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, uv);
                if (_DebugQuad > 1.5) { half4 raw = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, i.uv); return half4(lerp(float3(1,0,1), raw.rgb, raw.a), 1); } // DEBUG 2
                tex.a *= inside;
                if (_DebugQuad > 0.5) return half4(lerp(float3(1,0,1), tex.rgb, step(_Cutoff, tex.a)), 1); // DEBUG
                float2 lc = LeafCutoffFade(_Cutoff);   // gugur: cutoff 0.5 -> 0.9 lalu dither-out; tumbuh: kebalikannya
                float cut = lc.x;
                clip(tex.a - cut);
                if (lc.y < 1.0) clip(lc.y - InterleavedGradientNoise(i.posCS.xy, 0) - 0.0001);
                TreeLODFade(i.posCS);

                float burn = UNITY_ACCESS_INSTANCED_PROP(Props, _Burn);
                float age  = UNITY_ACCESS_INSTANCED_PROP(Props, _Age);

                float3 albedo = tex.rgb * lerp(_BottomTint.rgb, _TopTint.rgb, i.uv.y);
                albedo *= lerp(1.0, _LeafTint.rgb, step(0.001, _LeafTint.a));
                albedo = TreeLeafState(albedo, burn, age);

                float3 V = normalize(_WorldSpaceCameraPos - i.posWS);
                float3 col = TreeSoftLight(albedo, i.normalWS, V, _Wrap, _RimPower, _Translucency);

                // Glow lembut di tepi siluet (alpha rendah dekat cutoff)
                float edge = 1.0 - smoothstep(cut, cut + _EdgeWidth, tex.a);
                col += _GlowColor.rgb * edge * _GlowStrength;

                col = TreeHaze(col, i.posWS);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
