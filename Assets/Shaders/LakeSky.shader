Shader "Fishing/Lake Sky"
{
    Properties
    {
        [HideInInspector] _LightDirectionWS ("日月方向", Vector) = (-0.45, 0.35, 0.82, 0)
        [HideInInspector] _CloudDrift ("云层位移", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "LakeWeather.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _LightDirectionWS;
                float _CloudDrift;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float3 vertex : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(vertex);
                o.direction = vertex;
                return o;
            }

            float Stars(float3 ray)
            {
                float2 p = ray.xz / (ray.y + 1.0) * 480.0;
                float seed = LakeHash(floor(p));
                float2 delta = frac(p) - 0.5;
                return smoothstep(0.991, 1.0, seed) * exp(-dot(delta, delta) * 32.0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.direction);
                float3 lightDir = normalize(_LightDirectionWS.xyz);
                float night = _LakeWeather.x, golden = _LakeWeather.y;
                float height = saturate(ray.y);
                float alignment = saturate(dot(ray, lightDir));
                float halo = pow(alignment, 7.0);
                float warmth = golden * (0.32 + 0.68 * halo);

                float3 zenith = lerp(float3(0.026, 0.18, 0.46), float3(0.045, 0.124, 0.29), golden);
                float3 horizon = lerp(float3(0.64, 0.87, 1.02), float3(1.92, 0.57, 0.18), saturate(warmth * 1.28));
                zenith = lerp(zenith, float3(0.003, 0.009, 0.028), night);
                horizon = lerp(horizon, float3(0.036, 0.069, 0.134), night);
                float3 sky = lerp(zenith, horizon, exp2(-height * 7.5));
                if (ray.y <= 0.0) return half4(sky * saturate(1.0 + ray.y * 1.4), 1.0);

                float3 sun = lerp(float3(1.0, 0.94, 0.8), float3(1.0, 0.51, 0.17), golden);
                sun = lerp(sun, float3(0.12, 0.19, 0.31), night);
                float radius = length(ray - lightDir);
                float disk = 1.0 - smoothstep(0.012, 0.014, radius);
                sky += sun * (disk * 9.0 + 1.3 * exp(-radius * 22.0) + 0.22 * halo);
                sky += night * Stars(ray) * smoothstep(0.08, 0.55, height) * 0.72;

                // 两个高度的风场。弯曲投影让远处的云收窄，并在地平线前融入薄雾。
                float2 p = ray.xz / (height + 0.16);
                float2 drift = _CloudDrift * float2(1.0, 0.32);
                float cirrus = LakeFbm(p * float2(1.2, 4.1) - drift * 0.6 + 13.0);
                float3 lit = lerp(float3(1.38, 1.43, 1.5), float3(2.1, 0.82, 0.31), saturate(golden * 1.14));
                lit = lerp(lit, float3(0.072, 0.105, 0.17), night);
                sky = lerp(sky, lit, 0.31 * smoothstep(0.51, 0.79, cirrus) * height);

                float2 uv = p * 2.25 - drift + float2(7.8, 2.5);
                float wisps = LakeFbm(uv * 6.2);
                float field = LakeFbm(uv + (wisps - 0.5) * 0.21) + (wisps - 0.5) * 0.13;
                float edge = 0.508 - 0.037 * _LakeWeather.z;
                float cover = smoothstep(edge, edge + 0.093, field) * smoothstep(0.045, 0.24, height);
                // 沿光线再取一次云量，勾出向阳的亮边，较厚云团的底部偏冷。
                float facing = LakeFbm(uv + lightDir.xz * 0.24 + p * lightDir.y * 0.16);
                float rim = saturate(0.5 + (field - facing) * 3.1 - (field - edge) * 1.9 + (wisps - 0.5) * 0.46);
                float3 shade = lerp(float3(0.32, 0.49, 0.68), float3(0.41, 0.24, 0.32), golden);
                shade = lerp(shade, float3(0.011, 0.022, 0.046), night);
                float3 clouds = lerp(shade, lit, rim);
                clouds += sun * halo * (1.0 - smoothstep(edge, edge + 0.22, field)) * 1.3;
                return half4(lerp(sky, clouds, cover * 0.94), 1.0);
            }
            ENDHLSL
        }
    }
}
