#ifndef FISHING_CAVE_LIGHT
#define FISHING_CAVE_LIGHT

// 由 CaveAtmosphere 每帧写入。
float4 _CaveOpening;     // 天窗中心 xyz，w 为 1 表示正在溶洞里
float4 _CaveOpeningSize; // 天窗的 x、z 半径，水潭波光强度，时钟
float4 _CavePool;        // 水潭中心 xz 和半径 xz

/// 从该点朝太阳看，能否从天窗看到天空。边缘有半影。
float SkylightMask(float3 p)
{
    float3 toSun = _MainLightPosition.xyz;
    if (_CaveOpening.w < 0.5 || toSun.y < 0.02) return 0.0;
    float rise = _CaveOpening.y - p.y;
    if (rise < 0.0) return 1.0;
    float2 hit = p.xz + toSun.xz * (rise / toSun.y);
    float2 d = (hit - _CaveOpening.xz) / _CaveOpeningSize.xy;
    float angle = atan2(d.y, d.x);
    float ragged = 0.05 * sin(angle * 7.0 + 1.3) + 0.04 * sin(angle * 13.0);
    return smoothstep(1.06, 0.90, length(d) + ragged);
}

float Caustic(float2 uv, float t)
{
    float2 p = fmod(uv * 6.2831853, 6.2831853) - 250.0;
    float2 i = p;
    float c = 1.0;
    [unroll] for (int k = 0; k < 4; k++)
    {
        float s = t * (1.0 - 3.5 / (k + 1.0));
        i = p + float2(cos(s - i.x) + sin(s + i.y), sin(s - i.y) + cos(s + i.x));
        c += 1.0 / length(float2(p.x / (sin(i.x + s) / 0.005), p.y / (cos(i.y + s) / 0.005)));
    }
    c = 1.17 - pow(abs(c * 0.25), 1.4);
    return saturate(pow(abs(c), 8.0));
}

/// 天光经水面反射，在水潭四周的岩壁上晃动的波光。
half3 CausticLight(float3 p, float3 n)
{
    float strength = _CaveOpeningSize.z;
    float away = length((p.xz - _CavePool.xy) / max(_CavePool.zw, 1.0));
    float reach = smoothstep(1.30, 0.96, away) * smoothstep(11.0, 0.5, p.y) * smoothstep(-5.0, -0.4, p.y);
    if (_CaveOpening.w < 0.5 || strength * reach < 0.003) return 0.0;
    // 竖直面上的波光随高度拉长。
    float2 uv = p.xz * 0.16 + float2(p.y * 0.11, p.y * 0.07) * (1.0 - abs(n.y));
    float light = Caustic(uv, _CaveOpeningSize.w * 0.55) * (0.45 + 0.55 * saturate(0.6 - n.y * 0.6));
    return half3(0.55, 0.92, 0.95) * (light * reach * strength);
}

/// 标准光照，但主光用几何遮罩代替远处的阴影贴图。
half3 CaveLighting(InputData data, SurfaceData surface, float sunlight)
{
    BRDFData brdf;
    InitializeBRDFData(surface, brdf);
    BRDFData coat = (BRDFData)0;
    half4 shadowMask = half4(1, 1, 1, 1);

    half3 color = GlobalIllumination(brdf, coat, 0.0, data.bakedGI, surface.occlusion, data.positionWS, data.normalWS,
        data.viewDirectionWS, data.normalizedScreenSpaceUV);

    Light sun = GetMainLight(data.shadowCoord, data.positionWS, shadowMask);
    sun.shadowAttenuation = min(sun.shadowAttenuation, sunlight);
    color += LightingPhysicallyBased(brdf, sun, data.normalWS, data.viewDirectionWS);

    #if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
    float open = lerp(1.0, surface.occlusion, 0.6);
    LIGHT_LOOP_BEGIN(count)
        Light light = GetAdditionalLight(lightIndex, data.positionWS, shadowMask);
        color += LightingPhysicallyBased(brdf, light, data.normalWS, data.viewDirectionWS) * open;
    LIGHT_LOOP_END
    #endif

    return color + surface.emission;
}
#endif
