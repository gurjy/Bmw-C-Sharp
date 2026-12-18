// Porting di pbrVS/pbrFS (main.c): Cook-Torrance (GGX, Smith, Schlick) + clearcoat + IBL dal cielo procedurale.
// Usato per tutti i materiali dell'auto e per la strada.
Shader "BMW/Pbr"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _BaseColor ("Base Color", Vector) = (1, 1, 1, 1)
        _Metallic ("Metallic", Float) = 0
        _Roughness ("Roughness", Float) = 0.5
        _Clearcoat ("Clearcoat", Float) = 0
        _ClearcoatRough ("Clearcoat Roughness", Float) = 0
        _Emissive ("Emissive", Vector) = (0, 0, 0, 0)
        _EmStrength ("Emissive Strength", Float) = 1
        _IsBody ("Is Body (usa vernice)", Float) = 0
        _IsRoad ("Is Road", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        Pass
        {
            ZWrite [_ZWrite]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "BmwSky.cginc"

            sampler2D _MainTex;
            float4 _BaseColor, _Emissive;
            float _Metallic, _Roughness, _Clearcoat, _ClearcoatRough, _EmStrength, _IsBody, _IsRoad;
            // Globali, impostati da BmwM4.cs
            float3 _SunColor, _Paint, _GroundPos;

            static const float PI = 3.14159265;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalW : TEXCOORD1;
                float3 posW : TEXCOORD2;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.normalW = UnityObjectToWorldNormal(v.normal);
                o.posW = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float D_GGX(float NoH, float a) { float a2 = a * a; float d = (NoH * NoH) * (a2 - 1.0) + 1.0; return a2 / (PI * d * d); }
            float G_Smith(float NoV, float NoL, float k) { return (NoL / (NoL * (1.0 - k) + k)) * (NoV / (NoV * (1.0 - k) + k)); }
            float3 F_Schlick(float u, float3 F0) { return F0 + (1.0 - F0) * pow(1.0 - u, 5.0); }

            float4 frag(v2f i) : SV_Target
            {
                float4 tex = tex2D(_MainTex, i.uv);
            #ifndef UNITY_COLORSPACE_GAMMA
                tex.rgb = LinearToGammaSpace(tex.rgb); // l'originale lavora sui valori sRGB grezzi
            #endif
                float hasValidTex = tex.a > 0.5 ? 1.0 : 0.0;
                // Carrozzeria: vernice selezionata (baseColor nel GLB puo' essere 0,0,0)
                float3 base = _IsBody > 0.5 ? _Paint : lerp(_BaseColor.rgb, tex.rgb * _BaseColor.rgb, hasValidTex);

                if (_IsRoad > 0.5)
                {
                    // Coordinate relative all'auto (la strada la segue): x = trasversale, y = longitudinale
                    float2 gp = i.posW.xz - _GroundPos.xz;
                    float n = sin(gp.x * 7.0 + gp.y * 3.0) * cos(gp.x * 13.0 - gp.y * 11.0); // micro-rugosita' asfalto
                    base *= 0.85 + 0.20 * n;
                    float centerLine = smoothstep(0.06, 0.12, abs(gp.x));
                    base = lerp(base, float3(0.80, 0.60, 0.10), 1.0 - centerLine);
                    float shoulder = smoothstep(2.7, 3.0, abs(gp.x));
                    float edge = 1.0 - smoothstep(3.0, 3.4, abs(gp.x));
                    base = lerp(base, float3(0.80, 0.80, 0.80), shoulder * edge);
                }
                base = pow(base, 2.2);

                float metallic = saturate(_Metallic);
                float rough = clamp(_Roughness, 0.045, 1.0);
                float3 N = normalize(i.normalW);
                float3 V = normalize(_WorldSpaceCameraPos - i.posW);
                float NoV = max(dot(N, V), 0.0);
                float3 L = normalize(_SunDir);
                float3 H = normalize(L + V);
                float NoL = max(dot(N, L), 0.0);
                float NoH = max(dot(N, H), 0.0);
                float HoV = max(dot(H, V), 0.0);

                float3 F0 = lerp(0.04, base, metallic);
                float3 F = F_Schlick(HoV, F0);
                float D = D_GGX(NoH, rough);
                float G = G_Smith(NoV, NoL, rough * rough * 0.5 + 0.05);
                float3 spec = F * D * G / max(4.0 * NoV * max(NoL, 0.001), 0.001);
                float3 kd = (1.0 - F) * (1.0 - metallic);
                float3 direct = (kd * base / PI + spec) * _SunColor * NoL * 3.0;

                float3 R = reflect(-V, N);
                float3 skyR = SkyColor(R, _SunDir);
                float fr = pow(1.0 - NoV, 5.0);
                float3 Fenv = F0 + (max(1.0 - rough, F0) - F0) * fr;
                float roughMod = _IsRoad > 0.5 ? rough * 1.3 : rough;
                float3 amb = SkyColor(N, _SunDir) * 0.5 + (_IsRoad > 0.5 ? 0.025 : 0.015);
                float3 ibl = skyR * Fenv * (1.0 - roughMod * 0.5) + amb * base * kd * (1.0 - roughMod * 0.4);

                float ccF = 0.04 + 0.96 * pow(1.0 - NoV, 5.0);
                float3 cc = 0.0;
                if (_IsBody > 0.5 && _Clearcoat > 0.5)
                    cc = skyR * _Clearcoat * ccF / (1.0 + _ClearcoatRough * 6.0) * 0.7;

                return ToneMap(direct + ibl + cc + _Emissive.rgb * _EmStrength);
            }
            ENDCG
        }
    }
}
