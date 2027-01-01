Shader "Hidden/WNB/NuInk" {
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" }
  Pass {
   ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct V {float4 vertex:POSITION;float4 col:COLOR;};
   struct F {float4 vertex:SV_POSITION;float4 col:COLOR;};
   F vert(V i){
    F o;o.vertex=UnityObjectToClipPos(i.vertex);o.col=i.col;
    #ifndef UNITY_COLORSPACE_GAMMA
    o.col.rgb=GammaToLinearSpace(o.col.rgb);
    #endif
    return o;
   }
   fixed4 frag(F i):SV_Target{return i.col;}
   ENDCG
  }
 }
}
