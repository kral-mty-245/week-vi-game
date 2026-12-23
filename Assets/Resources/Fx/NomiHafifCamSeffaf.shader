Shader "NOMI/HafifCamSeffaf"
{
    Properties
    {
        _Tint("Ton", Color) = (0.75,0.88,0.88,0.16)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" } Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "NomiHafif.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            CBUFFER_END
            half4 Frag(V i) : SV_Target { float3 v = normalize(i.pw - GetCameraPositionWS()); half fr = pow(1 - abs(dot(normalize(i.n), v)), 4); return half4(Out(_Tint.rgb * _NomiAmbUp.rgb, i.pw), saturate(_Tint.a + fr * .5)); }
            ENDHLSL
        }
    }
}
