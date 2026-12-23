Shader "NOMI/HafifYaprak"
{
    Properties
    {
        _A("Renk", 2D) = "white" {}
        _Tint("Ton", Color) = (1,1,1,1)
        _Cut("Kesme", Float) = 0.42
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" } Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "NomiHafif.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint; float _Cut;
            CBUFFER_END
            TEXTURE2D(_A); SAMPLER(sampler_A);
            half4 Frag(V i) : SV_Target
            {
                half4 a = SAMPLE_TEXTURE2D(_A, sampler_A, i.uv); clip(a.a - _Cut); half3 up = _NomiSunCol.rgb * saturate(_NomiSunDir.y) * .55 + Amb(half3(0, 1, 0)) * .7;
                return half4(Out(Snow(a.rgb * _Tint.rgb, i.n * .8) * (i.lit * .5 + up * .6), i.pw), 1);
            }
            ENDHLSL
        }
    }
}
