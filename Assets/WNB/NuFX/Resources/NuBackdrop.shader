Shader "Hidden/WNB/NuBackdrop" {
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True"}
  GrabPass { }
  Pass {
   ZWrite Off Cull Off ZTest LEqual
   CGPROGRAM
   #pragma target 4.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "NuField.cginc"
   #include "NuSeam.cginc"
   #include "NuRings.cginc"
   float _WaveTick,_Warp;
   sampler2D _GrabTexture;
   float4 _Motion,_Bend,_A,_B,_ATime,_BTime;
   struct V { float4 vertex:POSITION; };
   struct F { float4 vertex:SV_POSITION; float4 screen:TEXCOORD0; float2 xy:TEXCOORD1; };
   F vert(V v){
      F o;o.vertex=UnityObjectToClipPos(v.vertex);o.screen=ComputeGrabScreenPos(o.vertex);o.xy=v.vertex.xy;return o;
   }
   half4 frag(F i):SV_Target{
      float x=i.xy.x*_Bend.w;
      NuOffset o=NuField(x,i.xy.y,_Motion.x,_Motion.y,0,0,_Bend.x,_Bend.y,_Bend.z);
      NuLip a=NuSlit(x,-i.xy.y,_A.x,-_A.y,_A.z,-_A.w,_ATime.x,_ATime.y);
      NuLip b=NuSlit(x,-i.xy.y,_B.x,-_B.y,_B.z,-_B.w,_BTime.x,_BTime.y);
      o.x+=_Warp*(a.x+b.x);o.y-=_Warp*(a.y+b.y);
      NuRing wave=NuWave(i.xy.x*_Bend.w,i.xy.y,_WaveTick);
      float2 offset=float2(o.x*_Bend.w,o.y)/unity_OrthoParams.xy;
      offset+=wave.offset*_Warp*i.xy/max(length(i.xy),.001)/unity_OrthoParams.xy;
      #if UNITY_UV_STARTS_AT_TOP
       offset.y=-offset.y;
      #endif
      float2 uv=i.screen.xy/i.screen.w+offset;
      uv=1-abs(1-abs(uv));
      half4 bg=tex2D(_GrabTexture,uv);
      bg.rgb*=o.shade;
      float3 ink=float3(191,13,23)/255.0;
      if(wave.core>0)ink=float3(254,110,84)/255.0;
      if(wave.inner>0)ink=float3(68,3,12)/255.0;
      #ifndef UNITY_COLORSPACE_GAMMA
      ink=GammaToLinearSpace(ink);
      #endif
      bg.rgb=lerp(bg.rgb,ink,wave.glow+wave.core+wave.inner);
      float3 lining=float3(a.red,a.green,a.blue)*b.shade+float3(b.red,b.green,b.blue);
      #ifndef UNITY_COLORSPACE_GAMMA
      lining=GammaToLinearSpace(saturate(lining));
      #endif
      bg.rgb=bg.rgb*(a.shade*b.shade)+lining;
      return bg;
   }
   ENDCG
  }
 }
}
