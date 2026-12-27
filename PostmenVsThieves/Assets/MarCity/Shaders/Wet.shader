Shader "ZapCity/Wet" {
    Properties { _Color ("Tint", Color) = (1,1,1,1) _MainTex ("Road", 2D) = "white" {} _Wet ("Puddles", Range(0,1)) = 1 }
    SubShader {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0
        sampler2D _MainTex; fixed4 _Color; float _Wet;
        struct Input { float2 uv_MainTex; float3 worldPos; float flatness; };
        void vert(inout appdata_full v, out Input o) {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 n = normalize(v.normal);
            float3 t = abs(n.x) < .9 ? float3(1, 0, 0) : float3(0, 0, 1); // the city meshes have no tangents of their own
            v.tangent = float4(normalize(t - n * dot(n, t)), -1);
            o.flatness = step(.9, UnityObjectToWorldNormal(v.normal).y);
        }
        float hash(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
        float noise(float2 p) {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
        }
        float height(float2 p) { return noise(p * 9) * .6 + noise(p * 27) * .4; }
        void surf(Input IN, inout SurfaceOutputStandard o) {
            float2 p = IN.worldPos.xz;
            float detail = saturate(1.4 - length(fwidth(p)) * 14); // fine grain only up close, so it doesn't shimmer
            float wet = (1 - smoothstep(.44, .54, noise(p * .12) * .8 + noise(p * .9) * .2)) * _Wet * IN.flatness;
            float grain = height(p);
            float patchy = noise(p * .35) * .6 + noise(p * 1.7) * .4;
            float crack = (1 - smoothstep(0, .025, abs(noise(p * .55 + noise(p * 2.3) * .5) - .5))) * step(.55, noise(p * .09 + 7));

            float3 c = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            c *= .8 + .4 * patchy;
            c *= 1 + (grain - .5) * .7 * detail;
            c *= 1 - crack * .6 * detail * IN.flatness;
            o.Albedo = c * lerp(1, .55, wet);
            o.Smoothness = lerp(.22 + .18 * patchy, .9, wet);

            float e = .015;
            float2 slope = float2(height(p + float2(e, 0)) - grain, height(p + float2(0, e)) - grain) * 1.6 * detail * (1 - wet);
            // rings from drips in the puddles
            float2 cell = floor(p * 1.4), local = frac(p * 1.4) - .5;
            float age = frac(_Time.y * .7 + hash(cell)), r = length(local);
            float ring = sin((r - age * .5) * 55) * saturate(1 - abs(r - age * .5) * 16) * (1 - age) * step(.6, hash(cell + 5));
            slope -= local / max(r, .001) * ring * .2 * wet * detail;
            o.Normal = normalize(float3(-slope * IN.flatness, 1));
        }
        ENDCG
    }
    FallBack "Diffuse"
}
