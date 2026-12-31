Shader "Fishing/Hand"
{
    // 手套、皮肤和衣袖。网格数据的含义见 HandModels.cs 的 Surface。
    Properties
    {
        _ClothColor ("布料", Color) = (0.25, 0.28, 0.32, 1)
        _LeatherColor ("掌心皮革", Color) = (0.30, 0.22, 0.16, 1)
        _TrimColor ("腕带、护垫、包边", Color) = (0.10, 0.11, 0.12, 1)
        _ThreadColor ("车线", Color) = (0.80, 0.45, 0.18, 1)
        _SkinColor ("皮肤", Color) = (0.87, 0.67, 0.55, 1)
        _DeepColor ("皮肤暗部", Color) = (0.55, 0.25, 0.18, 1)
        _NailColor ("指甲", Color) = (0.93, 0.76, 0.69, 1)
        _Weave ("布纹周期（毫米）", Float) = 1.7
        _Wrinkle ("布料细皱", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ClothColor;
            half4 _LeatherColor;
            half4 _TrimColor;
            half4 _ThreadColor;
            half4 _SkinColor;
            half4 _DeepColor;
            half4 _NailColor;
            float _Weave;
            float _Wrinkle;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 mask : COLOR;
            float4 detail : TEXCOORD0;
            float4 rest : TEXCOORD1;
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 rest : TEXCOORD2;
                float4 detail : TEXCOORD3;
                float4 mask : TEXCOORD4;
                float fogFactor : TEXCOORD5;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.rest = input.rest.xyz;
                output.detail = input.detail;
                output.mask = input.mask;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float3 p)
            {
                float3 cell = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 a = float4(Hash(cell), Hash(cell + float3(1, 0, 0)), Hash(cell + float3(0, 1, 0)), Hash(cell + float3(1, 1, 0)));
                float4 b = float4(Hash(cell + float3(0, 0, 1)), Hash(cell + float3(1, 0, 1)), Hash(cell + float3(0, 1, 1)), Hash(cell + float3(1, 1, 1)));
                float4 c = lerp(a, b, f.z);
                float2 d = lerp(c.xy, c.zw, f.y);
                return lerp(d.x, d.y, f.x);
            }

            float Line(float x, float width)
            {
                float t = x / width;
                return exp(-t * t);
            }

            /// 立体网眼：直接用三维坐标，不需要展开贴图。
            float Mesh3D(float3 rest)
            {
                float3 q = rest * (TWO_PI * 1000.0 / _Weave);
                return dot(sin(q), cos(q.yzx)) * 0.66;
            }

            /// 车线：沿缝线一段段的线迹。
            float Stitch(float4 detail)
            {
                float dash = smoothstep(0.12, 0.26, abs(frac(detail.y / 0.0036) - 0.5));
                return Line(detail.x - 0.0017, 0.00042) * dash;
            }

            /// 关节处的皮肤褶皱。沿手指 1 和 2 处是关节。
            float Creases(float4 detail, float3 rest)
            {
                float a = detail.w + (Noise(rest * 420.0) - 0.5) * 0.05;
                float x = abs(a - 1.0) < abs(a - 2.0) ? a - 1.0 : a - 2.0;
                float back = Line(x + 0.115, 0.016) * 0.5 + Line(x + 0.06, 0.017) * 0.8 + Line(x, 0.02) + Line(x - 0.055, 0.017) * 0.8 + Line(x - 0.11, 0.016) * 0.5;
                float front = Line(x + 0.018, 0.016) + 0.8 * Line(x - 0.03, 0.016);
                return lerp(front * 1.2, back, smoothstep(-0.25, 0.35, detail.z));
            }

            /// 指甲的边界，正值在指甲内。
            float NailShape(float4 detail)
            {
                float2 p = abs(detail.xy);
                float inside = 1.0 - pow(pow(p.x, 2.8) + pow(p.y, 2.8), 1.0 / 2.8);
                return detail.w > 2.0 && detail.z > 0.15 ? inside : -1.0;
            }

            /// 表面起伏（米），用来扰动法线。
            float Height(float3 rest, float4 detail, float4 mask, float fine)
            {
                if (mask.r > 0.5)
                {
                    float nail = NailShape(detail);
                    float plate = smoothstep(-0.05, 0.06, nail) * 0.00022 - Line(nail + 0.03, 0.05) * 0.00012;
                    float pores = (Noise(rest * 1500.0) - 0.5) * 0.00004 * fine * (1.0 - smoothstep(-0.1, 0.0, nail));
                    return plate + pores - Creases(detail, rest) * 0.00016;
                }

                float soft = (1.0 - mask.g) * (1.0 - mask.b);
                float h = Mesh3D(rest) * 0.00007 * fine * soft;
                // 皮革是细小的颗粒。
                h += (Noise(rest * 1100.0) - 0.5) * 0.0001 * fine * mask.b;
                // 腕带和护垫是更细密的织带。
                h += Mesh3D(rest * 1.45) * 0.00006 * fine * mask.g;
                h += (Noise(rest * float3(130.0, 95.0, 150.0)) + 0.5 * Noise(rest * 290.0) - 0.75) * 0.0011 * _Wrinkle * (1.0 - mask.g * 0.75);
                // 拼缝下凹，两侧被线拉得微微起皱。
                float pucker = sin(detail.y * TWO_PI / 0.0036) * Line(detail.x, 0.0028);
                h += -0.00035 * Line(detail.x, 0.0006) + 0.00005 * pucker + 0.00018 * Stitch(detail);
                return h;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 rest = input.rest;
                float4 detail = input.detail, mask = input.mask;

                // 远看时布纹小于一个像素，淡出细节避免闪烁。
                float3 rx = ddx(rest), ry = ddy(rest);
                float4 dx = ddx(detail), dy = ddy(detail);
                float pixel = max(length(rx), length(ry)) * 1000.0;
                float fine = saturate(1.5 - 2.6 * pixel / _Weave);

                float h = Height(rest, detail, mask, fine);
                float2 slope = float2(Height(rest + rx, detail + dx, mask, fine), Height(rest + ry, detail + dy, mask, fine)) - h;
                float3 px = ddx(input.positionWS), py = ddy(input.positionWS);
                float3 a = cross(py, n), b = cross(n, px);
                float area = dot(px, a);
                float3 bumped = abs(area) * n - sign(area) * (slope.x * a + slope.y * b);
                n = dot(bumped, bumped) > 1e-24 ? normalize(bumped) : n;

                half ao = mask.a;
                half3 color;
                half smoothness, specular = 0.0;
                float skin = step(0.5, mask.r);
                half3 through = 0.0;

                if (skin > 0.5)
                {
                    float nail = NailShape(detail);
                    float tip = smoothstep(2.35, 2.9, detail.w);
                    float joint = Line(detail.w - 1.0, 0.17) + Line(detail.w - 2.0, 0.15);
                    float blotch = Noise(rest * 210.0) * 0.6 + Noise(rest * 520.0) * 0.4;
                    color = _SkinColor.rgb * (0.94 + 0.12 * blotch);
                    // 指尖、关节和指腹血色更足。
                    float flush = saturate(0.55 * tip + 0.45 * joint * saturate(detail.z + 0.4) + 0.3 * saturate(-detail.z)) * (0.7 + 0.6 * blotch);
                    color *= lerp(half3(1.0, 1.0, 1.0), half3(1.0, 0.77, 0.71), flush * 0.75);
                    color *= 1.0 - 0.22 * saturate(Creases(detail, rest));

                    float edge = max(fwidth(nail), 0.02);
                    float plate = smoothstep(-edge, edge, nail);
                    half3 nailColor = _NailColor.rgb;
                    // 甲根的半月和长出来的甲缘偏白。
                    float moon = 1.0 - smoothstep(0.75, 0.95, length(float2(detail.x / 0.62, (detail.y - 1.0) / 0.5)));
                    float white = smoothstep(-0.70, -0.78, detail.y + 0.12 * detail.x * detail.x);
                    nailColor = lerp(nailColor, half3(0.95, 0.88, 0.83), saturate(moon * 0.5 + white * 0.75));
                    color = lerp(color, nailColor, plate);
                    color *= 1.0 - 0.38 * Line(nail + 0.02, 0.07);

                    smoothness = lerp(0.36, 0.56, plate);
                    // 阴影里的皮肤偏暖红，不是灰黑。
                    color = lerp(color * _DeepColor.rgb * 1.5, color, smoothstep(0.0, 0.85, ao));
                    through = color * half3(0.85, 0.30, 0.18);
                }
                else
                {
                    float weave = Mesh3D(rest);
                    float worn = Noise(rest * 85.0) * 0.6 + Noise(rest * 230.0) * 0.4;
                    half3 cloth = _ClothColor.rgb * (0.84 + 0.32 * worn) * (1.0 + 0.16 * weave * fine);
                    half3 leather = _LeatherColor.rgb * (0.78 + 0.44 * worn) * (0.92 + 0.16 * Noise(rest * 900.0));
                    half3 trim = _TrimColor.rgb * (0.9 + 0.2 * worn) * (1.0 + 0.35 * detail.z);
                    color = lerp(cloth, leather, mask.b);
                    color = lerp(color, trim, mask.g);

                    float groove = Line(detail.x, 0.00075);
                    color *= 1.0 - 0.55 * groove;
                    float thread = saturate(Stitch(detail) * 1.25);
                    color = lerp(color, _ThreadColor.rgb * (0.85 + 0.3 * worn), thread);

                    smoothness = lerp(lerp(0.12, 0.34, mask.b), 0.36, mask.g);
                    // 布料边缘的绒毛感。
                    float rim = pow(1.0 - saturate(dot(n, view)), 3.0);
                    color += color * rim * 0.8 * (1.0 - mask.g);
                    ao *= 1.0 - 0.3 * groove;
                }

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = n;
                data.viewDirectionWS = view;
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.fogCoord = input.fogFactor;
                data.bakedGI = SampleSH(n);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);
                data.preExposureMultiplier = GetPreExposureMultiplier();

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = saturate(color * lerp(0.55, 1.0, ao));
                surface.metallic = 0.0;
                surface.smoothness = smoothness;
                surface.occlusion = ao;
                surface.normalTS = half3(0, 0, 1);
                surface.alpha = 1.0;

                // 皮肤的明暗交界处透出血色，光线会绕过去一点。
                Light sun = GetMainLight(data.shadowCoord);
                float facing = dot(n, sun.direction);
                float wrapped = saturate((facing + 0.4) / 1.4) - saturate(facing);
                surface.emission = through * sun.color * (wrapped * sun.shadowAttenuation * ao);

                half3 lit = UniversalFragmentPBR(data, surface).rgb;
                return half4(MixFog(lit, input.fogFactor), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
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
