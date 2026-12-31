Shader "Fishing/Sky"
{
    Properties
    {
        _ZenithColor ("天顶颜色", Color) = (0.16, 0.34, 0.62, 1)
        _HorizonColor ("地平线颜色", Color) = (0.66, 0.76, 0.84, 1)
        _GroundColor ("地面反射色", Color) = (0.14, 0.17, 0.19, 1)
        _SunColor ("太阳光晕色", Color) = (1.0, 0.88, 0.68, 1)
        _CloudLightColor ("云层受光色", Color) = (1.0, 0.97, 0.92, 1)
        _CloudShadowColor ("云层暗部色", Color) = (0.45, 0.52, 0.62, 1)
        _SunDir ("太阳方向", Vector) = (0, 0.4, -0.9, 0)
        _MoonDir ("月亮方向", Vector) = (-0.5, 0.55, 0.66, 0)
        _CloudCoverage ("云量", Range(0, 1)) = 0.46
        _CloudTime ("云层飘移", Float) = 0
        _NightFactor ("夜空权重", Range(0, 1)) = 0
        _GoldenFactor ("霞光权重", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                half4 _CloudLightColor;
                half4 _CloudShadowColor;
                float4 _SunDir;
                float4 _MoonDir;
                float _CloudCoverage;
                float _CloudTime;
                float _NightFactor;
                float _GoldenFactor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0.0;
                float amp = 0.52;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 4; i++)
                {
                    sum += ValueNoise(p) * amp;
                    p = mul(rot, p) * 2.05 + float2(17.3, 9.1);
                    amp *= 0.5;
                }
                return sum;
            }

            // 程序化多层云密度，返回 x=云密度，y=受光方向厚度差。
            float2 CloudLayer(float3 dir, float3 lightDir)
            {
                float y = max(dir.y, 0.001);
                float2 uv = dir.xz / (y + 0.16) * 1.15;
                float2 drift = float2(_CloudTime * 0.022, _CloudTime * 0.009);

                float baseCloud = Fbm(uv + drift);
                float wisps = Fbm(uv * 2.3 - drift * 1.4 + 31.7);
                float raw = baseCloud * 0.72 + wisps * 0.28;

                float threshold = lerp(0.68, 0.36, _CloudCoverage);
                float density = smoothstep(threshold, threshold + 0.26, raw);

                // 朝太阳方向采样一次做假体积明暗。
                float2 sampleOff = normalize(lightDir.xz + float2(0.0001, 0.0001)) * 0.18;
                float towardSun = Fbm(uv + sampleOff + drift) * 0.72 + Fbm((uv + sampleOff) * 2.3 - drift * 1.4 + 31.7) * 0.28;
                float lit = saturate(0.55 + (raw - towardSun) * 3.2);

                // 贴近地平线柔化，消除接缝。
                float horizonFade = smoothstep(0.015, 0.18, dir.y);
                return float2(density * horizonFade, lit);
            }

            half3 StarField(float3 dir)
            {
                if (dir.y < 0.02) return 0;
                float3 grid = dir * 135.0;
                float3 cell = floor(grid);
                float3 f = frac(grid) - 0.5;
                float rnd = Hash31(cell);
                if (rnd < 0.968) return 0;

                float3 jitter = (float3(Hash31(cell + 1.7), Hash31(cell + 5.3), Hash31(cell + 9.1)) - 0.5) * 0.55;
                float dist = length(f - jitter);
                float size = lerp(0.07, 0.14, frac(rnd * 37.3));
                float star = smoothstep(size, 0.0, dist);
                float twinkle = 0.72 + 0.28 * sin(_Time.y * (1.8 + frac(rnd * 19.0) * 3.0) + rnd * 62.8);
                half3 tint = lerp(half3(0.78, 0.88, 1.0), half3(1.0, 0.92, 0.78), frac(rnd * 11.7));
                return tint * (star * star * twinkle * smoothstep(0.02, 0.22, dir.y) * 1.35);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.dir = input.positionOS.xyz;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.dir);
                float3 sunDir = normalize(_SunDir.xyz);
                float3 moonDir = normalize(_MoonDir.xyz);

                // 上半球天顶到地平线渐变，下半球过渡到暗地面色。
                float up = saturate(dir.y);
                float horizonPow = pow(1.0 - up, 2.7);
                half3 sky = lerp(_ZenithColor.rgb, _HorizonColor.rgb, horizonPow);

                // 日出日落时的地平线霞光带。
                float sunDot = saturate(dot(dir, sunDir));
                float sunAzimuth = pow(saturate(dot(normalize(float3(dir.x, 0, dir.z) + 1e-4), normalize(float3(sunDir.x, 0, sunDir.z) + 1e-4))), 2.5);
                half3 sunsetBand = _SunColor.rgb * (horizonPow * (0.28 + 0.72 * sunAzimuth) * _GoldenFactor * 0.75);
                sky += sunsetBand;

                // 太阳光晕与日轮（控制 HDR 峰值，避免反射探针在水面引发过曝白斑）。
                float dayVis = 1.0 - _NightFactor;
                float sunHalo = pow(sunDot, 12.0) * 0.28 + pow(sunDot, 110.0) * 0.45;
                float sunDisc = smoothstep(0.9988, 0.9995, dot(dir, sunDir)) * 1.35;
                sky += _SunColor.rgb * ((sunHalo + sunDisc) * dayVis * smoothstep(-0.03, 0.07, dir.y));

                // 夜晚星群与明月。
                if (_NightFactor > 0.01 && dir.y > 0.0)
                {
                    half3 stars = StarField(dir);
                    float moonDot = dot(dir, moonDir);
                    float moonDisc = smoothstep(0.9987, 0.9994, moonDot) * 1.85;
                    float moonHalo = pow(saturate(moonDot), 36.0) * 0.28 + pow(saturate(moonDot), 8.0) * 0.07;
                    half3 moon = half3(0.84, 0.91, 1.0) * (moonDisc + moonHalo) * smoothstep(0.0, 0.1, dir.y);
                    sky += (stars + moon) * _NightFactor;
                }

                // 体积感流云层（自动遮挡后方星星，并呈现金边/银边）。
                if (dir.y > 0.0)
                {
                    float3 activeLight = lerp(sunDir, moonDir, _NightFactor);
                    float2 cloud = CloudLayer(dir, activeLight);
                    float rim = pow(saturate(dot(dir, activeLight)), 6.0);
                    half3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudLightColor.rgb, saturate(cloud.y + rim * 0.45));
                    // 云朵远景自然融入地平线雾色。
                    cloudCol = lerp(cloudCol, _HorizonColor.rgb, horizonPow * 0.48);
                    sky = lerp(sky, cloudCol, cloud.x * 0.88);
                }

                // 下半球平滑过渡到地面色调，供水面与探针反射使用。
                float down = smoothstep(0.02, -0.18, dir.y);
                sky = lerp(sky, _GroundColor.rgb, down);

                return half4(max(sky, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
