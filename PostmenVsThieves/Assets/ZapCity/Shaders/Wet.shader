Shader "ZapCity/Wet" {
    Properties { _Color ("Tint", Color) = (1,1,1,1) _MainTex ("Road", 2D) = "white" {} }
    SubShader {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex; fixed4 _Color;
        struct Input { float2 uv_MainTex; float3 worldPos; };
        float hash(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
        float noise(float2 p) {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
        }
        void surf(Input IN, inout SurfaceOutputStandard o) {
            float wet = 1 - smoothstep(.48, .56, noise(IN.worldPos.xz * .12));
            o.Albedo = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            o.Smoothness = lerp(.5, .93, wet);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
