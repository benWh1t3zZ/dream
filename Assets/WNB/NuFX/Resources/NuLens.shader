Shader "Hidden/WNB/NuLens" {
 Properties { _MainTex("Source",2D)="white"{} }
 SubShader { Pass {
  Cull Off ZWrite Off ZTest Always
  CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment frag
  #include "UnityCG.cginc"
  sampler2D _MainTex;
  float4 _View,_Pin;
  fixed4 frag(v2f_img i):SV_Target {
    float2 uv=.5+(i.uv-.5)/(1+.145*_Pin.w)+_View.zw/_View.xy;
    float2 d=(uv-_Pin.xy)*_View.xy;
    float w=_Pin.z*exp(-1.45*d.x*d.x-.86*d.y*d.y);
    uv+=d*float2(1.48,-.35)*w/_View.xy;
    uv=1-abs(1-abs(uv));
    return tex2D(_MainTex,uv);
  }
  ENDCG
 } }
}
