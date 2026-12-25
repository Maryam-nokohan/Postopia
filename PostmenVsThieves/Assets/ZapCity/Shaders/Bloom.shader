Shader "Hidden/ZapCity/Bloom" {
    Properties { _MainTex ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _B0, _B1, _B2, _B3, _CameraDepthTexture; float4 _MainTex_TexelSize;
    float3 box(float2 uv) {
        float4 d = _MainTex_TexelSize.xyxy * float4(-1, -1, 1, 1);
        return (tex2D(_MainTex, uv + d.xy).rgb + tex2D(_MainTex, uv + d.zy).rgb + tex2D(_MainTex, uv + d.xw).rgb + tex2D(_MainTex, uv + d.zw).rgb) * .25;
    }
    float4 bright(v2f_img i) : SV_Target { float3 c = min(box(i.uv), 8); float m = max(c.r, max(c.g, c.b)); return float4(c * saturate((m - .9) / max(m, .001)), 1); }
    float4 down(v2f_img i) : SV_Target { return float4(box(i.uv), 1); }
    float4 combine(v2f_img i) : SV_Target {
        float3 c = tex2D(_MainTex, i.uv).rgb;
        float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv);
        float far = Linear01Depth(raw);
        float haze = far < .99 ? saturate((LinearEyeDepth(raw) - 70) / 450) * .75 : 0;
        c = lerp(c, float3(.12, .025, .13), haze);
        c += (tex2D(_B0, i.uv).rgb + tex2D(_B1, i.uv).rgb + tex2D(_B2, i.uv).rgb + tex2D(_B3, i.uv).rgb) * .22;
        float m = max(c.r, max(c.g, c.b));
        if (m > 1) c = lerp(c / m, 1, saturate((m - 1) * .12));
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
            #pragma fragment combine
            ENDCG }
    }
}
