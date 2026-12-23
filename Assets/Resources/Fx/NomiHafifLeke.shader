Shader "NOMI/HafifLeke"
{
    Properties
    {
        _A("Renk", 2D) = "white" {}
        _Tint("Ton", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Geometry+60" }
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" } Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha Offset -1,-1
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "NomiHafif.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            CBUFFER_END
            TEXTURE2D(_A); SAMPLER(sampler_A);
            half4 Frag(V i) : SV_Target { half4 a = SAMPLE_TEXTURE2D(_A, sampler_A, i.uv) * _Tint; return half4(Out(a.rgb * i.lit, i.pw), a.a * (1 - _NomiYag.z * .8 * saturate(i.n.y))); }
            ENDHLSL
        }
    }
}
