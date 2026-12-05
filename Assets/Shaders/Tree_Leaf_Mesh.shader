Shader "Hutan/Tree_Leaf_Mesh"
{
    // Leaf cards: quad/plane kecil bertekstur dedaunan (alpha-test), dua sisi.
    // Vertex color mesh daun:
    //   R = gradasi (0 dalam/bawah, 1 luar/atas)
    //   G = bobot angin (0 dekat batang, 1 ujung)
    //   B = fase acak per kartu/gumpalan daun
    // UV0 = pemetaan texture leaf card.
    Properties
    {
        _LeafTex ("Leaf Card (RGBA, alpha = bentuk daun)", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.4
        _BottomColor ("Warna Bawah/Dalam", Color) = (0.35,0.6,0.45,1)
        _TopColor ("Warna Atas/Luar", Color) = (0.75,0.95,0.6,1)
        _Wrap ("Wrap Light", Range(0,1)) = 0.6
        _RimPower ("Rim Power", Range(1,8)) = 3
        _Translucency ("Translucency", Range(0,1)) = 0.35
        _SphereNormal ("Normal Bola (0 = normal kartu, 1 = bola kanopi)", Range(0,1)) = 0.7
        _CanopyCenter ("Pusat Kanopi (object space)", Vector) = (0,1.5,0,0)
        // [LEAF FILL] rentang tinggi daun di OBJECT space mesh (daun hilang dari bawah saat musim gugur)
        _LeafBottom ("Daun: Dasar (object Y)", Float) = 0
        _LeafTop ("Daun: Puncak (object Y)", Float) = 3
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
            #include "LeafFill.hlsl"   // [LEAF FILL]

            TEXTURE2D(_LeafTex); SAMPLER(sampler_LeafTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _LeafTex_ST;
                float _Cutoff;
                float4 _BottomColor;
                float4 _TopColor;
                float _Wrap;
                float _RimPower;
                float _Translucency;
                float _SphereNormal;
                float4 _CanopyCenter;
                float _LeafBottom;   // [LEAF FILL]
                float _LeafTop;      // [LEAF FILL]
            CBUFFER_END

            float4 _LeafTint; // global dari FoliageGlobals (alpha 0 = belum diisi)

            struct Attributes
            {
                float4 pos : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 posCS : SV_POSITION; float3 posWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1; float grad : TEXCOORD2;
                float posOSy : TEXCOORD3;   // [LEAF FILL]
                float2 uv : TEXCOORD4;
                float3 sphereWS : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                float3 wp = TransformObjectToWorld(v.pos.xyz);
                float3 pivot = float3(UNITY_MATRIX_M[0].w, UNITY_MATRIX_M[1].w, UNITY_MATRIX_M[2].w);
                float w = TreeWindOffset(pivot, v.color.b) * v.color.g * v.color.g;
                wp.x += w;
                wp.y += abs(w) * -0.3;

                o.posWS = wp;
                o.posCS = TransformWorldToHClip(wp);
                o.normalWS = TransformObjectToWorldNormal(v.normal);
                // Normal bola: arah dari pusat kanopi ke vertex -> shading lembut seperti gumpalan awan
                o.sphereWS = TransformObjectToWorldNormal(normalize(v.pos.xyz - _CanopyCenter.xyz));
                o.grad = v.color.r;
                o.posOSy = v.pos.y;   // [LEAF FILL] tinggi object-space (tidak ikut goyangan angin)
                o.uv = TRANSFORM_TEX(v.uv, _LeafTex);
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                clip(SOG_LeafVisible(i.posOSy, _LeafBottom, _LeafTop));   // [LEAF FILL]

                half4 tex = SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, i.uv);
                clip(tex.a - _Cutoff);
                TreeLODFade(i.posCS);

                float burn = UNITY_ACCESS_INSTANCED_PROP(Props, _Burn);
                float age  = UNITY_ACCESS_INSTANCED_PROP(Props, _Age);

                float3 albedo = TreeLeafState(tex.rgb * lerp(_BottomColor.rgb, _TopColor.rgb, i.grad) * lerp(1.0, _LeafTint.rgb, step(0.001, _LeafTint.a)), burn, age);

                // Sisi belakang kartu: balik normal kartu (normal bola tidak perlu dibalik)
                float3 cardN = i.normalWS * IS_FRONT_VFACE(facing, 1.0, -1.0);
                float3 N = normalize(lerp(cardN, i.sphereWS, _SphereNormal));

                float3 V = normalize(_WorldSpaceCameraPos - i.posWS);
                float3 col = TreeSoftLight(albedo, N, V, _Wrap, _RimPower, _Translucency);
                col = TreeHaze(col, i.posWS);
                return half4(col, 1);
            }
            ENDHLSL
        }

        // [LEAF FILL] ShadowCaster sendiri supaya bayangan daun ikut hilang bersama daunnya,
        // dan bentuk bayangan mengikuti alpha leaf card.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "TreeCommon.hlsl"
            #include "LeafFill.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_LeafTex); SAMPLER(sampler_LeafTex);

            // Harus IDENTIK dengan pass ForwardLit (syarat SRP Batcher).
            CBUFFER_START(UnityPerMaterial)
                float4 _LeafTex_ST;
                float _Cutoff;
                float4 _BottomColor;
                float4 _TopColor;
                float _Wrap;
                float _RimPower;
                float _Translucency;
                float _SphereNormal;
                float4 _CanopyCenter;
                float _LeafBottom;
                float _LeafTop;
            CBUFFER_END

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 pos : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct ShadowVaryings
            {
                float4 posCS : SV_POSITION; float posOSy : TEXCOORD0; float2 uv : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings vertShadow(ShadowAttributes v)
            {
                ShadowVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                float3 wp = TransformObjectToWorld(v.pos.xyz);
                float3 pivot = float3(UNITY_MATRIX_M[0].w, UNITY_MATRIX_M[1].w, UNITY_MATRIX_M[2].w);
                float w = TreeWindOffset(pivot, v.color.b) * v.color.g * v.color.g;
                wp.x += w;
                wp.y += abs(w) * -0.3;

                float3 nWS = TransformObjectToWorldNormal(v.normal);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - wp);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(wp, nWS, lightDir));
            #if UNITY_REVERSED_Z
                posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.posCS = posCS;
                o.posOSy = v.pos.y;
                o.uv = TRANSFORM_TEX(v.uv, _LeafTex);
                return o;
            }

            half4 fragShadow(ShadowVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                clip(SOG_LeafVisible(i.posOSy, _LeafBottom, _LeafTop));
                clip(SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, i.uv).a - _Cutoff);
                TreeLODFade(i.posCS);
                return 0;
            }
            ENDHLSL
        }
    }
}
