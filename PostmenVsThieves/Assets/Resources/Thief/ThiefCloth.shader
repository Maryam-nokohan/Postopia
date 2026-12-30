Shader "PvT/ThiefCloth" {
    Properties { _Color ("Color", Color) = (1,1,1,1) _BumpMap ("Normal", 2D) = "bump" {} _Bump ("Bump", Float) = 0
        _Smooth ("Smoothness", Float) = .1 _Glow ("Night glow", Float) = .18 _Cull ("Cull (0 = both sides)", Float) = 2 }
    SubShader {
        Tags { "RenderType"="Opaque" }
        Cull [_Cull]
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        sampler2D _BumpMap; fixed4 _Color; float _Bump, _Smooth, _Glow;
        struct Input { float2 uv_BumpMap; float4 color : COLOR; float facing : VFACE; };
        void surf(Input IN, inout SurfaceOutputStandard o) {
            float3 c = _Color.rgb * IN.color.rgb;
            float3 n = UnpackNormal(tex2D(_BumpMap, IN.uv_BumpMap));
            o.Normal = normalize(float3(n.xy * _Bump, n.z));
            if (IN.facing < 0) o.Normal.z = -o.Normal.z; // light the inside of the hood from its own side
            o.Albedo = c; o.Emission = c * _Glow; o.Smoothness = _Smooth;
        }
        ENDCG
    }
    FallBack "Standard"
}
