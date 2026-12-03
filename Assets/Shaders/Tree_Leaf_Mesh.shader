Shader "Hutan/Tree_Leaf_Mesh"
{
    // Vertex color mesh daun:
    //   R = gradasi (0 dalam/bawah, 1 luar/atas)
    //   G = bobot angin (0 dekat batang, 1 ujung)
    //   B = fase acak per gumpalan daun
    Properties
    {
        _BottomColor ("Warna Bawah/Dalam", Color) = (0.35,0.6,0.45,1)
        _TopColor ("Warna Atas/Luar", Color) = (0.75,0.95,0.6,1)
        _Wrap ("Wrap Light", Range(0,1)) = 0.6
        _RimPower ("Rim Power", Range(1,8)) = 3
        _Translucency ("Translucency", Range(0,1)) = 0.35
        // [LEAF FILL] rentang tinggi daun di OBJECT space mesh (daun hilang dari bawah saat musim gugur)
        _LeafBottom ("Daun: Dasar (object Y)", Float) = 0
        _LeafTop ("Daun: Puncak (object Y)", Float) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "TreeCommon.hlsl"
            #include "LeafFill.hlsl"   // [LEAF FILL]

            CBUFFER_START(UnityPerMaterial)
                float4 _BottomColor;
                float4 _TopColor;
                float _Wrap;
                float _RimPower;
                float _Translucency;
                float _LeafBottom;   // [LEAF FILL]
                float _LeafTop;      // [LEAF FILL]
            CBUFFER_END

            struct Attributes
            {
                float4 pos : POSITION; float3 normal : NORMAL; float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 posCS : SV_POSITION; float3 posWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1; float grad : TEXCOORD2;
                float posOSy : TEXCOORD3;   // [LEAF FILL]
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
                o.grad = v.color.r;
                o.posOSy = v.pos.y;   // [LEAF FILL] tinggi object-space (tidak ikut goyangan angin)
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                clip(SOG_LeafVisible(i.posOSy, _LeafBottom, _LeafTop));   // [LEAF FILL]
                TreeLODFade(i.posCS);

                float burn = UNITY_ACCESS_INSTANCED_PROP(Props, _Burn);
                float age  = UNITY_ACCESS_INSTANCED_PROP(Props, _Age);

                float3 albedo = TreeLeafState(lerp(_BottomColor.rgb, _TopColor.rgb, i.grad), burn, age);
                float3 V = normalize(_WorldSpaceCameraPos - i.posWS);
                float3 col = TreeSoftLight(albedo, i.normalWS, V, _Wrap, _RimPower, _Translucency);
                col = TreeHaze(col, i.posWS);
                return half4(col, 1);
            }
            ENDHLSL
        }

        // [LEAF FILL] ShadowCaster sendiri (menggantikan UsePass URP/Lit) supaya bayangan daun ikut hilang
        // bersama daunnya. Goyangan angin disamakan dengan pass utama (hapus 4 baris "wp" bila tak ingin bayangan bergoyang).
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "TreeCommon.hlsl"
            #include "LeafFill.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Harus IDENTIK dengan pass ForwardLit (syarat SRP Batcher).
            CBUFFER_START(UnityPerMaterial)
                float4 _BottomColor;
                float4 _TopColor;
                float _Wrap;
                float _RimPower;
                float _Translucency;
                float _LeafBottom;
                float _LeafTop;
            CBUFFER_END

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 pos : POSITION; float3 normal : NORMAL; float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct ShadowVaryings
            {
                float4 posCS : SV_POSITION; float posOSy : TEXCOORD0;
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
                return o;
            }

            half4 fragShadow(ShadowVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                clip(SOG_LeafVisible(i.posOSy, _LeafBottom, _LeafTop));
                TreeLODFade(i.posCS);
                return 0;
            }
            ENDHLSL
        }
    }
}
