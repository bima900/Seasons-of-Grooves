Shader "Hutan/Flower_Petal"
{
    // Kelopak: satu plane DATAR di puncak batang. Dua warna acak per bunga (dari posisi), pusat bunga radial.
    // Samakan _SwayStrength dan _SwayPow dengan material batang (Grass_Cross), dan isi _FlowerHeight = tinggi batang.
    Properties
    {
        _PetalTex ("Kelopak (RGBA, alpha = bentuk)", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.4
        _ColorA ("Warna Kelopak A", Color) = (1,0.75,0.85,1)
        _ColorB ("Warna Kelopak B", Color) = (1,0.9,0.6,1)
        _CenterColor ("Warna Pusat", Color) = (1,0.8,0.3,1)
        _CenterSize ("Ukuran Pusat", Range(0,0.5)) = 0.12
        _Wrap ("Wrap Light", Range(0,1)) = 0.8
        _RimPower ("Rim Power", Range(1,8)) = 2.5
        _Translucency ("Translucency", Range(0,1)) = 0.6
        _FlowerHeight ("Tinggi batang (object Y)", Float) = 0.5
        _SwayStrength ("Goyang", Range(0,3)) = 1
        _SwayPow ("Goyang: kurva tinggi", Range(1,4)) = 2
        _FadeStart ("Hilang: mulai (jarak)", Float) = 25
        _FadeEnd ("Hilang: habis (jarak)", Float) = 40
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

            TEXTURE2D(_PetalTex); SAMPLER(sampler_PetalTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _PetalTex_ST;
                float _Cutoff;
                float4 _ColorA;
                float4 _ColorB;
                float4 _CenterColor;
                float _CenterSize;
                float _Wrap;
                float _RimPower;
                float _Translucency;
                float _FlowerHeight;
                float _SwayStrength;
                float _SwayPow;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            float4 _PetalTint;   // global dari FoliageGlobals (alpha 0 = belum diisi)
            float4 _FlowerBloom; // x = mekar 0..1, y = 1 jika global sudah diisi

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 posCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float rnd : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                float3 wp = TransformObjectToWorld(v.pos.xyz);
                float3 root = float3(UNITY_MATRIX_M[0].w, UNITY_MATRIX_M[1].w, UNITY_MATRIX_M[2].w);
                float rnd = Hash21(root.xz);

                // Rumus goyang sama dengan batang (angin dari akar) supaya kelopak ikut puncak batang
                float h = pow(saturate(v.pos.y / max(_FlowerHeight, 0.001)), _SwayPow);
                float2 wind = float2(TreeWindOffset(root, rnd), TreeWindOffset(root.zyx * 1.3, rnd + 0.3) * 0.6);
                wp.xz += wind * h * _SwayStrength;
                wp.y -= length(wind) * h * 0.3 * _SwayStrength;

                o.posWS = wp;
                o.posCS = TransformWorldToHClip(wp);
                o.uv = TRANSFORM_TEX(v.uv, _PetalTex);
                o.rnd = rnd;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 tex = SAMPLE_TEXTURE2D(_PetalTex, sampler_PetalTex, i.uv);
                clip(tex.a - _Cutoff);
                float bloom = lerp(1.0, _FlowerBloom.x, _FlowerBloom.y);
                clip(bloom - frac(i.rnd * 7.31 + 0.17)); // tiap bunga mekar di ambang berbeda

                float fade = 1.0 - smoothstep(_FadeStart, _FadeEnd, distance(_WorldSpaceCameraPos, i.posWS));
                clip(fade - InterleavedGradientNoise(i.posCS.xy, 0));
                TreeLODFade(i.posCS);

                float burn = UNITY_ACCESS_INSTANCED_PROP(Props, _Burn);

                float3 petal = lerp(_ColorA.rgb, _ColorB.rgb, i.rnd) * tex.rgb * lerp(1.0, _PetalTint.rgb, step(0.001, _PetalTint.a));
                float center = 1.0 - smoothstep(_CenterSize, _CenterSize + 0.06, distance(i.uv, float2(0.5, 0.5)));
                float3 albedo = TreeTrunkState(lerp(petal, _CenterColor.rgb, center), burn); // bunga tidak ikut tint daun

                float3 V = normalize(_WorldSpaceCameraPos - i.posWS);
                float3 col = TreeSoftLight(albedo, float3(0, 1, 0), V, _Wrap, _RimPower, _Translucency);
                col = TreeHaze(col, i.posWS);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
