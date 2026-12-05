Shader "Hutan/Bush_Billboard"
{
    // Semak LOD1: satu quad Y-lock menghadap kamera, texture UTUH (tanpa atlas/crop).
    // Posisi dihitung dari UV, jadi tidak bergantung pada ukuran mesh quad.
    Properties
    {
        _MainTex ("Texture Semak (RGBA)", 2D) = "white" {}
        _BottomTint ("Tint Bawah", Color) = (0.85,0.95,0.9,1)
        _TopTint ("Tint Atas", Color) = (1.1,1.1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.35
        _Tilt ("Condong ke arah kamera", Range(0,1)) = 0.35
        _PivotBottom ("Pivot: 0 = pusat quad, 1 = dasar quad", Range(0,1)) = 0
        _Wrap ("Wrap Light", Range(0,1)) = 0.6
        _RimPower ("Rim Power", Range(1,8)) = 3
        _Translucency ("Translucency", Range(0,1)) = 0.35
        _GlowColor ("Glow Tepi", Color) = (1,0.95,0.8,1)
        _GlowStrength ("Glow Kekuatan", Range(0,1)) = 0.2
        _EdgeWidth ("Lebar Tepi Glow", Range(0.01,0.5)) = 0.2
        _SwayStrength ("Goyang", Range(0,3)) = 0.6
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

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _BottomTint;
                float4 _TopTint;
                float4 _GlowColor;
                float _Cutoff;
                float _Tilt;
                float _PivotBottom;
                float _Wrap;
                float _RimPower;
                float _Translucency;
                float _GlowStrength;
                float _EdgeWidth;
                float _SwayStrength;
            CBUFFER_END

            float4 _BushTint; // global dari FoliageGlobals (alpha 0 = belum diisi)

            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 posCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 normalWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                float4x4 m = UNITY_MATRIX_M;
                float3 pivot = float3(m[0].w, m[1].w, m[2].w);
                float2 scale = float2(length(float3(m[0].x, m[1].x, m[2].x)), length(float3(m[0].y, m[1].y, m[2].y)));

                float3 right = normalize(float3(UNITY_MATRIX_V[0].x, 0, UNITY_MATRIX_V[0].z));
                float3 up = normalize(lerp(float3(0,1,0), UNITY_MATRIX_V[1].xyz, _Tilt));
                float3 toCam = normalize(_WorldSpaceCameraPos - pivot);

                float qx = v.uv.x - 0.5;
                float h = v.uv.y;
                float yLocal = lerp(v.uv.y - 0.5, h, _PivotBottom);
                float3 wp = pivot + right * (qx * scale.x) + up * (yLocal * scale.y);
                wp += right * TreeWindOffset(pivot, 0) * h * h * _SwayStrength;

                o.normalWS = normalize(right * qx * 1.4 + float3(0,1,0) * (h - 0.4) * 1.2 + toCam * 0.8);
                o.posWS = wp;
                o.posCS = TransformWorldToHClip(wp);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                clip(tex.a - _Cutoff);
                TreeLODFade(i.posCS);

                float burn = UNITY_ACCESS_INSTANCED_PROP(Props, _Burn);
                float age  = UNITY_ACCESS_INSTANCED_PROP(Props, _Age);

                float3 albedo = TreeLeafState(tex.rgb * lerp(_BottomTint.rgb, _TopTint.rgb, i.uv.y) * lerp(1.0, _BushTint.rgb, step(0.001, _BushTint.a)), burn, age);
                float3 V = normalize(_WorldSpaceCameraPos - i.posWS);
                float3 col = TreeSoftLight(albedo, i.normalWS, V, _Wrap, _RimPower, _Translucency);

                float edge = 1.0 - smoothstep(_Cutoff, _Cutoff + _EdgeWidth, tex.a);
                col += _GlowColor.rgb * edge * _GlowStrength;

                col = TreeHaze(col, i.posWS);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
