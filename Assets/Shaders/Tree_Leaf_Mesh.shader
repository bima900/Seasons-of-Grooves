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

            CBUFFER_START(UnityPerMaterial)
                float4 _BottomColor;
                float4 _TopColor;
                float _Wrap;
                float _RimPower;
                float _Translucency;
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
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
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

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
    }
}
