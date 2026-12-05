Shader "Hutan/Tree_Trunk_Billboard"
{
    // Atlas batang: 4 tahap dalam strip horizontal.
    // Default: quad TIDAK menghadap kamera (_FaceCamera = 0) dan menghilang
    // otomatis saat kamera melihat dari atas (batang tertutup tajuk).
    Properties
    {
        _Atlas ("Atlas Batang (4 tahap)", 2D) = "white" {}
        _BottomTint ("Tint Dasar", Color) = (0.85,0.8,0.9,1)
        _TopTint ("Tint Ujung", Color) = (1,1,1,1)
        _Columns ("Atlas: jumlah kolom (1 = tanpa potong)", Float) = 1
        _Rows ("Atlas: jumlah baris", Float) = 1
        _CropMin ("Crop min (U,V) di dalam cell", Vector) = (0,0,0,0)
        _CropMax ("Crop max (U,V) di dalam cell", Vector) = (1,1,0,0)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.4
        _FaceCamera ("Hadap Kamera (0 = diam, 1 = Y-lock)", Range(0,1)) = 0
        _PivotBottom ("Pivot: 0 = pusat quad, 1 = dasar quad", Range(0,1)) = 0
        _DebugQuad ("DEBUG: 1 = area quad, 2 = seluruh texture", Range(0,2)) = 0
        _HideStart ("Mulai Hilang (kemiringan kamera)", Range(0,1)) = 0.7
        _HideEnd ("Hilang Total", Range(0,1)) = 0.9
        _Wrap ("Wrap Light", Range(0,1)) = 0.5
        _RimPower ("Rim Power", Range(1,8)) = 4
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
                float4 _Atlas_ST;
                float _Columns;
                float _Rows;
                float4 _CropMin;
                float4 _CropMax;
                float _Cutoff;
                float _FaceCamera;
                float _PivotBottom;
                float _DebugQuad;
                float _HideStart;
                float _HideEnd;
                float _Wrap;
                float _RimPower;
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

            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 posCS : SV_POSITION; float2 uv : TEXCOORD0;
                float3 posWS : TEXCOORD1; float3 normalWS : TEXCOORD2; float fade : TEXCOORD3;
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

                // Sumbu kanan: milik objek (diam) atau menghadap kamera (Y-lock)
                float3 objRight = normalize(float3(m[0].x, 0, m[2].x));
                float3 camRight = normalize(float3(UNITY_MATRIX_V[0].x, 0, UNITY_MATRIX_V[0].z));
                float3 right = normalize(lerp(objRight, camRight, _FaceCamera));
                float3 toCam = normalize(_WorldSpaceCameraPos - pivot);

                // Hilang saat kamera menunduk (forward kamera mendekati vertikal)
                float3 camFwd = -UNITY_MATRIX_V[2].xyz;
                o.fade = 1.0 - smoothstep(_HideStart, _HideEnd, abs(camFwd.y));

                // Posisi dari UV (0..1), bukan dari vertex mesh.
                float qx = v.uv.x - 0.5;
                float h = v.uv.y;
                float yLocal = lerp(v.uv.y - 0.5, h, _PivotBottom);
                float3 wp = pivot + right * (qx * scale.x) + float3(0,1,0) * (yLocal * scale.y);
                wp += right * TreeWindOffset(pivot, 0) * h * h * 0.4;
                if (o.fade <= 0.0) wp = pivot; // quad runtuh: tidak ada biaya fill

                o.normalWS = normalize(right * qx * 1.2 + float3(toCam.x, 0, toCam.z));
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
                clip(tex.a - _Cutoff);
                clip(i.fade - InterleavedGradientNoise(i.posCS.xy, 0)); // fade dither
                TreeLODFade(i.posCS);

                float burn = UNITY_ACCESS_INSTANCED_PROP(Props, _Burn);
                float3 albedo = TreeTrunkState(tex.rgb * lerp(_BottomTint.rgb, _TopTint.rgb, i.uv.y), burn);

                float3 V = normalize(_WorldSpaceCameraPos - i.posWS);
                float3 col = TreeSoftLight(albedo, i.normalWS, V, _Wrap, _RimPower, 0);
                col = TreeHaze(col, i.posWS);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
