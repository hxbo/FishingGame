Shader "Fishing/Foliage"
{
    Properties
    {
        _BaseColor ("基础色调", Color) = (1, 1, 1, 1)
        _Smoothness ("光滑度", Range(0, 1)) = 0.14
        _WindAmp ("风摆幅度", Range(0, 1)) = 0.18
        _WindFreq ("风摆频率", Range(0.2, 5)) = 1.6
        _Translucency ("背光透射", Range(0, 1)) = 0.28
        _EmissionStrength ("自发光强度", Range(0, 4)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("剔除", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Smoothness;
            float _WindAmp;
            float _WindFreq;
            float _Translucency;
            float _EmissionStrength;
            float _Cull;
        CBUFFER_END

        // 由 WaterSurface / DayCycle 每帧写入的全局风力与时钟。
        float _FishingTime;
        float _FishingWind;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
        };

        float3 ApplyWind(float3 worldPos, float weight)
        {
            float w = weight * _WindAmp * (0.28 + _FishingWind * 1.15);
            if (w <= 0.0001) return worldPos;
            float t = _FishingTime * _WindFreq;
            float phase = worldPos.x * 0.27 + worldPos.z * 0.21;
            float gust = sin(t + phase) + 0.42 * sin(t * 2.13 + phase * 1.9 + worldPos.y * 0.7);
            float cross = cos(t * 0.87 + worldPos.z * 0.31 - worldPos.x * 0.19);
            worldPos.x += gust * w;
            worldPos.z += cross * w * 0.65;
            worldPos.y -= abs(gust) * w * 0.14;
            return worldPos;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);
                worldPos = ApplyWind(worldPos, input.color.a);
                o.positionWS = worldPos;
                o.positionCS = TransformWorldToHClip(worldPos);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                float nLenSq = dot(input.normalWS, input.normalWS);
                float3 n = nLenSq > 1e-6 ? input.normalWS * rsqrt(nLenSq) : float3(0.0, 1.0, 0.0);
                if (_Cull < 0.5 && facing < 0.0) n = -n;

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.normalWS = n;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.bakedGI = SampleSH(n);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = saturate(input.color.rgb * _BaseColor.rgb);
                surface.metallic = 0.0;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1.0;
                surface.alpha = 1.0;

                // 树叶与芦苇逆光透射 + 溶洞晶簇/荧光蘑菇自发光。
                Light sun = GetMainLight(data.shadowCoord);
                float backLit = pow(saturate(dot(data.viewDirectionWS, -sun.direction)), 2.5);
                surface.emission = surface.albedo * sun.color * (backLit * _Translucency * (0.35 + 0.65 * sun.shadowAttenuation))
                    + surface.albedo * _EmissionStrength;

                half3 color = UniversalFragmentPBR(data, surface).rgb;
                color = MixFog(color, input.fogFactor);
                color = clamp(color, 0.0, 6.0);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull [_Cull]
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            float3 _LightDirection;

            float4 Vert(Attributes input) : SV_POSITION
            {
                float3 worldPos = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.color.a);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(worldPos, normalWS, _LightDirection));
                return ApplyShadowClamping(positionCS);
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull [_Cull]
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(Attributes input) : SV_POSITION
            {
                float3 worldPos = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.color.a);
                return TransformWorldToHClip(worldPos);
            }

            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
}
