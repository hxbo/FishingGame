Shader "Fishing/CaveGlow"
{
    // 溶洞里叠加发光的薄片：篝火火苗、天窗光束、瀑布水帘。用 _Mode 区分，都不写深度。
    Properties
    {
        [Enum(Flame, 0, Beam, 1, Fall, 2)] _Mode ("类型", Float) = 0
        _Strength ("亮度", Range(0, 8)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One One

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float _Strength;
            CBUFFER_END

            float4 _CaveOpeningSize;
            float4 _CaveBeamDirection; // 光线行进方向
            float4 _CaveBeamColor;

            // positionOS 是薄片的根部；uv.x 为横向 -1 到 1，uv.y 为沿长度 0 到 1；
            // color 依次为随机数、半宽、长度、备用。
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 data : TEXCOORD1;
                float4 screen : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 root = TransformObjectToWorld(input.positionOS.xyz);
                float3 axis = _Mode < 0.5 ? float3(0, 1, 0) : _Mode < 1.5 ? _CaveBeamDirection.xyz : float3(0, -1, 0);
                float reach = input.color.b;
                if (_Mode > 0.5 && _Mode < 1.5) reach = min(root.y / max(-axis.y, 0.08), 70.0);
                float3 middle = root + axis * (reach * input.uv.y);
                float3 toEye = GetCameraPositionWS() - middle;
                float3 side = normalize(cross(axis, toEye) + float3(1e-4, 0, 0));
                float spread = _Mode < 0.5 ? 1.0 : _Mode < 1.5 ? 1.0 + 0.25 * input.uv.y : 0.75 + 0.5 * input.uv.y;
                o.positionWS = middle + side * (input.uv.x * input.color.g * spread);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.data = float4(input.color.rgb, reach);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _CaveOpeningSize.w, seed = input.data.x * 37.0;
                float x = input.uv.x, y = input.uv.y;
                half3 color;

                if (_Mode < 0.5)
                {
                    // 火苗：越往上晃得越厉害，边缘被向上滚动的噪声啃出缺口。
                    float sway = (Noise(float2(seed, y * 2.2 - t * 1.9)) - 0.5) * 1.1 * y + (Noise(float2(seed + 9.0, y * 5.0 - t * 3.4)) - 0.5) * 0.45 * y;
                    float body = pow(max(1.0 - y, 0.0), 0.75) * smoothstep(-0.05, 0.22, y) * 0.78;
                    float edge = 1.0 - abs(x - sway) / max(body, 0.02);
                    float lick = Noise(float2(x * 2.6 + seed, y * 3.0 - t * 2.6)) * 0.65 + Noise(float2(x * 6.0 - seed, y * 7.0 - t * 4.4)) * 0.35;
                    float heat = saturate(edge * 1.25 - lick * (0.35 + 0.85 * y));
                    heat *= step(0.0, edge);
                    color = lerp(half3(0.85, 0.10, 0.01), half3(1.6, 0.62, 0.10), smoothstep(0.05, 0.45, heat));
                    color = lerp(color, half3(2.2, 1.55, 0.62), smoothstep(0.45, 0.95, heat));
                    color *= smoothstep(0.0, 0.18, heat);
                }
                else
                {
                    float2 uv = input.screen.xy / input.screen.w;
                    float behind = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams) - input.screen.w;
                    float soft = saturate(1.0 - x * x);
                    if (_Mode < 1.5)
                    {
                        // 光束：横向柔和，里面有缓慢飘过的明暗，碰到水面和岩石时淡出。
                        float dust = 0.55 + 0.45 * Noise(float2(x * 2.0 + seed, y * 5.0 - t * 0.05)) + 0.25 * Noise(float2(x * 7.0 - seed, y * 2.0 + t * 0.03));
                        float shape = soft * soft * smoothstep(0.0, 0.06, y) * smoothstep(1.0, 0.55, y);
                        color = _CaveBeamColor.rgb * (shape * dust * saturate(behind * 0.35));
                    }
                    else
                    {
                        // 瀑布：几层不同速度的竖向水丝，落得越低越散。
                        float metres = y * input.data.w;
                        float strand = Noise(float2(x * 5.0 + seed, metres * 0.45 - t * 3.6)) * 0.55
                            + Noise(float2(x * 13.0 - seed, metres * 0.9 - t * 5.2)) * 0.45;
                        float veil = smoothstep(0.38 + 0.12 * y, 0.85, strand) * soft * (1.0 - 0.45 * y) + 0.10 * soft * soft;
                        color = (_CaveBeamColor.rgb * 5.0 + half3(0.10, 0.15, 0.18)) * (veil * saturate(behind * 1.2));
                    }
                }
                return half4(color * _Strength, 0.0);
            }
            ENDHLSL
        }
    }
}
