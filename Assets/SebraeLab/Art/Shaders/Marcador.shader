Shader "SebraeLab/Marcador" {
 Properties {
  _Cor ("Cor", Color) = (1,0.68,0.14,1)
  [Enum(UnityEngine.Rendering.CompareFunction)] _TesteDeProfundidade ("Teste de profundidade", Float) = 8
  [Enum(Off,0,On,1)] _EscritaDeProfundidade ("Escrita de profundidade", Float) = 0
 }
 SubShader {
  Tags { "Queue"="Overlay" "IgnoreProjector"="True" "RenderType"="Transparent" }
  Lighting Off Cull Off ZWrite [_EscritaDeProfundidade] ZTest [_TesteDeProfundidade]
  Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   fixed4 _Cor;
   struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct v2f { float4 vertex : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
   v2f vert (appdata v)
   {
    v2f o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.vertex = UnityObjectToClipPos(v.vertex);
    return o;
   }
   fixed4 frag (v2f i) : SV_Target { return _Cor; }
   ENDCG
  }
 }
}
