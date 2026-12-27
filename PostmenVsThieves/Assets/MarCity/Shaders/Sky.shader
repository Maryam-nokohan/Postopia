Shader "ZapCity/Sky" {
    SubShader {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 v : POSITION) { v2f o; o.pos = UnityObjectToClipPos(v); o.dir = v.xyz; return o; }
            float hash(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float noise(float2 p) {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }
            float fbm(float2 p) { float v = 0, a = .5; for (int k = 0; k < 5; k++) { v += a * noise(p); p *= 2.03; a *= .5; } return v; }
            float3 ramp(float h) {
                float3 c = float3(1, .195, .045);
                c = lerp(c, float3(1, .323, .068), saturate(h / .07));
                c = lerp(c, float3(1, .05, .27), saturate((h - .07) / .10));
                c = lerp(c, float3(.195, .028, .392), saturate((h - .17) / .17));
                c = lerp(c, float3(.024, .014, .156), saturate((h - .34) / .24));
                c = lerp(c, float3(.004, .003, .033), saturate((h - .58) / .32));
                return c;
            }
            float4 frag(v2f i) : SV_Target {
                float3 d = normalize(i.dir);
                float s = dot(d, normalize(float3(-.942, .209, -.262)));
                float3 c = ramp(saturate(d.y));
                c += float3(1, .35, .08) * pow(saturate(s), 24) * .8;
                // stars
                float2 sp = d.xz / (abs(d.y) + .4) * 140;
                float star = step(.992, hash(floor(sp))) * smoothstep(.45, .1, length(frac(sp) - .5));
                c += star * saturate((d.y - .28) * 4) * (.6 + .4 * sin(_Time.y * 3 + hash(floor(sp) + 7) * 40));
                // drifting clouds, lit from the sunset side
                float2 cp = d.xz / (max(d.y, 0) + .18);
                float cloud = smoothstep(.48, .78, fbm(cp * 1.6 + _Time.y * .012)) * smoothstep(.02, .14, d.y) * smoothstep(.75, .3, d.y);
                float3 tint = lerp(float3(.16, .04, .22), float3(1.3, .32, .2), pow(saturate(s * .5 + .5), 3));
                c = lerp(c, tint, cloud * .85);
                c = lerp(c, float3(12, 5, 1.2), smoothstep(.997, .998, s) * (1 - cloud));
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
