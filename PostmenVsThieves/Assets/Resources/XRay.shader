// A glowing outline drawn over everything, so postmen show through walls (see Vision.cs).
Shader "PvT/XRay" {
    Properties { _Color ("Color", Color) = (1,.2,.5,1) }
    SubShader {
        Tags { "Queue"="Overlay" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off ZTest Always Cull Back
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };
            v2f vert(appdata_base v) {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz; o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            float4 frag(v2f i) : SV_Target {
                float rim = 1 - saturate(dot(normalize(i.normal), normalize(_WorldSpaceCameraPos - i.world)));
                float pulse = .85 + .15 * sin(_Time.y * 6);
                return float4(_Color.rgb, (.6 + .4 * rim) * pulse * _Color.a);
            }
            ENDCG
        }
    }
}
