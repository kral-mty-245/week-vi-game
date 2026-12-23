Shader "NOMI/HafifDeniz"
{
    Properties
    {
        [Normal] _N("Dalga", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+40" }
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" } Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "NomiHafif.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _N_ST;
            CBUFFER_END
            TEXTURE2D(_N); SAMPLER(sampler_N);
            half4 Frag(V i) : SV_Target
            {
                float2 p = i.pw.xz; float t = _Time.y; half2 a = UnpackNormal(SAMPLE_TEXTURE2D(_N, sampler_N, frac(p * .031 / 8) * 8 + t * .02)).xy + UnpackNormal(SAMPLE_TEXTURE2D(_N, sampler_N, frac(p.yx * .083 / 8) * 8 - t * .03)).xy;
                float3 v = normalize(GetCameraPositionWS() - i.pw); half3 n = normalize(half3(a.x * .16, 1, a.y * .16)); half fr = .03 + .97 * pow(1 - saturate(dot(n, v)), 5); float3 d = reflect(-v, n);
                half3 sky = lerp(_NomiFogCol.rgb, _NomiAmbUp.rgb, saturate(d.y * 1.6)); half3 c = half3(.012, .055, .065) * (_NomiAmbUp.rgb + _NomiSunCol.rgb * .4) + sky * fr + _NomiSunCol.rgb * pow(saturate(dot(d, _NomiSunDir.xyz)), 90) * .8; return half4(Out(c, i.pw), 1);
            }
            ENDHLSL
        }
    }
}
