Shader "Fishing/CaveCrystal"
{
    // 半透明质感的水晶：用折射方向在内部取样得到棉絮和裂面，边缘菲涅耳发亮。不透明绘制，不需要排序。
    Properties
    {
        _BaseColor ("基础色调", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _Detail ("岩石细节", 2D) = "gray" {}
        _Smoothness ("光滑度", Range(0, 1)) = 0.9
        _EmissionStrength ("内部辉光", Range(0, 4)) = 1.1
        _DetailSize ("内部纹理密度", Float) = 1
        [Toggle] _ObjectSpace ("纹理跟着物体走", Float) = 0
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
            float _EmissionStrength;
            float _DetailSize;
            float _ObjectSpace;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "CaveLight.hlsl"

            TEXTURE2D(_Detail);
            SAMPLER(sampler_Detail);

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
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = SafeNormalize(input.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float ndv = saturate(dot(n, view));

                // 沿折射方向往里走两步，看到的内部随视角移动，有厚度感。
                float3 inward = refract(-view, n, 0.66);
                float3 origin = input.positionWS;
                if (_ObjectSpace > 0.5)
                {
                    // 拿在手里转动的宝石，内部纹理要跟着一起转。
                    origin = TransformWorldToObject(origin);
                    inward = SafeNormalize(TransformWorldToObjectDir(inward, false));
                }
                float3 a = origin * _DetailSize + inward * 0.05, b = origin * _DetailSize + inward * 0.16;
                float cloud = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, a.xy * 1.9 + a.z * 1.3).b;
                float flaw = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, b.zy * 1.1 - b.x * 0.9).b;
                float inside = smoothstep(0.25, 0.80, cloud) * 0.65 + smoothstep(0.52, 0.72, flaw) * 0.75;

                half3 tint = input.color.rgb * _BaseColor.rgb;
                float rim = pow(1.0 - ndv, 3.0);

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.normalWS = n;
                data.viewDirectionWS = view;
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.bakedGI = SampleSH(n);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                SurfaceData surface = (SurfaceData)0;
                // color.a = 0 为纯晶莹水晶（兼容溶洞大晶簇），color.a = 1 为哑光粗糙伴生母岩/晶洞玄武岩壳。
                float rock = saturate(input.color.a);
                float crystal = 1.0 - rock;
                float rockGrain = lerp(0.56, 1.28, cloud * 0.65 + flaw * 0.35);
                float crystalSmooth = clamp(lerp(_Smoothness * 0.84, _Smoothness, smoothstep(0.18, 0.85, flaw)), 0.52, 0.95);
                float rockSmooth = lerp(0.10, 0.24, flaw);
                surface.albedo = lerp(saturate(tint * lerp(0.46, 0.64, inside)), saturate(tint * rockGrain), rock);
                surface.smoothness = lerp(crystalSmooth, rockSmooth, rock);
                surface.occlusion = 1.0;
                surface.alpha = 1.0;
                surface.emission = (tint * (_EmissionStrength * (0.14 + 0.76 * inside))
                    + saturate(tint + 0.20) * (rim * 0.48 * _EmissionStrength)) * crystal;

                // 在湖边没有洞顶遮挡，太阳直接照得到。
                float sunlight = _CaveOpening.w < 0.5 ? 1.0 : SkylightMask(input.positionWS);
                half3 color = CaveLighting(data, surface, sunlight);
                color = MixFog(color, input.fogFactor);
                return half4(clamp(color, 0.0, 6.0), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(Attributes input) : SV_POSITION { return TransformObjectToHClip(input.positionOS.xyz); }
            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
}
