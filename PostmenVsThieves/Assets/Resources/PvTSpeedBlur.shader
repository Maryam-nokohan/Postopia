Shader "Hidden/PvTSpeedBlur" {
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Amount;
            fixed4 frag(v2f_img i) : SV_Target {
                float2 d = i.uv - 0.5;
                float edge = smoothstep(0.2, 0.7, length(d)) * _Amount;
                float3 col = 0;
                for (int k = 0; k < 8; k++) col += tex2D(_MainTex, i.uv - d * edge * 0.014 * k).rgb;
                return fixed4(col / 8, 1);
            }
            ENDCG
        }
    }
}
