Shader "Fishing/LanternGlass"
{
    // 点亮的马灯玻璃罩：中间是火苗的亮芯，往边缘过渡成琥珀色，不会是一整块死白。
    // 顶点色 R 沿高度给出亮芯的宽度，上下两头收窄。
    Properties
    {
        [HDR] _Core ("火苗颜色", Color) = (2.6, 1.65, 0.72, 1)
        [HDR] _Edge ("玻璃边缘颜色", Color) = (0.62, 0.22, 0.045, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Core;
            half4 _Edge;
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

            float4 _CaveOpeningSize; // w 为时钟

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half height : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.height = input.color.r;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = SafeNormalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                // 只看水平方向，俯视时亮芯仍然是竖着的一条。
                float facing = saturate(dot(normalize(n.xz + 1e-4), normalize(v.xz + 1e-4)));
                float t = _CaveOpeningSize.w;
                float sway = 0.03 * sin(t * 7.3 + input.positionWS.y * 30.0) + 0.02 * sin(t * 12.1);
                float across = sqrt(saturate(1.0 - facing * facing)) + sway;
                float core = smoothstep(input.height * 0.95 + 0.02, input.height * 0.30, across);
                half3 color = lerp(_Edge.rgb * (0.45 + 0.55 * facing), _Core.rgb, core);
                // 玻璃边缘的一道反光。
                color += pow(1.0 - saturate(dot(n, v)), 4.0) * half3(0.30, 0.24, 0.16);
                return half4(color, 1.0);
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
