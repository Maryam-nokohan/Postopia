// Surface detail without image files: speckled concrete slabs, or riveted metal plates.
// Uses the mesh's own coordinates, so the pattern stays put on the moving train.
Shader "ZapCity/Panel" {
    Properties { _Color ("Tint", Color) = (.5,.5,.5,1) _Plates ("0 concrete, 1 metal plates", Float) = 0 }
    SubShader {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
        #pragma target 3.0
        fixed4 _Color; float _Plates;
        struct Input { float3 p; float3 n; };
        void vert(inout appdata_full v, out Input o) {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.p = v.vertex.xyz; o.n = v.normal;
        }
        float hash(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
        float noise(float2 p) {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
        }
        void surf(Input IN, inout SurfaceOutputStandard o) {
            float3 n = abs(normalize(IN.n));
            float2 uv = n.y > .7 ? IN.p.xz : n.x > .7 ? IN.p.zy : IN.p.xy;
            float detail = saturate(1.4 - length(fwidth(uv)) * 9); // fade fine detail far away, so it doesn't shimmer
            float2 size = _Plates > .5 ? float2(1.5, 1.0) : float2(2.0, 1.4);
            float2 cell = floor(uv / size), f = frac(uv / size) * size;
            float2 edge = min(f, size - f);
            float seam = (1 - smoothstep(.015, .045, min(edge.x, edge.y))) * detail;
            float3 c = _Color.rgb * (.88 + .24 * hash(cell)); // no two slabs alike
            c *= 1 + (noise(uv * 1.3) - .5) * .45; // large stains
            float streak = noise(float2(uv.x * 7, uv.y * .8));
            c *= 1 - saturate(streak - .55) * .7 * step(n.y, .7); // dirty runs down the walls
            if (_Plates > .5) {
                float rivet = (1 - smoothstep(.035, .055, length(edge - .14))) * detail;
                c = lerp(c, c * 1.8, rivet);
                c *= 1 + (noise(uv * float2(3, 60)) - .5) * .2 * detail; // brushed metal
            } else
                c *= 1 + (noise(uv * 22) - .5) * .5 * detail + (noise(uv * 6) - .5) * .25; // grain
            o.Albedo = lerp(c, c * .3, seam);
            o.Metallic = _Plates > .5 ? .55 : 0;
            o.Smoothness = _Plates > .5 ? .45 : .15;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
