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
        float mask(float2 f, float2 lo, float2 hi) { float2 a = step(lo, f) * step(f, hi); return a.x * a.y; }
        void surf(Input IN, inout SurfaceOutputStandard o) {
            float3 n = IN.worldNormal;
            float wall = step(abs(n.y), .5);
            float2 g = float2((IN.worldPos.x + IN.worldPos.z) * .385, IN.worldPos.y * .312);
            float2 cell = floor(g), f = frac(g);
            float detail = saturate(1.6 - max(fwidth(g.x), fwidth(g.y)) * 6); // fade fine detail far away
            float win = mask(f, float2(.3, .3), float2(.72, .75)) * wall;
            float frame = mask(f, float2(.26, .26), float2(.76, .79)) * wall - win;
            float bars = win * detail * saturate(step(abs(f.x - .51), .012) + step(abs(f.y - .56), .012));
            float sill = mask(f, float2(.24, .21), float2(.78, .26)) * wall * detail;
            float ledge = step(f.y, .05) * wall * detail;

            // interior mapping: trace the view ray into a fake room behind the glass
            float3 v = normalize(IN.worldPos - _WorldSpaceCameraPos);
            float along = abs(n.x) > abs(n.z) ? v.z : v.x;
            float3 d = float3(along * .385, v.y * .312, max(-dot(v, n), .05) * .385);
            d.xy += step(abs(d.xy), .0001) * .0002;
            float3 t = float3((step(0, d.xy) - f) / d.xy, 1 / d.z);
            float hit = min(t.x, min(t.y, t.z));
            float3 p = float3(f, 0) + d * hit;
            float shade = t.z <= hit ? .85 : t.y <= hit ? (d.y > 0 ? 1.15 : .4) : .55;
            float back = step(t.z, hit);
            float furniture = back * step(p.y, .42) * step(abs(p.x - .3 - .4 * hash(cell + 3)), .18);
            float lamp = back * saturate(1 - length(p.xy - float2(.5, .8)) * 3);
            float blind = step(.72, hash(cell + 9)) * step(.55, f.y) * (.7 + .3 * step(.5, frac(f.y * 22)));
            float room = lerp(shade * (1 - furniture * .75) + lamp * 1.5, .9, blind * detail);
            room = lerp(.75, room, detail) * (1 - p.z * .25);

            float h = hash(cell + 17);
            float3 light = lerp(float3(1, .55, .18), float3(.2, .8, 1), step(.9, h));
            light = lerp(light, float3(1, .2, .55), step(.965, h));
            float lit = step(.72, h);
            float tv = h > .985 ? .6 + .4 * hash(float2(floor(_Time.y * 7), h * 91)) : 1;

            float grime = hash(floor(float2(g.x * 9, g.y * 1.5)));
            float3 stone = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb * (1 - .16 * grime * detail);
            stone *= lerp(.55, 1, saturate(IN.worldPos.y * .35 + .2)); // darker near the street
            float3 glass = float3(.02, .04, .09);
            float open = win * (1 - bars);
            o.Albedo = lerp(stone, glass, open);
            o.Albedo = lerp(o.Albedo, stone * .45, saturate(frame + bars));
            o.Albedo = lerp(o.Albedo, stone * 1.5, saturate(sill + ledge));
            // unlit rooms still show a little depth
            o.Emission = open * light * tv * room * (lit * 1.35 + .025);
            o.Metallic = .75 * open;
            o.Smoothness = lerp(.2, .94, open);
            o.Occlusion = 1 - .5 * sill;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
