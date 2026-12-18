// Porting di skyboxVS/skyboxFS (main.c). Usato come RenderSettings.skybox.
Shader "BMW/Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "BmwSky.cginc"

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p), u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + 1.0), u.x), u.y);
            }
            float Fbm(float2 p)
            {
                float s = 0.0, a = 0.5;
                for (int k = 0; k < 5; k++) { s += a * ValueNoise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return s;
            }

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 col = SkyColor(d, _SunDir);
                // Stelle: hash su griglia di direzioni, visibili solo con sole basso
                float day = smoothstep(-0.08, 0.18, _SunDir.y);
                float3 c = floor(d * 300.0);
                float s = frac(sin(dot(c, float3(12.9898, 78.233, 45.164))) * 43758.5453);
                float3 sc = lerp(float3(1.0, 0.8, 0.6), float3(0.7, 0.85, 1.0), frac(s * 91.7));
                col += (1.0 - day) * step(0.9975, s) * (s - 0.9975) * 400.0 * sc;

                // Nuvole: rumore frattale proiettato su un piano alto, scorrono col vento.
                // Lato verso il sole caldo al tramonto, ombra grigio-viola; sfumano verso l'orizzonte.
                float warm = 1.0 - smoothstep(0.0, 0.30, _SunDir.y);
                if (d.y > 0.0)
                {
                    float2 uv = d.xz / (d.y + 0.08) * 1.2 + _Time.y * float2(0.006, 0.003);
                    float n = Fbm(uv * 1.5);
                    float cover = smoothstep(0.48, 0.72, n) * smoothstep(0.0, 0.18, d.y);
                    float sunSide = pow(max(dot(d, _SunDir), 0.0), 4.0);
                    float3 lit = lerp(float3(0.95, 0.92, 0.88), float3(1.0, 0.55, 0.30), warm) * (0.25 + 0.75 * day);
                    float3 shade = float3(0.36, 0.33, 0.40) * (0.2 + 0.8 * day);
                    float3 cloud = lerp(shade, lit, saturate(0.35 + sunSide + (n - 0.6) * 1.5));
                    col = lerp(col, cloud, cover * 0.92);
                }

                // Montagne all'orizzonte: due catene (profilo = somma di seni sull'azimut).
                // Alla base hanno il colore della foschia, cosi' si fondono col prato lontano.
                float az = atan2(d.z, d.x);
                // max(): l'altezza deve restare > 0, altrimenti sotto l'orizzonte comparirebbero pezzi di montagna
                float hFar  = max(0.035 + 0.025 * sin(az * 3.0 + 1.3) + 0.012 * sin(az * 11.0 + 0.5) + 0.005 * sin(az * 29.0), 0.006);
                float hNear = max(0.016 + 0.012 * sin(az * 5.0 + 4.0) + 0.006 * sin(az * 17.0 + 2.0) + 0.003 * sin(az * 41.0), 0.004);
                float3 haze = SkyColor(normalize(float3(d.x, 0.0, d.z)), _SunDir);
                float3 farCol  = lerp(haze, float3(0.30, 0.33, 0.42) * (0.3 + 0.7 * day), 0.45 * saturate(d.y / hFar));
                float3 nearCol = lerp(haze, float3(0.14, 0.17, 0.15) * (0.3 + 0.7 * day), 0.75 * saturate(d.y / hNear));
                col = lerp(col, farCol, 1.0 - smoothstep(hFar - 0.0015, hFar, d.y));
                col = lerp(col, nearCol, 1.0 - smoothstep(hNear - 0.0015, hNear, d.y));
                return ToneMap(col);
            }
            ENDCG
        }
    }
}
