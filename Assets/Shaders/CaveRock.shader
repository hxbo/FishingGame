Shader "Fishing/CaveRock"
{
    // 溶洞岩石：顶点色给出大块颜色，A 为遮蔽；三向投影的岩石贴图补上裂纹和颗粒，
    // 再叠加潮湿反光、苔藓、水面映上来的波光，以及天窗漏下的日光。
    Properties
    {
        _BaseColor ("基础色调", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _Detail ("岩石细节（RG 法线，B 高度，A 斑驳）", 2D) = "gray" {}
        _DetailScale ("细节密度（每米重复）", Float) = 0.42
        _Relief ("凹凸强度", Range(0, 3)) = 1.25
        _Smoothness ("干燥处光滑度", Range(0, 1)) = 0.16
        _Wetness ("潮湿程度", Range(0, 1)) = 0.55
        _Moss ("苔藓", Range(0, 1)) = 0.6
        _MossColor ("苔藓颜色", Color) = (0.16, 0.27, 0.10, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _MossColor;
            float _DetailScale;
            float _Relief;
            float _Smoothness;
            float _Wetness;
            float _Moss;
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

            // 三向投影。slope 是高度场的负梯度，直接加到法线上即可，与面的朝向无关。
            void Triplanar(float3 p, float3 w, out float3 slope, out float2 value)
            {
                float4 x = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, p.zy);
                float4 y = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, p.xz + 0.37);
                float4 z = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, p.xy + 0.71);
                float2 nx = x.rg * 2.0 - 1.0, ny = y.rg * 2.0 - 1.0, nz = z.rg * 2.0 - 1.0;
                slope = float3(0.0, nx.y, nx.x) * w.x + float3(ny.x, 0.0, ny.y) * w.y + float3(nz.x, nz.y, 0.0) * w.z;
                value = x.ba * w.x + y.ba * w.y + z.ba * w.z;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 flat_ = SafeNormalize(input.normalWS);
                float3 w = pow(abs(flat_), 5.0);
                w /= w.x + w.y + w.z;

                float3 fineSlope, broadSlope;
                float2 fine, broad;
                Triplanar(p * _DetailScale, w, fineSlope, fine);
                Triplanar(p.zxy * (_DetailScale * 0.19), w.zxy, broadSlope, broad);
                broadSlope = broadSlope.yzx;

                // 潮湿：水线附近最湿，其余是沿岩壁往下淌的水痕和地面的积水洼。
                float upward = saturate(flat_.y);
                float streak = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, float2((p.x + p.z) * 0.21, p.y * 0.022)).b;
                float shore = 1.0 - smoothstep(0.02, 0.32, p.y + (broad.x - 0.5) * 0.25);
                float trickle = smoothstep(0.56, 0.74, streak) * (1.0 - upward);
                float puddle = smoothstep(0.35, 0.28, broad.x) * smoothstep(0.93, 0.99, flat_.y);
                float wet = saturate(max(max(shore, trickle * 0.85), puddle) * _Wetness * 1.6 + _Wetness * 0.12);

                float3 n = SafeNormalize(flat_ + (fineSlope * (1.0 - puddle * 0.95) + broadSlope * (0.8 - 0.75 * puddle)) * _Relief);

                half3 albedo = input.color.rgb * _BaseColor.rgb;
                albedo *= 0.62 + 0.62 * fine.x + 0.22 * (broad.y - 0.5) + 0.20 * (fine.y - 0.5);
                albedo = lerp(albedo, albedo * half3(1.12, 0.98, 0.80), smoothstep(0.5, 0.8, broad.y) * 0.5);

                // 苔藓长在朝上、潮湿、靠近地面的地方，随颗粒边缘散开。
                float moss = smoothstep(0.42, 0.72, upward * 0.62 + broad.y * 0.55 + (fine.x - 0.5) * 0.30)
                    * smoothstep(0.12, 0.45, p.y) * smoothstep(7.0, 2.5, p.y) * (1.0 - puddle) * _Moss;
                albedo = lerp(albedo, _MossColor.rgb * (0.55 + 0.9 * fine.x), moss * 0.85);
                albedo *= lerp(1.0, 0.58, wet * (1.0 - moss * 0.5));

                InputData data = (InputData)0;
                data.positionWS = p;
                data.normalWS = n;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                data.shadowCoord = TransformWorldToShadowCoord(p);
                data.bakedGI = SampleSH(n);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                float cavity = lerp(1.0, saturate(fine.x * 1.7), 0.55);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = saturate(albedo);
                // 只有积水洼像镜面。远处一个像素盖住很多起伏时要变粗糙，否则湿石头满是闪烁的亮点。
                float smooth_ = lerp(_Smoothness * (0.6 + 0.8 * fine.x), lerp(0.60, 0.90, puddle), wet * (1.0 - moss));
                float3 across = ddx(n), down = ddy(n);
                float spread = min((dot(across, across) + dot(down, down)) * 0.4, 0.3);
                surface.smoothness = 1.0 - pow(saturate(pow(1.0 - smooth_, 4.0) + spread), 0.25);
                surface.occlusion = saturate(1.0 - input.color.a) * cavity;
                surface.alpha = 1.0;

                // 岩壁不透光，日光只从天窗进来；按几何关系直接算，远处不受阴影贴图距离限制。
                float sunlight = SkylightMask(p);
                surface.emission = surface.albedo * CausticLight(p, n) * surface.occlusion;

                half3 color = CaveLighting(data, surface, sunlight);
                color = MixFog(color, input.fogFactor);
                return half4(clamp(color, 0.0, 6.0), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            // 洞壁是朝内的单层网格，从外面照进来的光要靠背面挡住。
            Cull Off
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            float3 _LightDirection;

            float4 Vert(Attributes input) : SV_POSITION
            {
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(input.positionOS.xyz), normalWS, _LightDirection));
                return ApplyShadowClamping(positionCS);
            }

            half4 Frag() : SV_Target { return 0; }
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
