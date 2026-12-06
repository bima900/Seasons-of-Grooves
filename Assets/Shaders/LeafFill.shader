// Shader daun (URP) dengan efek "isi dari bawah" musiman. Dipakai untuk:
//   - tajuk pohon placeholder
//   - material daun LOD0 (mesh 3D) DAN LOD1/LOD2 (billboard SpriteRenderer) pada prefab pohon
// Atur _LeafBottom / _LeafTop per material = tinggi dasar & puncak daun di OBJECT space
//   (mesh: koordinat vertex mesh; billboard: tinggi sprite dalam unit, pivot di kaki).
// Nilai cover/arah global dari LeafCoverGlobals, jadi tidak ada biaya per pohon dan SRP Batcher tetap jalan.
// Catatan: untuk SpriteRenderer, flipX tidak didukung shader ini.
Shader "SeasonsOfGrooves/LeafFill"
{
    Properties
    {
        [MainTexture] _MainTex ("Texture (alpha = bentuk daun)", 2D) = "white" {}
        [MainColor] _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        _LeafBottom ("Dasar daun (object Y)", Float) = 0
        _LeafTop ("Puncak daun (object Y)", Float) = 3
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LeafFill.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _Cutoff;
                float _LeafBottom;
                float _LeafTop;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  posOSy     : TEXCOORD2;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS, false);
                OUT.posOSy = IN.positionOS.y;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                clip(SOG_LeafVisible(IN.posOSy, _LeafBottom, _LeafTop));

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) * _Color * IN.color;
                clip(tex.a - _Cutoff);

                // Sprite tidak punya normal -> tanpa pencahayaan. Mesh: half-lambert dua sisi + ambient SH.
                float3 n = IN.normalWS;
                if (dot(n, n) > 0.0001)
                {
                    n = normalize(n);
                    Light mainLight = GetMainLight();
                    half ndl = saturate(abs(dot(n, mainLight.direction))) * 0.6h + 0.4h;
                    half3 lit = mainLight.color * ndl + SampleSH(n) * 0.5h;
                    tex.rgb *= saturate(lit);
                }
                return half4(tex.rgb, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
