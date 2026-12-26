Shader "Hidden/ZapGlitch" {
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Glitch, _Warp;
            float rnd(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            fixed4 frag(v2f_img i) : SV_Target {
                float2 uv = i.uv;
                float t = floor(_Time.y * 14);
                // torn horizontal blocks
                float row = floor(uv.y * 24);
                float tear = step(1 - .35 * _Glitch, rnd(float2(row, t)));
                uv.x += tear * (rnd(float2(t, row)) - .5) * .18 * _Glitch;
                // teleport swirl
                float2 d = uv - .5; float r = length(d);
                float a = _Warp * (1 - saturate(r * 1.6)) * 5;
                d = float2(d.x * cos(a) - d.y * sin(a), d.x * sin(a) + d.y * cos(a));
                uv = .5 + d * (1 - .25 * _Warp);
                float split = .012 * _Glitch + .02 * _Warp * r;
                fixed4 c = tex2D(_MainTex, uv);
                c.r = tex2D(_MainTex, uv + float2(split, 0)).r;
                c.b = tex2D(_MainTex, uv - float2(split, 0)).b;
                c.rgb *= 1 - .25 * _Glitch * step(.5, frac(i.uv.y * 180));
                c.rgb = lerp(c.rgb, rnd(i.uv * 300 + t).xxx, .18 * _Glitch);
                c.rgb += float3(.45, .1, .8) * _Warp * r;
                return c;
            }
            ENDCG
        }
    }
}
