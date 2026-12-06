Shader "Hutan/Sky_Dreamy"
{
    // Skybox dreamy: gradasi horizon->zenith, matahari + bulan, glow senja, bintang, awan lembut.
    // Semua warna mengikuti sistem yang sudah ada:
    //   horizon = _TreeHazeColor (warna kabut per musim) x _TreeDayNight  -> kabut pohon menyatu dengan langit
    //   zenith  = warna material x _TreeDayNight x tint musim
    // Arah matahari/bulan dan tingkat malam dikirim DayNightController (_SkySunDir, _SkyMoonDir, _SkySunColor, _SkyNight).
    Properties
    {
        [Header(Langit)]
        _ZenithColor ("Zenith Siang", Color) = (0.42,0.62,0.95,1)
        _NightZenithColor ("Zenith Malam", Color) = (0.04,0.06,0.18,1)
        _GradientPower ("Kurva Gradasi", Range(0.2,3)) = 0.6
        _SeasonInfluence ("Pengaruh Tint Musim", Range(0,1)) = 0.35

        [Header(Matahari)]
        _SunSize ("Ukuran (radian)", Range(0.005,0.3)) = 0.06
        _SunIntensity ("Intensitas (HDR, untuk bloom)", Range(0,8)) = 3
        _SunGlowPower ("Glow: kerapatan", Range(2,64)) = 10
        _SunGlowStrength ("Glow: kekuatan", Range(0,2)) = 0.6

        [Header(Bulan)]
        _MoonColor ("Warna", Color) = (0.85,0.9,1,1)
        _MoonSize ("Ukuran (radian)", Range(0.005,0.3)) = 0.05
        _MoonIntensity ("Intensitas (HDR)", Range(0,8)) = 2

        [Header(Bintang)]
        _StarDensity ("Kepadatan", Range(0,0.3)) = 0.06
        _StarBrightness ("Kecerahan", Range(0,6)) = 2
        _StarScale ("Skala sel", Range(20,200)) = 90

        [Header(Awan)]
        _CloudCover ("Tutupan", Range(0,1)) = 0.45
        _CloudScale ("Skala", Range(0.2,6)) = 1.6
        _CloudSpeed ("Kecepatan", Range(0,0.2)) = 0.01
        _CloudSoftness ("Kelembutan tepi", Range(0.05,0.6)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Background" "Queue"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Sky"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Global (alpha/flag 0 = belum diisi -> ada nilai cadangan)
            float4 _TreeDayNight;    // rgb pengali cahaya sekitar, a = 1 jika diisi
            float4 _TreeHazeColor;   // warna kabut per musim
            float4 _TreeSeasonTint;
            float4 _SkySunDir;       // xyz = arah MENUJU matahari, w = 1 jika diisi
            float4 _SkyMoonDir;      // xyz = arah MENUJU bulan, w = 1 jika diisi
            float4 _SkySunColor;     // warna cahaya (gradient fase)
            float4 _SkyNight;        // x = tingkat malam 0..1, y = 1 jika diisi

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _NightZenithColor;
                float _GradientPower;
                float _SeasonInfluence;
                float _SunSize;
                float _SunIntensity;
                float _SunGlowPower;
                float _SunGlowStrength;
                float4 _MoonColor;
                float _MoonSize;
                float _MoonIntensity;
                float _StarDensity;
                float _StarBrightness;
                float _StarScale;
                float _CloudCover;
                float _CloudScale;
                float _CloudSpeed;
                float _CloudSoftness;
            CBUFFER_END

            float Hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
            float Hash13(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }

            float Noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash12(i), b = Hash12(i + float2(1, 0)), c = Hash12(i + float2(0, 1)), d = Hash12(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 3; k++) { v += a * Noise2(p); p = p * 2.03 + 11.7; a *= 0.5; }
                return v / 0.875;
            }

            struct Attributes { float4 pos : POSITION; };
            struct Varyings { float4 posCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.posCS = TransformObjectToHClip(v.pos.xyz);
                o.dir = v.pos.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);

                float3 dn = lerp(float3(1,1,1), _TreeDayNight.rgb, step(0.001, _TreeDayNight.a));
                float3 haze = lerp(float3(0.75, 0.82, 0.90), _TreeHazeColor.rgb, step(0.001, _TreeHazeColor.a));
                float3 seasonT = lerp(float3(1,1,1), _TreeSeasonTint.rgb, step(0.001, _TreeSeasonTint.a));
                float night = saturate(_SkyNight.x) * _SkyNight.y;

                // ---- gradasi dasar ----
                float3 horizon = haze * dn;
                float3 zenith = lerp(_ZenithColor.rgb * dn, _NightZenithColor.rgb, night);
                zenith *= lerp(float3(1,1,1), seasonT, _SeasonInfluence);

                float t = pow(saturate(dir.y), _GradientPower);
                float3 col = lerp(horizon, zenith, t);
                col = lerp(col, horizon * 0.85, saturate(-dir.y * 5.0));   // di bawah horizon

                // ---- matahari ----
                float3 sunDir = normalize(_SkySunDir.xyz + 1e-5);
                float sunVis = _SkySunDir.w;
                float sd = saturate(dot(dir, sunDir));
                float3 sunCol = _SkySunColor.rgb;
                float warm = 1.0 + (1.0 - saturate(sunDir.y)) * 1.5;        // glow lebih kuat saat senja/fajar
                float sunAbove = smoothstep(-0.25, 0.05, sunDir.y);
                col += sunCol * pow(sd, _SunGlowPower) * _SunGlowStrength * warm * sunVis * sunAbove;

                float sunAng = acos(clamp(dot(dir, sunDir), -1.0, 1.0));
                float sunDisc = (1.0 - smoothstep(_SunSize * 0.7, _SunSize, sunAng)) * smoothstep(0.0, 0.03, dir.y) * sunVis;

                // ---- bulan ----
                float3 moonDir = normalize(_SkyMoonDir.xyz + 1e-5);
                float moonVis = _SkyMoonDir.w;
                float moonAng = acos(clamp(dot(dir, moonDir), -1.0, 1.0));
                float moonDisc = (1.0 - smoothstep(_MoonSize * 0.7, _MoonSize, moonAng)) * smoothstep(0.0, 0.03, dir.y) * moonVis;
                float moonHalo = pow(saturate(dot(dir, moonDir)), 48.0) * 0.35 * moonVis * smoothstep(-0.1, 0.1, moonDir.y);
                col += _MoonColor.rgb * moonHalo * night;

                // ---- awan ----
                float2 cuv = dir.xz / (dir.y + 0.25) * _CloudScale + _Time.y * _CloudSpeed * float2(1.0, 0.4);
                float dens = smoothstep(1.0 - _CloudCover, 1.0 - _CloudCover + _CloudSoftness, Fbm(cuv));
                dens *= smoothstep(0.02, 0.22, dir.y);
                float3 cloudCol = lerp(horizon * 1.15, lerp(float3(1,1,1), sunCol, 0.35) * dn, 0.55);
                cloudCol += sunCol * pow(sd, 6.0) * 0.5 * sunVis * sunAbove;     // awan di dekat matahari lebih terang
                col = lerp(col, cloudCol, dens * 0.85);

                // ---- bintang (hanya malam, terhalang awan) ----
                float3 sp = dir * _StarScale;
                float3 cell = floor(sp);
                float h = Hash13(cell);
                float3 jitter = (float3(Hash13(cell + 1.7), Hash13(cell + 5.3), Hash13(cell + 9.1)) - 0.5) * 0.6;
                float d = length(frac(sp) - 0.5 - jitter);
                float star = step(1.0 - _StarDensity, h) * (1.0 - smoothstep(0.0, 0.18, d));
                float twinkle = 0.65 + 0.35 * sin(_Time.y * 2.0 + h * 60.0);
                col += star * twinkle * _StarBrightness * night * saturate(dir.y * 4.0) * (1.0 - dens);

                // ---- cakram matahari dan bulan (di depan, tertutup awan sebagian) ----
                float occl = 1.0 - dens * 0.85;
                col += (sunCol * _SunIntensity * sunDisc + _MoonColor.rgb * _MoonIntensity * moonDisc) * occl;

                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
