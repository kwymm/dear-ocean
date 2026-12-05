// Shared by the tank water shaders (TankWater, WaterSurface, Caustics): moving light lines, a gentle swell and how much
// detail a pixel gets for its distance. Everything is computed, no textures: one material serves every tank.
#ifndef DEAROCEAN_WATER_COMMON_INCLUDED
#define DEAROCEAN_WATER_COMMON_INCLUDED

float2 DoHash2(float2 p)
{
    p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
    return frac(sin(p) * 43758.5453);
}

// 1 up close, 0 from the whole-map camera (about 40 m): far pixels skip the second layer of lines and the small ripples,
// so the map, which shows every tank at once, pays for the cheap version only
float DoDetail(float3 positionWS)
{
    return saturate((32.0 - distance(GetCameraPositionWS(), positionWS)) / 12.0);
}

// Distance to the nearest border between cells of a Voronoi pattern whose points drift on small circles: 0 on a border
float DoCellEdge(float2 p, float t)
{
    float2 cell = floor(p), f = frac(p);
    float f1 = 8.0, f2 = 8.0;
    [unroll] for (int y = -1; y <= 1; y++)
    {
        [unroll] for (int x = -1; x <= 1; x++)
        {
            float2 g = float2(x, y);
            float2 h = DoHash2(cell + g);
            float2 o = 0.5 + 0.38 * sin(t * (0.5 + 0.6 * h) + 6.2831 * h);
            float d = length(g + o - f);
            if (d < f1) { f2 = f1; f1 = d; }
            else if (d < f2) { f2 = d; }
        }
    }
    return f2 - f1;
}

// Caustics: bright webs where light focused by a moving surface lands, 0..1. Two slow warps of different sizes keep the
// cells from reading as a grid, the lines are thin and fade in and out along their length; up close a second, finer web
// crosses the first (visual polish 2026-12-05: the web was thick, bright and regular)
float DoCaustics(float2 p, float t, float detail)
{
    p += 0.32 * sin(p.yx * 1.3 + t * 0.31) + 0.14 * sin(p.yx * 3.1 - t * 0.47);
    float e = DoCellEdge(p, t);
    float c = exp(-e * e * 110.0) * (0.55 + 0.45 * sin(dot(p, float2(1.7, 2.3)) + t * 0.6));
    if (detail > 0.01)
    {
        float e2 = DoCellEdge(p * 1.9 + 7.3, t * 1.25);
        c = saturate(c + 0.4 * detail * exp(-e2 * e2 * 120.0));
    }
    return c;
}

// The water surface's normal: a few travelling waves (slope only, the mesh stays flat). strength is the waves' slope
float3 DoWaveNormal(float2 xz, float t, float strength, float detail)
{
    const float2 d1 = float2(0.8, 0.6), d2 = float2(-0.5, 0.866), d3 = float2(0.196, -0.981), d4 = float2(-0.928, -0.371);
    float2 g = d1 * (1.6 * cos(dot(d1, xz) * 1.6 + t * 1.1));
    g += d2 * (2.3 * 0.8 * cos(dot(d2, xz) * 2.3 + t * 1.4));
    g += d3 * (3.7 * 0.5 * cos(dot(d3, xz) * 3.7 + t * 1.9));
    if (detail > 0.01) g += d4 * (6.1 * 0.35 * detail * cos(dot(d4, xz) * 6.1 + t * 2.6));
    g *= strength;
    return normalize(float3(-g.x, 1.0, -g.y));
}

#endif
