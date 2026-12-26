Shader "Hidden/ZapCity/Bloom" {
    Properties { _MainTex ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _B0, _B1, _B2, _B3, _B4, _Rays, _CameraDepthTexture; float4 _MainTex_TexelSize, _Sun;
    float3 box(float2 uv) {
        float4 d = _MainTex_TexelSize.xyxy * float4(-1, -1, 1, 1);
        return (tex2D(_MainTex, uv + d.xy).rgb + tex2D(_MainTex, uv + d.zy).rgb + tex2D(_MainTex, uv + d.xw).rgb + tex2D(_MainTex, uv + d.zw).rgb) * .25;
    }
    float4 bright(v2f_img i) : SV_Target { float3 c = min(box(i.uv), 8); float m = max(c.r, max(c.g, c.b)); return float4(c * saturate((m - 1.05) / max(m, .001)), 1); }
    float4 down(v2f_img i) : SV_Target { return float4(box(i.uv), 1); }
    float4 rays(v2f_img i) : SV_Target {
        if (_Sun.z <= 0) return 0;
        float2 delta = (_Sun.xy - i.uv) / 32, uv = i.uv;
        float3 sum = 0; float weight = 1;
        for (int k = 0; k < 32; k++) {
            uv += delta;
            float sky = Linear01Depth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0))) > .99;
            float glow = saturate(1 - length((uv - _Sun.xy) * float2(1.78, 1)) * 2.5);
            sum += tex2Dlod(_MainTex, float4(uv, 0, 0)).rgb * sky * glow * weight;
            weight *= .94;
        }
        return float4(min(sum / 14, 3) * _Sun.z, 1);
    }
    float4 combine(v2f_img i) : SV_Target {
        float3 c = tex2D(_MainTex, i.uv).rgb;
        float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv);
        float far = Linear01Depth(raw);
        float haze = far < .99 ? saturate((LinearEyeDepth(raw) - 60) / 420) * .78 : 0;
        c = lerp(c, float3(.16, .035, .14), haze);
        c += (tex2D(_B0, i.uv).rgb + tex2D(_B1, i.uv).rgb + tex2D(_B2, i.uv).rgb + tex2D(_B3, i.uv).rgb + tex2D(_B4, i.uv).rgb) * .11;
        c += tex2D(_Rays, i.uv).rgb * float3(1, .55, .3) * .5;
        // grade: richer color, cool shadows, warm highlights
        float l = dot(c, float3(.2126, .7152, .0722));
        c = max(lerp(l.xxx, c, 1.05), 0);
        c *= lerp(float3(.88, .98, 1.14), float3(1.08, 1, .92), saturate(l * 1.6));
        c = pow(c / .18, 1.07) * .18;
        // soft roll off instead of clipping to white
        c = c < .8 ? c : .8 + .2 * (1 - exp(-(c - .8) / .2));
        float2 q = i.uv - .5;
        c *= 1 - dot(q, q) * .45;
        return float4(c, 1);
    }
    ENDCG
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment bright
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment down
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment rays
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment combine
            ENDCG }
    }
}
