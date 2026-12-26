// The procedural materials from the Blender city (brick, plaster, timber, rock, rust...), rebuilt for Unity.
Shader "ZapCity/Proc" {
    Properties {
        _C1 ("Color 1", Vector) = (.2,.1,.1,0) _C2 ("Color 2", Vector) = (.1,.05,.05,0)
        _Lo ("Ramp start", Float) = .44 _Hi ("Ramp end", Float) = .56 _Scale ("Noise scale", Float) = 1
        _Pattern ("0 noise, 1 brick, 2 ridges", Float) = 0 _Grime ("Streaks and patches", Float) = 0
        _Metal ("Metallic", Float) = 0 _Smooth ("Smoothness", Float) = .2 _Depth ("Bump depth", Float) = .08
        _Glow ("Glow", Float) = 0
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0
        float4 _C1, _C2; float _Lo, _Hi, _Scale, _Pattern, _Grime, _Metal, _Smooth, _Depth, _Glow;
        struct Input { float3 worldPos; float3 n; float3 t; float3 b; };
        void vert(inout appdata_full v, out Input o) {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 n = normalize(v.normal);
            float3 t = abs(n.x) < .9 ? float3(1, 0, 0) : float3(0, 0, 1);
            t = normalize(t - n * dot(n, t));
            v.tangent = float4(t, -1);
            o.n = UnityObjectToWorldNormal(n); o.t = UnityObjectToWorldDir(t); o.b = -cross(o.n, o.t);
        }
        float hash(float3 p) { p = frac(p * .1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
        float noise(float3 p) {
            float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            float a = lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y);
            float b = lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y);
            return lerp(a, b, f.z);
        }
        float fbm(float3 p) { return noise(p) * .55 + noise(p * 2.03) * .28 + noise(p * 4.1) * .17; }
        // x: 1 on a brick, 0 on mortar. y: a random number for each brick
        float2 brick(float3 p, float3 n) {
            float2 uv = abs(n.y) > .7 ? p.xz : float2(p.x + p.z, p.y);
            uv *= 1.4;
            float row = floor(uv.y / .25);
            float u = uv.x / .5 + .5 * fmod(abs(row), 2);
            float2 cell = float2(frac(u) * .5, frac(uv.y / .25) * .25);
            float edge = min(min(cell.x, .5 - cell.x), min(cell.y, .25 - cell.y));
            return float2(smoothstep(.01, .022, edge), hash(float3(floor(u), row, 3)));
        }
        float height(float3 p, float3 n) {
            if (_Pattern > 1.5) return .5 + .5 * sin((abs(n.y) > .7 ? p.x : p.x + p.z) * 34);
            if (_Pattern > .5) return brick(p, n).x;
            return noise(p * _Scale) * .7 + noise(p * _Scale * 3.1) * .3;
        }
        void surf(Input IN, inout SurfaceOutputStandard o) {
            float3 p = IN.worldPos, n = normalize(IN.n);
            float detail = saturate(1.4 - length(fwidth(p)) * 9);
            float k = smoothstep(_Lo, _Hi, fbm(p * _Scale));
            float3 c = lerp(_C1.rgb, _C2.rgb, k);
            if (_Pattern > .5 && _Pattern < 1.5) {
                float2 br = brick(p, n);
                c = lerp(c, _C2.rgb, br.y);
                c = lerp(float3(.007, .004, .006), c, lerp(.85, br.x, detail));
            }
            if (_Grime > .5) {
                float streak = saturate((fbm(p * float3(2.2, .18, 2.2)) - .5) / .16);
                c = lerp(c, float3(.003, .002, .002), streak * .85);
                float patch = saturate((fbm(p * .35) - .5) / .12);
                c = lerp(c, float3(.019, .013, .005), patch);
            }
            c *= 1 + (noise(p * 24) - .5) * .35 * detail; // fine grain up close
            float e = .02, h = height(p, n);
            float2 slope = float2(height(p + IN.t * e, n) - h, height(p + IN.b * e, n) - h) / e * _Depth * detail;
            o.Normal = normalize(float3(-clamp(slope, -1.2, 1.2), 1));
            o.Albedo = c;
            o.Metallic = _Metal;
            o.Smoothness = _Smooth;
            o.Emission = c * _Glow;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
