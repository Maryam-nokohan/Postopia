Shader "ZapCity/Wall" {
    Properties { _Color ("Tint", Color) = (1,1,1,1) _MainTex ("Stone", 2D) = "white" {} }
    SubShader {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        sampler2D _MainTex; fixed4 _Color;
        struct Input { float2 uv_MainTex; float3 worldPos; float3 worldNormal; };
        float hash(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
        void surf(Input IN, inout SurfaceOutputStandard o) {
            float2 g = float2((IN.worldPos.x + IN.worldPos.z) * .385, IN.worldPos.y * .312);
            float2 f = frac(g);
            float win = step(.3, f.x) * step(f.x, .72) * step(.3, f.y) * step(f.y, .75) * step(abs(IN.worldNormal.y), .5);
            float h = hash(floor(g) + 17);
            float3 light = lerp(float3(1, .55, .18), float3(.2, .8, 1), step(.9, h));
            o.Albedo = lerp(tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb, float3(.02, .04, .09), win);
            o.Emission = light * win * step(.68, h) * 2.8;
            o.Metallic = .7 * win;
            o.Smoothness = .18 + .76 * win;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
