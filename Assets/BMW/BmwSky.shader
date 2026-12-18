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
                return ToneMap(col);
            }
            ENDCG
        }
    }
}
