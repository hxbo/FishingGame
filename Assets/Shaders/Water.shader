Shader "Fishing/Water"
{
    Properties
    {
        _ShallowColor ("浅水颜色", Color) = (0.24, 0.57, 0.51, 1)
        _DeepColor ("深水颜色", Color) = (0.055, 0.29, 0.34, 1)
        _Clarity ("能见度（米）", Range(0.2, 10)) = 2.2
        _DetailStrength ("细波强度", Range(0, 1)) = 0.35
        _Refraction ("折射强度", Range(0, 0.1)) = 0.03
        _Smoothness ("光滑度", Range(0.5, 1)) = 0.94
        _FoamWidth ("岸边泡沫宽度（米）", Range(0, 1)) = 0.18
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            // 折射已从不透明画面取色，因此直接覆盖写入。
            Blend Off
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "LakeWeather.hlsl"

            #define WAVE_COUNT 4
            #define MAX_RIPPLES 16

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _Clarity;
                float _DetailStrength;
                float _Refraction;
                float _Smoothness;
                float _FoamWidth;
            CBUFFER_END

            // 由 WaterSurface.cs 每帧写入。
            float4 _FishingWaves[WAVE_COUNT];
            float _FishingWaveSpeeds[WAVE_COUNT];
            float4 _FishingRipples[MAX_RIPPLES];
            float _FishingTime;
            // 由 DayCycle.cs 写入的实时反射。
            TEXTURECUBE(_FishingReflection);
            SAMPLER(sampler_FishingReflection);

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 sourceXZ : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            // 必须与 WaterSurface.Displace 保持一致。
            float3 WaveOffset(float2 p)
            {
                float3 sum = 0;
                for (int i = 0; i < WAVE_COUNT; i++)
                {
                    float4 w = _FishingWaves[i];
                    float phase = w.z * dot(w.xy, p) - _FishingWaveSpeeds[i] * _FishingTime;
                    float c = cos(phase) * w.w;
                    sum += float3(w.x * c, sin(phase) * w.w, w.y * c);
                }
                return sum;
            }

            float2 WaveSlope(float2 p)
            {
                float2 slope = 0;
                for (int i = 0; i < WAVE_COUNT; i++)
                {
                    float4 w = _FishingWaves[i];
                    float phase = w.z * dot(w.xy, p) - _FishingWaveSpeeds[i] * _FishingTime;
                    slope += w.xy * (w.z * w.w * cos(phase));
                }
                return slope;
            }

            // 返回噪声值和对 xy 的解析导数。
            float3 NoiseD(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
                float a = LakeHash(cell);
                float b = LakeHash(cell + float2(1, 0));
                float c = LakeHash(cell + float2(0, 1));
                float d = LakeHash(cell + float2(1, 1));
                float k = a - b - c + d;
                return float3(a + (b - a) * u.x + (c - a) * u.y + k * u.x * u.y,
                              du * float2((b - a) + k * u.y, (c - a) + k * u.x));
            }

            float2 DetailSlope(float2 p)
            {
                float t = _FishingTime;
                float2 slope = NoiseD(p * float2(1.1, 2.8) + float2(-t * 0.42, t * 0.38)).yz * 0.48;
                slope += NoiseD(p * float2(2.4, 5.7) + float2(-t * 0.84, -t * 0.66)).yz * 0.32;
                slope += NoiseD(p * float2(5.2, 10.4) + float2(t * 0.55, t * 1.2)).yz * 0.2;
                return slope * float2(0.55, 1.0);
            }

            float2 RippleSlope(float2 p)
            {
                float2 slope = 0;
                for (int i = 0; i < MAX_RIPPLES; i++)
                {
                    float4 r = _FishingRipples[i];
                    float age = _FishingTime - r.z;
                    if (r.w <= 0.0 || age > 5.0) continue;
                    float2 delta = p - r.xy;
                    float dist = max(length(delta), 0.001);
                    // 波包以固定速度向外扩散并逐渐衰减。
                    float offset = dist - age * 0.9;
                    float envelope = exp(-offset * offset * 9.0) * exp(-age * 0.9) * saturate(age * 6.0);
                    slope += delta / dist * (cos(offset * 20.0) * envelope * r.w * 0.6);
                }
                return slope;
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                o.sourceXZ = world.xz;
                world += WaveOffset(world.xz);
                o.positionWS = world;
                o.positionCS = TransformWorldToHClip(world);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // 该屏幕位置的水下场景比水面远多少米；负值表示物体在水面前方。
            float WaterThickness(float2 uv, float surfaceDepth)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams) - surfaceDepth;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 toCamera = GetCameraPositionWS() - input.positionWS;
                float viewDistance = length(toCamera);
                float3 view = toCamera / max(viewDistance, 0.001);

                // 远处减弱细波，避免闪烁。
                float wind = _LakeWeather.w;
                float detailFade = lerp(0.17, 0.67, wind) / (1.0 + viewDistance * 0.09);
                float2 slope = WaveSlope(input.sourceXZ) * lerp(1.0, 0.32, smoothstep(6.0, 62.0, viewDistance))
                    + DetailSlope(input.positionWS.xz) * (_DetailStrength * detailFade)
                    + RippleSlope(input.positionWS.xz);
                float3 normal = normalize(float3(-slope.x, 1.0, -slope.y));

                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float surfaceDepth = LinearEyeDepth(input.positionWS, GetWorldToViewMatrix());
                float straight = WaterThickness(uv, surfaceDepth);

                float2 bend = mul((float3x3)GetWorldToViewMatrix(), float3(normal.x, 0.0, normal.z)).xy;
                float2 bentUV = saturate(uv + bend * _Refraction * saturate(straight));
                float thickness = WaterThickness(bentUV, surfaceDepth);
                // 折射采样到水面前方的物体时，退回未偏移的位置。
                if (thickness < 0.0)
                {
                    bentUV = uv;
                    thickness = straight;
                }
                thickness = max(thickness, 0.0);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light sun = GetMainLight(shadowCoord);
                half3 ambient = SampleSH(half3(0, 1, 0));
                half3 lighting = ambient + sun.color * (saturate(sun.direction.y) * lerp(0.4, 1.0, sun.shadowAttenuation));

                // 透射由光程决定，水体散射色由水深决定，浅滩在斜视时仍有青绿色。
                float depth = thickness * saturate(view.y);
                float3 transmit = exp(-thickness * float3(1.45, 0.78, 0.84) / _Clarity);
                half3 scene = SampleSceneColor(bentUV);
                float shallow = exp(-depth * 1.3);
                half3 body = lerp(_DeepColor.rgb, _ShallowColor.rgb, shallow) * lighting;
                half3 underwater = lerp(body, scene, transmit);

                // 菲涅耳使用较平缓的法线，避免波纹黑白反差过强。
                float3 calm = normalize(float3(normal.x * 0.5, normal.y, normal.z * 0.5));
                float ndv = saturate(dot(calm, view));
                float fresnel = 0.036 + 0.964 * pow(1.0 - ndv, 4.5);
                float3 reflected = reflect(-view, normal);
                reflected.y = abs(reflected.y);
                half roughness = 1.0 - _Smoothness + 0.065 * wind;
                half3 reflection = SAMPLE_TEXTURECUBE_LOD(_FishingReflection, sampler_FishingReflection,
                    reflected, PerceptualRoughnessToMipmapLevel(roughness)).rgb;

                float3 halfway = normalize(sun.direction + view);
                float gloss = exp2(10.0 * _Smoothness + 1.0);
                float spec = pow(saturate(dot(normal, halfway)), gloss) * (gloss + 8.0) / 25.1327;
                half3 glint = sun.color * min(spec * saturate(sun.direction.y * 4.0), 3.5) * sun.shadowAttenuation;

                half3 color = lerp(underwater, reflection, fresnel) + glint * (0.02 + fresnel);

                // 岸边和木桩周围的细碎泡沫。
                float foamNoise = LakeNoise(input.positionWS.xz * 7.0 + _FishingTime * 0.3);
                float foamEdge = 1.0 - saturate(straight * max(view.y, 0.22) / max(_FoamWidth, 0.001));
                float foam = smoothstep(0.46, 0.91, foamEdge * 0.65 + foamNoise * 0.48) * foamEdge;
                color = lerp(color, lighting * 0.75, foam * 0.45);

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
