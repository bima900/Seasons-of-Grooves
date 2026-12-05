Shader "Hutan/Grass_Cross"
{
    // Rumput: 3 plane bersilang 60 derajat (bentuk heksagonal), alpha-test, dua sisi.
    // Juga dipakai untuk BATANG BUNGA (2 plane silang): set _WindFromRoot = 1.
    // UV.y: 0 pangkal -> 1 ujung (dipakai untuk gradasi warna dan bobot goyang).
    Properties
    {
        _MainTex ("Kartu Rumput (RGBA)", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.4
        _BaseColor ("Warna Pangkal", Color) = (0.3,0.5,0.45,1)
        _TipColor ("Warna Ujung", Color) = (0.75,0.95,0.55,1)
        _ColorVariation ("Variasi Warna per Rumpun", Range(0,0.5)) = 0.15
        _Wrap ("Wrap Light", Range(0,1)) = 0.7
        _RimPower ("Rim Power", Range(1,8)) = 3
        _Translucency ("Translucency", Range(0,1)) = 0.4
        _SwayStrength ("Goyang", Range(0,3)) = 1
        _SwayPow ("Goyang: kurva tinggi", Range(1,4)) = 2
        _WindFromRoot ("Angin dari akar (1 untuk bunga)", Range(0,1)) = 0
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

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Cutoff;
                float4 _BaseColor;
                float4 _TipColor;
                float _ColorVariation;
                float _Wrap;
                float _RimPower;
                float _Translucency;
                float _SwayStrength;
                float _SwayPow;
                float _WindFromRoot;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            float4 _GrassTint; // global dari FoliageGlobals (alpha 0 = belum diisi)

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

            struct Attributes { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 posCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2; float rnd : TEXCOORD3;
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

                float h = pow(saturate(v.uv.y), _SwayPow);
                float3 wsrc = lerp(wp, root, _WindFromRoot);
                float2 wind = float2(TreeWindOffset(wsrc, rnd), TreeWindOffset(wsrc.zyx * 1.3, rnd + 0.3) * 0.6);
                wp.xz += wind * h * _SwayStrength;
                wp.y -= length(wind) * h * 0.3 * _SwayStrength;

                o.posWS = wp;
                o.posCS = TransformWorldToHClip(wp);
                o.normalWS = TransformObjectToWorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.rnd = rnd;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                clip(tex.a - _Cutoff);

                float fade = 1.0 - smoothstep(_FadeStart, _FadeEnd, distance(_WorldSpaceCameraPos, i.posWS));
                clip(fade - InterleavedGradientNoise(i.posCS.xy, 0));
                TreeLODFade(i.posCS);

                float burn = UNITY_ACCESS_INSTANCED_PROP(Props, _Burn);
                float age  = UNITY_ACCESS_INSTANCED_PROP(Props, _Age);

                float3 albedo = tex.rgb * lerp(_BaseColor.rgb, _TipColor.rgb, saturate(i.uv.y));
                albedo *= 1.0 + (i.rnd - 0.5) * 2.0 * _ColorVariation;
                albedo *= lerp(1.0, _GrassTint.rgb, step(0.001, _GrassTint.a));
                albedo = TreeLeafState(albedo, burn, age);

                float3 N = normalize(float3(i.normalWS.x * 0.3, 1.0, i.normalWS.z * 0.3)); // condong ke atas = lembut
                float3 V = normalize(_WorldSpaceCameraPos - i.posWS);
                float3 col = TreeSoftLight(albedo, N, V, _Wrap, _RimPower, _Translucency);
                col = TreeHaze(col, i.posWS);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
