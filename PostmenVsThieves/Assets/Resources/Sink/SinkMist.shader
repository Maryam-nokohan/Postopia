// From the Postopia "The Sink V2" package. _Floor is the height The Sink stands at in the game.
Shader "PvT/SinkMist"
{
 Properties { _Floor ("Floor", Float) = 0 }
 SubShader
 {
  Tags { "Queue"="Geometry" "RenderType"="Opaque" }
  Pass
  {
   Cull Off
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   float _Floor;
   struct InputData { float4 vertex : POSITION; float4 color : COLOR; };
   struct Raster { float4 pos : SV_POSITION; float3 rgb : TEXCOORD0; float3 world : TEXCOORD1; float3 local : TEXCOORD2; };
   Raster vert(InputData v)
   {
    Raster o;
    o.pos=UnityObjectToClipPos(v.vertex);
    o.rgb=v.color.rgb;
    o.local=v.vertex.xyz;
    o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
    return o;
   }
   float hash3(float3 p)
   {
    p=frac(p*0.1031);
    p+=dot(p,p.yzx+33.33);
    return frac((p.x+p.y)*p.z);
   }
   float grain(float3 p)
   {
    float3 a=floor(p), t=frac(p);
    t=t*t*(3-2*t);
    float4 b=float4(hash3(a),hash3(a+float3(1,0,0)),hash3(a+float3(0,1,0)),hash3(a+float3(1,1,0)));
    a.z+=1;
    float4 c=float4(hash3(a),hash3(a+float3(1,0,0)),hash3(a+float3(0,1,0)),hash3(a+float3(1,1,0)));
    float4 d=lerp(b,c,t.z);
    return lerp(lerp(d.x,d.y,t.x),lerp(d.z,d.w,t.x),t.y);
   }
   float4 frag(Raster i):SV_Target
   {
    float haze=(1-exp(-max(0,distance(i.world,_WorldSpaceCameraPos)-10)*.024))*clamp((35-(i.world.y-_Floor))/25,.2,1);
    float3 paint=lerp(i.rgb,float3(.12,.31,.235),haze);
    float3 p=i.local*3.6;
    float g=grain(p)*.54+grain(p*2.7)*.29+grain(p*7.9)*.17;
    paint*=lerp(.67,1.04,smoothstep(.22,.74,g));
    #ifndef UNITY_COLORSPACE_GAMMA
     paint=GammaToLinearSpace(paint);
    #endif
    return float4(paint,1);
   }
   ENDCG
  }
 }
}
