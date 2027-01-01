#ifndef FISHING_LAKE_WEATHER_INCLUDED
#define FISHING_LAKE_WEATHER_INCLUDED

// DayCycle 每帧同步夜色、晨昏、雾和风。全零时为晴天，便于编辑器预览。
float4 _LakeWeather;

float LakeHash(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float LakeNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = LakeHash(cell);
    float b = LakeHash(cell + float2(1, 0));
    float c = LakeHash(cell + float2(0, 1));
    float d = LakeHash(cell + 1.0);
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float LakeFbm(float2 p)
{
    float sum = 0.0;
    float weight = 0.52;
    [unroll] for (int i = 0; i < 5; i++)
    {
        sum += weight * LakeNoise(p);
        p = mul(float2x2(1.64, 1.23, -1.23, 1.64), p) + 5.7;
        weight *= 0.505;
    }
    return sum;
}

#endif
