Shader "DriftCombat/Stage" {
 Properties {
 _MainTex("Layer",2D)="white"{}
 _Index("Index",Float)=0
 _Weight("Parallax",Float)=0
 _Activity("Activity",Range(0,1))=1

 }
 SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" }
 Pass {
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 CGPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex;
 float _Index,_Weight,_Activity; float4 _Stage,_Motion;
 struct OutData{float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
 OutData vert(appdata_base v){OutData o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;return o;}
 float4 READ(float2 st){return tex2Dlod(_MainTex,float4(st.x,1-st.y,0,0));}
 float4 frag(OutData i):SV_Target{
 float2 pos=float2(i.uv.x,1-i.uv.y);
 float clockSec=_Motion.x,Depth=_Weight,Warp=_Motion.z,Activity=_Activity,Shade=_Motion.w;
 int idx=(int)_Index;
 #include "Stage.cginc"
 }
 ENDCG
 }
 }
}
