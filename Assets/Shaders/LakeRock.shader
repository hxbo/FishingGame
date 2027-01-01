Shader "Fishing/Lake Rock"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 terrain : TEXCOORD0;
        };
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "LakeWeather.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 terrain : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.terrain = input.terrain;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half3 Mountain(float3 p, float3 n, float range, Light sun)
            {
                float2 uv = p.xz + p.y * float2(0.42, 0.65);
                float veins = LakeFbm(uv * 0.24);
                float high = smoothstep(34.0, 72.0, p.y + veins * 16.0);
                float3 base = lerp(float3(0.035, 0.108, 0.095), float3(0.23, 0.27, 0.32), high);
                base *= 0.56 + veins * 0.82;
                // 积雪聚集在缓坡上，陡坡露出暗色岩脊。
                float snow = smoothstep(83.0, 91.0, p.y + (veins - 0.5) * 64.0 + (n.y - 0.55) * 51.0);
                float3 ice = float3(0.86, 0.93, 1.0) * (0.48 + n.y * 0.46 + veins * 0.43);
                base = lerp(base, ice, snow);
                float3 ambient = lerp(float3(0.32, 0.48, 0.66), float3(0.035, 0.062, 0.12), _LakeWeather.x);
                float light = saturate(dot(n, sun.direction) + (veins - 0.5) * 0.28);
                float side = saturate(n.y * 0.45 - n.x * 0.6 + (veins - 0.5) * 0.5);
                float3 color = base * (ambient + sun.color * (light + side * high * 0.39));
                // 山腰以下积雾更浓。保留峰顶的轮廓和日照，即使清晨湖面有雾。
                float valley = exp2(-max(p.y, 0.0) * 0.031);
                float mist = 0.052 * range + valley * (0.26 + 0.71 * _LakeWeather.z);
                float3 haze = lerp(unity_FogColor.rgb, float3(0.21, 0.39, 0.56), high * (1.0 - _LakeWeather.x) * 0.6);
                return lerp(color, haze, saturate(mist));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                // 混合面法线和顶点法线，保留岩石棱角。
                float3 face = cross(ddy(p), ddx(p));
                face *= sign(dot(face, input.normalWS)) * rsqrt(max(dot(face, face), 1e-16));
                float3 n = normalize(lerp(input.normalWS, face, input.terrain.x > 0.5 ? 0.22 : 0.48));
                if (input.terrain.x > 0.5)
                    return half4(Mountain(p, n, input.terrain.x, GetMainLight()), 1.0);

                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                float cavity = input.terrain.y;
                float2 uv = float2(p.x + 0.46 * p.z, p.y + 0.17 * p.x - 0.26 * p.z);
                float grain = LakeFbm(uv * 2.45);
                float ledge = LakeNoise(float2(uv.x * 0.48, uv.y * 2.1 + grain * 1.2));
                float seam = abs(LakeNoise(float2(uv.x + p.y * 0.23, uv.y * 0.21) + grain * 0.36) - 0.5);
                float3 stone = lerp(float3(0.095, 0.109, 0.128), float3(0.49, 0.41, 0.32), grain);
                stone *= (0.54 + ledge * 0.74) * lerp(0.69, 1.0, smoothstep(0.0, 0.13, seam));
                float moss = smoothstep(0.48, 0.97, n.y + grain - 0.41) * smoothstep(0.2, 1.6, p.y);
                stone = lerp(stone, float3(0.086, 0.129, 0.044) * (0.5 + grain), moss);
                stone *= lerp(0.43, 1.0, smoothstep(0.0, 0.75, p.y + grain * 0.35));

                float3 light = SampleSH(n) + sun.color * saturate(dot(n, sun.direction)) * sun.shadowAttenuation;
                float access = (1.0 - cavity) * (0.86 + 0.48 * n.y);
                float3 bounce = float3(0.016, 0.105, 0.12) * saturate(-n.y) * (1.0 - _LakeWeather.x);
                float3 indirect = bounce + float3(0.21, 0.15, 0.09) * _LakeWeather.y * saturate(0.6 + n.x);
                float3 color = stone * (0.012 + light * access + indirect * (1.0 - cavity));
                // 洞内缺少照亮雾气的天光，晨雾中也应看得出洞口的纵深。
                return half4(MixFog(color, input.fog) * (1.0 - 0.48 * cavity), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float3 _LightDirection;

            float4 Vert(Attributes input) : SV_POSITION
            {
                float3 p = TransformObjectToWorld(input.positionOS);
                float3 n = TransformObjectToWorldNormal(input.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection)));
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
