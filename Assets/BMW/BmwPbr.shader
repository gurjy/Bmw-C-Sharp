// Porting di pbrVS/pbrFS (main.c): Cook-Torrance (GGX, Smith, Schlick) + clearcoat + IBL dal cielo procedurale.
// Usato per l'auto, la strada, il prato e gli oggetti dell'ambientazione.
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
        [Enum(Mesh, 0, Road, 1, Grass, 2)] _Surface ("Surface", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1 // One
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0 // Zero (opaco)
        _DepthOffset ("Depth Offset", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        Pass
        {
            ZWrite [_ZWrite]
            Blend [_SrcBlend] [_DstBlend]
            Offset [_DepthOffset], [_DepthOffset]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "BmwSky.cginc"

            sampler2D _MainTex;
            float4 _BaseColor, _Emissive;
            float _Metallic, _Roughness, _Clearcoat, _ClearcoatRough, _EmStrength, _IsBody, _Surface;
            // Globali, impostati da BmwM4.cs
            float3 _SunColor, _Paint;

            static const float PI = 3.14159265;
            static const float FOG_DIST = 450.0; // foschia: ~63% a 450 m, nasconde il bordo del prato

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
                UNITY_SETUP_INSTANCE_ID(v);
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

                // Strada e prato sono disegnati in coordinate MONDO: scorrono sotto l'auto e si vede che si muove
                float2 gp = i.posW.xz; // x = trasversale (strada centrata su x=0), y = lungo la strada (asse Z)
                bool isGround = _Surface > 0.5;
                if (_Surface > 0.5 && _Surface < 1.5) // strada
                {
                    float n = sin(gp.x * 7.0 + gp.y * 3.0) * cos(gp.x * 13.0 - gp.y * 11.0); // micro-rugosita' asfalto
                    base *= 0.85 + 0.20 * n;
                    // linea centrale gialla tratteggiata: 4 m pieno, 5 m vuoto
                    float dash = 1.0 - step(0.45, frac(gp.y / 9.0));
                    float centerLine = (1.0 - smoothstep(0.06, 0.12, abs(gp.x))) * dash;
                    base = lerp(base, float3(0.80, 0.60, 0.10), centerLine);
                    float shoulder = smoothstep(2.7, 3.0, abs(gp.x));
                    float edge = 1.0 - smoothstep(3.0, 3.4, abs(gp.x));
                    base = lerp(base, float3(0.80, 0.80, 0.80), shoulder * edge);
                }
                else if (_Surface > 1.5) // prato: macchie grandi + dettaglio fine + zone d'erba secca
                {
                    float big = sin(gp.x * 0.11 + sin(gp.y * 0.07) * 2.0) * sin(gp.y * 0.13 + sin(gp.x * 0.05) * 2.0);
                    float fine = sin(gp.x * 1.7 + gp.y * 2.3) * cos(gp.x * 2.9 - gp.y * 1.3);
                    base *= 0.80 + 0.20 * big + 0.08 * fine;
                    base = lerp(base, float3(0.42, 0.38, 0.20), saturate(big * 0.9 - 0.35));
                    // Campi coltivati oltre i 45 m dalla strada: appezzamenti 60x90 m, solchi e sentieri ai bordi
                    float2 cellSize = float2(60.0, 90.0);
                    float2 cell = floor(gp / cellSize);
                    float h = frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
                    float rows = h > 0.6 ? sin(gp.x * 3.5) : sin(gp.y * 3.5);
                    float3 crop = h < 0.35 ? float3(0.78, 0.64, 0.30)       // grano
                                : (h < 0.6 ? float3(0.40, 0.29, 0.19)      // terra arata
                                           : float3(0.30, 0.48, 0.16));    // mais
                    crop *= 0.85 + 0.15 * rows;
                    float2 fc = frac(gp / cellSize);
                    float inside = step(0.03, fc.x) * step(0.02, fc.y); // sentiero su un lato: il campo accanto copre l'altro
                    float field = smoothstep(40.0, 46.0, abs(gp.x)) * step(0.12, h) * inside;
                    base = lerp(base, crop, field);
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
                float roughMod = isGround ? rough * 1.3 : rough;
                float3 amb = SkyColor(N, _SunDir) * 0.5 + (isGround ? 0.025 : 0.015);
                float3 ibl = skyR * Fenv * (1.0 - roughMod * 0.5) + amb * base * kd * (1.0 - roughMod * 0.4);

                float ccF = 0.04 + 0.96 * pow(1.0 - NoV, 5.0);
                float3 cc = 0.0;
                if (_IsBody > 0.5 && _Clearcoat > 0.5)
                    cc = skyR * _Clearcoat * ccF / (1.0 + _ClearcoatRough * 6.0) * 0.7;

                float3 col = direct + ibl + cc + _Emissive.rgb * _EmStrength;
                if (isGround)
                {
                    // Luce dei lampioni a terra quando il sole e' basso. Devono coincidere con BmwWorld.cs:
                    // un lampione ogni 50 m lungo Z, testa a x = 3.6 m.
                    float lz = gp.y - 50.0 * round(gp.y / 50.0);
                    float pool = exp(-((gp.x - 3.6) * (gp.x - 3.6) + lz * lz) / 20.0);
                    float night = 1.0 - smoothstep(-0.05, 0.25, _SunDir.y);
                    col += base * float3(1.0, 0.75, 0.45) * pool * night * 2.0;
                }
                // Foschia verso il colore del cielo nella stessa direzione: oggetti lontani sfumano nell'orizzonte
                float dist = length(i.posW - _WorldSpaceCameraPos);
                col = lerp(col, SkyColor(-V, _SunDir), 1.0 - exp(-dist * dist / (FOG_DIST * FOG_DIST)));
                // Alpha usata solo dai vetri (premoltiplicata: riflessi pieni, trasparenza = 1 - alpha)
                return float4(ToneMap(col).rgb, _BaseColor.a);
            }
            ENDCG
        }
    }
}
