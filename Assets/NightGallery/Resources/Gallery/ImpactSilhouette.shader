Shader "Hidden/NightGallery/ImpactSilhouette" {
 Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} _Color ("Tint", Color) = (1,1,1,1) }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
  Cull Off ZWrite Off Blend One OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex SpriteVert
   #pragma fragment Flash
   #include "UnitySprites.cginc"
   fixed4 Flash(v2f i):SV_Target {
    fixed a=SampleSpriteTexture(i.texcoord).a*i.color.a;
    return fixed4(a,a,a,a);
   }
   ENDCG
  }
 }
}
