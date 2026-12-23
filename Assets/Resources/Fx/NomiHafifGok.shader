Shader "NOMI/HafifGok"
{
    Properties { _Cloud("Bulut", Range(0,1)) = 0.4 [NoScaleOffset] _NomiNoise("Gurultu", 2D) = "grey" {} }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" } Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "NomiHafif.hlsl"
            float _Cloud; float4 _NomiTrueSun, _NomiMoon; TEXTURE2D(_NomiNoise); SAMPLER(sampler_NomiNoise);
            struct S { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            S vert(float4 p : POSITION) { S o; o.cs = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            half4 frag(S i) : SV_Target
            {
                float3 d = normalize(i.d); half up = saturate(d.y); half3 c = lerp(_NomiFogCol.rgb, _NomiAmbUp.rgb * half3(.62, .80, 1.12), pow(up, .45)); half3 s = _NomiSunCol.rgb; half day = 1 - _NomiWet.z;
                float m = saturate(dot(d, _NomiTrueSun.xyz)); c += s * (pow(m, 900) * 6 + pow(m, 24) * .22) * day * (1 - _Cloud * .8); m = saturate(dot(d, _NomiMoon.xyz)); c += half3(.8, .85, .95) * smoothstep(.9994, .9997, m) * _NomiWet.z;
                float2 u = d.xz / (d.y + .14) * .11 + _Time.y * .0006; half n = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, u).b * .6 + SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, u * 3.1 + .3).r * .4; half k = smoothstep(1 - _Cloud * .85, 1.25 - _Cloud * .85, n + .28) * smoothstep(.0, .16, d.y);
                c = lerp(c, _NomiAmbUp.rgb * .75 + s * .30 * day, k * .85); return half4(c * (1 + c * .11) / (1 + c * .55), 1);
            }
            ENDHLSL
        }
    }
}
