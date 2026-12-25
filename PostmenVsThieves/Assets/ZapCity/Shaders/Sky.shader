Shader "ZapCity/Sky" {
    SubShader {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 v : POSITION) { v2f o; o.pos = UnityObjectToClipPos(v); o.dir = v.xyz; return o; }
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
                float sun = smoothstep(.997, .998, dot(d, normalize(float3(-.942, .209, -.262))));
                return float4(lerp(ramp(saturate(d.y)), float3(12, 5, 1.2), sun), 1);
            }
            ENDCG
        }
    }
}
