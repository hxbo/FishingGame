Shader "Fishing/Fish"
{
    // 参数由 FishVisual.cs 按鱼种写入，网格数据的含义见 FishMesh.cs。
    Properties
    {
        [Enum(Body, 0, Fin, 1, Eye, 2)] _Part ("部位", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("剔除", Float) = 2
        _AlphaToMask ("半透明鳍膜", Float) = 0

        _BackColor ("背部", Color) = (0.29, 0.32, 0.31, 1)
        _SideColor ("体侧", Color) = (0.61, 0.65, 0.63, 1)
        _BellyColor ("腹部", Color) = (0.88, 0.89, 0.85, 1)
        _FinColor ("鳍", Color) = (0.44, 0.47, 0.45, 1)
        _IrisColor ("虹膜", Color) = (0.79, 0.64, 0.29, 1)
        _PatternColor ("花纹", Color) = (0.11, 0.13, 0.13, 1)

        _Skin ("鳞片行数、深度、光泽、湿滑", Vector) = (24, 1, 0.5, 0.72)
        _Pattern ("横纹数、强度、竖纹数、强度", Vector) = (0, 0, 0, 0)
        _Spots ("斑点密度、强度、鳍不透明度、鳃裂", Vector) = (20, 0, 0.6, 0)
        _Mouth ("嘴线高度、斜率、长度、张开", Vector) = (0, 0.25, 0.05, 0.12)
        _Head ("鳃盖位置、眼睛前后、眼睛高度、眼睛大小", Vector) = (0.25, 0.42, 0.04, 0.017)
        _Swim ("相位、摆幅、弯曲、力度", Vector) = (0, 0.05, 0, 0.3)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BackColor;
            half4 _SideColor;
            half4 _BellyColor;
            half4 _FinColor;
            half4 _IrisColor;
            half4 _PatternColor;
            float4 _Skin;
            float4 _Pattern;
            float4 _Spots;
            float4 _Mouth;
            float4 _Head;
            float4 _Swim;
            float _Part;
            float _Cull;
            float _AlphaToMask;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 uv : TEXCOORD0;
            float4 mask : COLOR;
        };

        // 摆动必须与 FishVisual.SwayAt 保持一致，否则鱼线会和鱼嘴脱开。
        void Deform(inout float3 p, inout float3 n, float4 mask)
        {
            float beat = _Swim.x;
            float z = p.z;
            float side = sign(p.x);

            // 软鳍条和触须随水流飘动，胸鳍缓慢划水。
            float soft = mask.g * (0.35 + _Swim.w);
            p.x += soft * 0.02 * sin(beat * 0.7 + z * 16.0 + p.y * 11.0);
            p.y += mask.b * soft * 0.03 * sin(beat * 0.5 + z * 9.0);
            p.y += mask.a * mask.g * 0.035 * sin(beat * 0.45);
            p.x += mask.a * mask.g * 0.02 * side * cos(beat * 0.45);

            float back = saturate(0.5 - z);
            float reach = 0.08 + back * back;
            float angle = beat - back * 4.2;
            float bend = z - 0.05;
            p.x += sin(angle) * _Swim.y * reach + _Swim.z * 0.35 * bend * bend;
            float slope = (cos(angle) * 4.2 * reach - sin(angle) * 2.0 * back) * _Swim.y + _Swim.z * 0.7 * bend;
            n.z -= slope * n.x;
            n = normalize(n);
        }

        float Hash(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float Noise(float2 p)
        {
            float2 cell = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
        }

        /// 鳍的不透明度；ridge 为鳍条的隆起程度。
        float FinAlpha(float4 uv, out float ridge)
        {
            float u = uv.x, v = uv.y, rays = uv.z;
            ridge = 1.0;
            if (rays < 0.5) return 1.0;

            float x = u * rays;
            float wave = 1.0 - abs(frac(x) * 2.0 - 1.0);
            // 软鳍条向边缘分叉。
            float forked = 1.0 - abs(frac(x * 2.0 + 0.5) * 2.0 - 1.0);
            bool spine = u < uv.w;
            float profile = spine ? wave : lerp(wave, forked, smoothstep(0.35, 0.75, v));
            float blur = saturate(fwidth(x) * 1.5);
            ridge = lerp(smoothstep(0.45, 0.9, profile), 0.4, blur);

            // 鳍膜在鳍条之间内凹，硬棘部分更明显。
            float edge = 1.0 - (spine ? 0.3 : 0.08) * (1.0 - wave) - 0.03 * Noise(float2(x * 1.7, 3.0));
            float width = max(fwidth(v), 0.0001);
            float cut = saturate((edge - v) / width + 0.5);
            float membrane = lerp(1.0, _Spots.z, smoothstep(0.0, 0.4, v));
            return cut * lerp(membrane, 1.0, ridge * 0.8);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            // 鳍膜用多重采样实现半透明，仍在不透明队列里，隔着水面也能看到。
            AlphaToMask [_AlphaToMask]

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
                float4 uv : TEXCOORD3;
                float4 mask : TEXCOORD4;
                float fogFactor : TEXCOORD5;
            };

            struct Look
            {
                half3 albedo;
                half metallic;
                half smoothness;
                half occlusion;
                half alpha;
                // 逆光时透过来的颜色。
                half3 through;
                float3 normal;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 p = input.positionOS.xyz, n = input.normalOS;
                Deform(p, n, input.mask);
                output.positionWS = TransformObjectToWorld(p);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(n);
                output.rest = input.positionOS.xyz;
                output.uv = input.uv;
                output.mask = input.mask;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            /// 按高度在贴图坐标上的斜率扰动法线，不需要切线。
            float3 Bump(float3 n, float3 position, float2 uv, float2 slope)
            {
                float3 px = ddx(position), py = ddy(position);
                float2 ux = ddx(uv), uy = ddy(uv);
                float3 a = cross(py, n), b = cross(n, px);
                float3 t = a * ux.x + b * uy.x;
                float3 s = a * ux.y + b * uy.y;
                float size = max(dot(t, t), dot(s, s));
                if (size < 1e-20) return n;
                return normalize(n - (t * slope.x + s * slope.y) * (sign(dot(px, a)) * rsqrt(size)));
            }

            /// 交错重叠的鳞片，靠头的压住靠尾的。返回边缘明暗。
            float Scales(float2 p, out float2 slope, out float2 id)
            {
                float nearest = 1e5, shade = 1.0;
                slope = 0;
                id = 0;
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float2 q = p + 0.5 * k;
                    float2 cell = floor(q);
                    float dy = (q.y - cell.y - 0.5) * 2.0;
                    [unroll] for (int j = 0; j < 2; j++)
                    {
                        float center = cell.x + 0.5 - j;
                        float dx = (q.x - center) / 0.62;
                        float d = dx * dx + dy * dy;
                        float order = center - 0.5 * k;
                        if (d < 1.0 && order < nearest)
                        {
                            nearest = order;
                            shade = 1.0 - smoothstep(0.68, 1.0, d);
                            slope = float2(0.45 - 0.9 * dx, -0.7 * dy);
                            id = float2(cell.x - j + 57.0 * k, cell.y + 31.0 * k);
                        }
                    }
                }
                return shade;
            }

            /// 花纹强度：横纹、竖纹和斑点。
            float Marks(float s, float row, float3 rest, float onBody)
            {
                float2 plane = rest.zy;
                float warp = Noise(plane * 14.0) - 0.5;
                float marks = 0.0;

                if (_Pattern.y > 0.0)
                {
                    float stripe = cos((row + warp * 0.02) * _Pattern.x * TWO_PI) * 0.5 + 0.5;
                    float broken = smoothstep(0.12, 0.3, Noise(float2(plane.x * 26.0, floor(row * _Pattern.x + 0.5) * 7.0)));
                    marks = smoothstep(0.55, 0.8, stripe) * broken * smoothstep(0.3, 0.42, row) * onBody * _Pattern.y;
                }
                if (_Pattern.w > 0.0)
                {
                    float bar = cos((s + warp * 0.05) * _Pattern.z * TWO_PI) * 0.5 + 0.5;
                    float fade = smoothstep(0.22, 0.6, row) * lerp(0.3, 1.0, onBody);
                    marks = max(marks, smoothstep(0.45, 0.85, bar + warp * 0.4) * fade * _Pattern.w);
                }
                if (_Spots.y > 0.0)
                {
                    float2 p = plane * _Spots.x;
                    float spots;
                    if (_Spots.x < 20.0)
                    {
                        // 不规则的云斑。
                        spots = smoothstep(0.52, 0.68, Noise(p) * 0.65 + Noise(p * 2.7 + 9.0) * 0.35);
                    }
                    else
                    {
                        float nearest = 1.0;
                        float2 cell = floor(p);
                        [unroll] for (int y = -1; y <= 1; y++)
                        {
                            [unroll] for (int x = -1; x <= 1; x++)
                            {
                                float2 other = cell + float2(x, y);
                                float2 jitter = float2(Hash(other), Hash(other + 19.7)) * 0.7 + 0.15;
                                float radius = 0.7 + 0.8 * Hash(other + 7.3);
                                nearest = min(nearest, length(p - other - jitter) / radius);
                            }
                        }
                        spots = 1.0 - smoothstep(0.2, 0.34, nearest);
                    }
                    marks = max(marks, spots * smoothstep(0.12, 0.4, row) * _Spots.y);
                }
                return saturate(marks);
            }

            Look BodyLook(Varyings input, float3 n, float3 view)
            {
                Look look = (Look)0;
                float s = input.uv.x, h = input.uv.y, row = input.uv.w;
                float vertical = h * 2.0 - 1.0;
                float3 rest = input.rest;
                bool barbel = input.mask.b > 0.5;

                // 背深腹浅，交界处略有起伏。
                float level = h + (Noise(rest.zy * 22.0) - 0.5) * 0.06;
                half3 color = lerp(_BellyColor.rgb, _SideColor.rgb, smoothstep(0.1, 0.46, level));
                color = lerp(color, _BackColor.rgb, smoothstep(0.56, 0.93, level));

                float edge = _Head.x * (1.0 - 0.2 * (vertical + 0.1) * (vertical + 0.1));
                float onBody = smoothstep(edge - 0.01, edge + 0.03, s);
                if (!barbel) color = lerp(color, _PatternColor.rgb, Marks(s, row, rest, onBody));
                color *= 0.9 + 0.2 * Noise(rest.zy * 70.0);

                float occlusion = 1.0, shimmer = 0.5;
                float scaleMask = input.mask.r;
                if (scaleMask > 0.0 && _Skin.x > 0.0)
                {
                    float2 p = input.uv.zw * _Skin.x;
                    float2 slope, id;
                    float shade = Scales(p, slope, id);
                    // 远看时鳞片小于一个像素，淡出细节避免闪烁。
                    float2 grain = fwidth(p);
                    float detail = scaleMask * saturate(1.6 - 2.0 * max(grain.x, grain.y));
                    shimmer = lerp(0.5, Hash(id), detail);
                    slope += (float2(Hash(id + 3.1), Hash(id + 5.7)) - 0.5) * 0.5;
                    n = Bump(n, input.positionWS, p, slope * 0.3 * _Skin.y * detail);
                    occlusion = lerp(1.0, lerp(0.5, 1.0, shade), detail * saturate(_Skin.y));
                    color *= lerp(1.0, 0.86 + 0.28 * shimmer, detail);
                }

                // 侧线：一串细小的感觉孔。
                float lateral = row - (0.53 + 0.05 * smoothstep(0.55, 0.2, s));
                float pores = 0.55 + 0.45 * cos(input.uv.z * max(_Skin.x, 24.0) * TWO_PI);
                float lateralLine = exp(-lateral * lateral / 0.00006) * pores * onBody * (1.0 - smoothstep(0.93, 1.0, s));
                color *= 1.0 - 0.4 * lateralLine;

                // 鳃盖后缘的阴影和前鳃盖的浅沟。
                if (!barbel)
                {
                    float sides = 1.0 - smoothstep(0.6, 0.95, abs(vertical));
                    if (_Spots.w < 0.5)
                    {
                        float gap = (s - edge - 0.003) / 0.005;
                        float groove = (s - edge * 0.76) / 0.004;
                        occlusion *= 1.0 - (0.6 * exp(-gap * gap) + 0.18 * exp(-groove * groove)) * sides;
                    }
                    else
                    {
                        // 鲨鱼没有鳃盖，是五道鳃裂。
                        float x = (s - _Head.x * 0.84) / (_Head.x * 0.055);
                        float slit = abs(frac(x - 0.12 * vertical) - 0.5);
                        float inside = step(0.0, x) * step(x, 5.0) * (1.0 - smoothstep(0.42, 0.55, abs(vertical + 0.05)));
                        float cut = (1.0 - smoothstep(0.06, 0.16, slit)) * inside;
                        color *= 1.0 - 0.85 * cut;
                        occlusion *= 1.0 - 0.8 * cut;
                    }

                    // 眼眶和鼻孔。
                    float2 eye = (rest.zy - _Head.yz) / _Head.w;
                    occlusion *= lerp(0.45, 1.0, smoothstep(0.95, 1.35, length(eye)));
                    float2 nostril = (rest.zy - _Head.yz - float2((0.5 - _Head.y) * 0.45, _Head.w * 0.35)) / float2(0.0035, 0.0025);
                    occlusion *= lerp(0.35, 1.0, smoothstep(0.6, 1.2, length(nostril)));

                    // 嘴：上下唇之间是口腔，唇边颜色略浅。
                    if (s < _Mouth.z)
                    {
                        float above = rest.y - (_Mouth.x - _Mouth.y * s);
                        float open = _Mouth.w * (_Mouth.z - s);
                        float soften = max(fwidth(above), 0.0006);
                        float inside = smoothstep(-open - soften, -open, above) * (1.0 - smoothstep(0.0, soften, above));
                        inside *= 1.0 - smoothstep(0.9, 1.0, s / _Mouth.z);
                        float lip = exp(-pow(max(above, -open - above) / 0.006, 2.0));
                        color = lerp(color, color * 1.15 + 0.02, lip * 0.5);
                        color = lerp(color, half3(0.09, 0.025, 0.022), inside);
                        occlusion *= lerp(1.0, 0.45, inside);
                    }
                }

                // 鱼体的银光来自鳞片下的反光层：体侧最强，随视角带一点虹彩。
                float sheen = _Skin.z * (1.0 - smoothstep(0.6, 0.95, h)) * (barbel ? 0.0 : lerp(0.6, 1.0, onBody));
                float facing = saturate(dot(n, view));
                half3 rainbow = 0.5 + 0.5 * cos(TWO_PI * (facing * 1.3 + shimmer * 0.25 + half3(0.0, 0.33, 0.67)));
                color = lerp(color, color * (0.72 + 0.6 * rainbow), sheen * 0.35);

                look.albedo = saturate(color);
                look.metallic = sheen * 0.45;
                look.smoothness = _Skin.w * lerp(0.9, 1.05, shimmer);
                look.occlusion = occlusion;
                look.alpha = 1.0;
                look.normal = n;
                return look;
            }

            Look FinLook(Varyings input, float3 n)
            {
                Look look = (Look)0;
                float ridge;
                look.alpha = FinAlpha(input.uv, ridge);
                clip(look.alpha - 0.02);

                float u = input.uv.x, v = input.uv.y;
                bool solid = input.uv.z < 0.5;
                half3 color = _FinColor.rgb * lerp(0.72, 1.2, solid ? 0.6 : ridge);
                // 根部过渡到体色，边缘略深。
                color = lerp(lerp(_SideColor.rgb, _BackColor.rgb, 0.5), color, smoothstep(0.0, 0.3, v));
                color *= lerp(1.0, 0.72, smoothstep(0.75, 1.0, v));
                float speckle = smoothstep(0.55, 0.72, Noise(input.rest.zy * max(_Spots.x, 16.0) * 2.0));
                color = lerp(color, _PatternColor.rgb, speckle * _Spots.y * 0.55);

                if (!solid)
                {
                    float side = cos(u * input.uv.z * TWO_PI) * saturate(1.0 - fwidth(u * input.uv.z) * 1.5);
                    n = Bump(n, input.positionWS, input.uv.xy, float2(side * 0.35, 0.0));
                }
                look.albedo = saturate(color);
                look.smoothness = solid ? _Skin.w * 0.85 : 0.6;
                look.occlusion = lerp(0.7, 1.0, smoothstep(0.0, 0.25, v));
                look.through = solid ? 0.0 : color * (1.0 - ridge * 0.6) * 0.8;
                look.normal = n;
                return look;
            }

            Look EyeLook(Varyings input, float3 n)
            {
                Look look = (Look)0;
                float2 p = input.uv.xy;
                float r = length(p);
                // 瞳孔略向前方拉长，和真鱼一样。
                float pupil = length(float2(p.x > 0.0 ? p.x * 0.82 : p.x, p.y));
                float soften = max(fwidth(r), 0.02);

                float fibre = Noise(float2(atan2(p.y, p.x) * 9.0, r * 5.0));
                half3 iris = _IrisColor.rgb * (0.65 + 0.5 * fibre) * lerp(1.35, 0.6, smoothstep(0.42, 0.88, r));
                // 上半部分被眼眶遮住，颜色更深。
                iris *= lerp(1.0, 0.45, smoothstep(0.1, 0.8, p.y));
                float black = 1.0 - smoothstep(0.4 - soften, 0.4 + soften, pupil);
                float rim = smoothstep(0.84, 0.95, r);
                look.albedo = lerp(lerp(iris, 0.004, black), _BackColor.rgb * 0.35, rim);
                look.metallic = 0.35 * (1.0 - black) * (1.0 - rim);
                look.smoothness = 0.94;
                look.occlusion = 1.0;
                look.alpha = 1.0;
                look.normal = n;
                return look;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);

                Look look;
                if (_Part < 0.5) look = BodyLook(input, n, view);
                else if (_Part < 1.5) look = FinLook(input, n);
                else look = EyeLook(input, n);

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = look.normal;
                data.viewDirectionWS = view;
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.fogCoord = input.fogFactor;
                data.bakedGI = SampleSH(look.normal);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);
                data.preExposureMultiplier = GetPreExposureMultiplier();

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = look.albedo;
                surface.metallic = look.metallic;
                surface.smoothness = saturate(look.smoothness);
                surface.occlusion = look.occlusion;
                surface.normalTS = half3(0, 0, 1);
                surface.alpha = 1.0;

                Light sun = GetMainLight(data.shadowCoord);
                surface.emission = look.through * sun.color * (saturate(-dot(look.normal, sun.direction)) * sun.shadowAttenuation);

                half3 color = UniversalFragmentPBR(data, surface).rgb;
                color = MixFog(color, input.fogFactor);
                return half4(color, look.alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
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
                float3 p = input.positionOS.xyz, n = input.normalOS;
                Deform(p, n, input.mask);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(p), TransformObjectToWorldNormal(n), _LightDirection));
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

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 p = input.positionOS.xyz, n = input.normalOS;
                Deform(p, n, input.mask);
                output.positionCS = TransformObjectToHClip(p);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Part > 0.5 && _Part < 1.5)
                {
                    float ridge;
                    clip(FinAlpha(input.uv, ridge) - 0.3);
                }
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
