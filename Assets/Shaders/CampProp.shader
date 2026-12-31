Shader "Fishing/CampProp"
{
    // 营地用品：顶点色给颜色，A 为遮蔽。布料有织纹、绒毛边光和车线；木头、皮革关掉织纹，用细节贴图。
    // UV 的 x 是沿车线的距离，y 是到最近一条车线的距离，单位都是米；y 不小于 1 表示没有车线。
    Properties
    {
        _BaseColor ("基础色调", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _Detail ("表面细节（RG 法线，B 高度）", 2D) = "gray" {}
        _DetailScale ("细节密度（每米重复）", Float) = 1.6
        _Relief ("细节凹凸", Range(0, 2)) = 0.35
        _Weave ("织纹强度", Range(0, 1)) = 1
        _WeaveSize ("织纹周期（毫米）", Float) = 2.2
        _Smoothness ("光滑度", Range(0, 1)) = 0.3
        _Sheen ("绒毛边光", Range(0, 1)) = 0.35
        _ThreadColor ("车线", Color) = (0.95, 0.80, 0.52, 1)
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
            half4 _ThreadColor;
            float _DetailScale;
            float _Relief;
            float _Weave;
            float _WeaveSize;
            float _Smoothness;
            float _Sheen;
            float _Cull;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
        };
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
            #include "CaveLight.hlsl"

            TEXTURE2D(_Detail);
            SAMPLER(sampler_Detail);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float3 uvFog : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionOS = input.positionOS.xyz;
                o.normalOS = input.normalOS;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.uvFog = float3(input.uv, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                float3 local = SafeNormalize(input.normalOS);
                float3 w = pow(abs(local), 4.0);
                w /= w.x + w.y + w.z;
                float3 p = input.positionOS;

                float4 x = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, p.zy * _DetailScale);
                float4 y = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, p.xz * _DetailScale);
                float4 z = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, p.xy * _DetailScale);
                float height = x.b * w.x + y.b * w.y + z.b * w.z;
                float3 slope = (float3(0.0, x.g, x.r) * w.x + float3(y.r, 0.0, y.g) * w.y + float3(z.r, z.g, 0.0) * w.z) * 2.0
                    - float3(w.y + w.z, w.x + w.z, w.x + w.y);
                slope *= _Relief;

                // 平纹织物：经纬线交替凸起。离远后一个像素盖住多根线，要淡出以免闪烁。
                float2 cloth = w.y > 0.45 ? p.xz : w.x > w.z ? p.zy : p.xy;
                float2 thread = cloth * (6283.1853 / max(_WeaveSize, 0.1));
                float blur = max(length(ddx(thread)), length(ddy(thread)));
                float weave = _Weave * saturate(1.6 - blur * 0.75);
                float over = sin(thread.x) * sin(thread.y);
                float2 bump = float2(cos(thread.x) * sin(thread.y), sin(thread.x) * cos(thread.y)) * (weave * 0.16);
                slope += w.y > 0.45 ? float3(bump.x, 0.0, bump.y) : w.x > w.z ? float3(0.0, bump.y, bump.x) : float3(bump.x, bump.y, 0.0);

                half3 albedo = input.color.rgb * _BaseColor.rgb;
                albedo *= 0.80 + 0.40 * height + 0.10 * over * weave;

                // 车线：沿缝每隔 9 毫米一针，两侧布料被勒出阴影。
                float2 seam = input.uvFog.xy;
                float width = max(fwidth(seam.y), 0.0004);
                float line_ = 1.0 - smoothstep(0.0014, 0.0014 + width, seam.y);
                float stitch = smoothstep(0.10, 0.16, frac(seam.x / 0.009)) * smoothstep(0.86, 0.80, frac(seam.x / 0.009));
                float near_ = saturate(1.4 - fwidth(seam.x) * 180.0);
                albedo *= 1.0 - 0.38 * exp(-max(seam.y, 0.0) * 160.0) * _Weave;
                albedo = lerp(albedo, _ThreadColor.rgb, line_ * lerp(0.45, stitch, near_) * _Weave);

                float3 n = TransformObjectToWorldNormal(SafeNormalize(local + slope));
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                if (_Cull < 0.5 && facing < 0.0) n = -n;

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.normalWS = n;
                data.viewDirectionWS = view;
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.bakedGI = SampleSH(n);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = saturate(albedo);
                surface.smoothness = _Smoothness * (0.7 + 0.5 * height);
                surface.occlusion = saturate(1.0 - input.color.a);
                surface.alpha = 1.0;
                float fuzz = pow(1.0 - saturate(dot(n, view)), 4.0) * _Sheen;
                surface.emission = albedo * data.bakedGI * (fuzz * surface.occlusion);

                half3 color = CaveLighting(data, surface, SkylightMask(input.positionWS));
                color = MixFog(color, input.uvFog.z);
                return half4(clamp(color, 0.0, 6.0), 1.0);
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
            Cull [_Cull]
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
