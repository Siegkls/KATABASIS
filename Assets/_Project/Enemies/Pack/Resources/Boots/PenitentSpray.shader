Shader "Katabasis/PenitentSpray" {
 SubShader {
  Tags { "Queue"="Geometry+15" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Tags { "LightMode"="SRPDefaultUnlit" }
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float4 positionOS:POSITION; half4 color:COLOR; };
   struct Output { float4 positionCS:SV_POSITION; half4 color:COLOR; };
   Output vert(Input v) {
    Output o;
    o.positionCS=TransformObjectToHClip(v.positionOS.xyz);
    o.color=v.color;
    return o;
   }
   half4 frag(Output i):SV_Target { return half4(i.color.rgb,1); }
   ENDHLSL
  }
 }
}
