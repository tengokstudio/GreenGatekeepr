float MenuHash(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}
float MenuNoise(float2 p)
{
    float2 cell = floor(p);
    float2 t = frac(p);
    t = t * t * (3.0 - 2.0 * t);
    return lerp(lerp(MenuHash(cell), MenuHash(cell + float2(1,0)), t.x),
                lerp(MenuHash(cell + float2(0,1)), MenuHash(cell + 1.0), t.x), t.y);
}
float MenuClouds(float2 p)
{
    return 0.53 * MenuNoise(p) + 0.28 * MenuNoise(p * 2.11 + 8.4)
         + 0.13 * MenuNoise(p * 4.37 - 6.3) + 0.06 * MenuNoise(p * 8.87);
}
