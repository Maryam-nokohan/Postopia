Shader "ZapCity/Beam" {
    Properties { _Color ("Color", Color) = (1,.65,.3,.22) }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off Cull Off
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
                float3 view = _WorldSpaceCameraPos - i.world;
                float soft = pow(abs(dot(normalize(i.normal), normalize(view))), 2.5); // edges fade out
                float height = saturate((i.world.y + 32) / 31); // 0 at the cave floor, 1 at the ceiling
                float close = saturate(length(view) / 6);
                float drift = .85 + .15 * sin(i.world.y * .7 - _Time.y * 1.3 + i.world.x * .4);
                return float4(_Color.rgb, _Color.a * soft * lerp(.15, 1, height * height) * close * drift);
            }
            ENDCG
        }
    }
}
