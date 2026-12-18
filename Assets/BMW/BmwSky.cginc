// Porting di GLSL_SKY (main.c): Rayleigh+Mie + disco sole. Condiviso da cielo e PBR (IBL analitica).
#ifndef BMW_SKY_INCLUDED
#define BMW_SKY_INCLUDED

float3 _SunDir; // globale, impostato da BmwM4.cs

float3 SkyColor(float3 d, float3 sd)
{
    float sunDot = max(dot(d, sd), 0.0);
    float day = smoothstep(-0.08, 0.18, sd.y);
    float warm = 1.0 - smoothstep(0.0, 0.30, sd.y);
    float up = max(d.y, 0.0);
    float3 zenith  = lerp(float3(0.008, 0.012, 0.04), float3(0.06, 0.22, 0.65), day);
    float3 horizon = lerp(float3(0.01, 0.015, 0.03),
                          lerp(float3(0.45, 0.5, 0.6), float3(1.0, 0.5, 0.12), warm), day);
    float hb = pow(1.0 - up, 2.5);
    float3 col = lerp(zenith, horizon, hb);
    col += float3(1.0, 0.6, 0.2) * pow(sunDot, 8.0) * (0.3 + 3.0 * warm) * day;
    col += float3(1.0, 0.45, 0.12) * pow(sunDot, 3.0) * 0.3 * warm * day;
    float disk = smoothstep(0.9995, 0.9999, sunDot);
    float3 sunCol = lerp(float3(1.0, 0.9, 0.65), float3(1.0, 0.4, 0.1), warm);
    col += sunCol * disk * 25.0 * day;
    col += sunCol * pow(sunDot, 80.0) * 2.0 * day;
    return col;
}

// Tone mapping dell'originale. Lo shader lavora in spazio gamma come raylib:
// in progetti Linear la conversione finale la fa gia' il framebuffer sRGB.
float4 ToneMap(float3 col)
{
    col = saturate(col / (col + 1.0) * 1.5);
#ifdef UNITY_COLORSPACE_GAMMA
    col = pow(col, 1.0 / 2.2);
#endif
    return float4(col, 1.0);
}

#endif
