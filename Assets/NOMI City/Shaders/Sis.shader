Shader "NOMI/Sis"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" } Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "Sis"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _NomiHortum, _NomiFogCol, _NomiFogPar, _NomiSunCol, _NomiSunDir, _NomiWet; float _NomiFrame; TEXTURE2D(_NomiNoise); SAMPLER(sampler_NomiNoise);
            // height fog with sun shafts read from the shadow map
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord; half4 src = clamp(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv), 0, 80); float z = SampleSceneDepth(uv); bool sky = z <= 1e-7; if (_NomiFogPar.x <= 0) return src;
                float3 pw = ComputeWorldSpacePosition(uv, sky ? 1e-6 : z, UNITY_MATRIX_I_VP), o = GetCameraPositionWS(), d = pw - o; float L = length(d); d /= L; L = min(L, sky ? 900 : 6000); float k = _NomiFogPar.y, b = _NomiFogPar.x * exp(-(o.y - _NomiFogPar.z) * k);
                float od = abs(d.y) < 1e-4 ? b * L : b * (1 - exp(-L * d.y * k)) / (d.y * k); if (sky) od *= lerp(.5, .10, saturate(_NomiHortum.w)); float T = exp(-od); float mu = dot(d, _NomiSunDir.xyz); float ph = .35 + _NomiFogPar.w * pow(saturate(mu * .5 + .5), 12) * 3;
                float jit = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(.06711056, .00583715))) + _NomiFrame * .61803); float R = min(L, 170), lit = 0; const int n = 14; for (int j = 0; j < n; j++) { float t = (j + jit) / n; float3 p = o + d * (t * t * R); lit += MainLightRealtimeShadow(TransformWorldToShadowCoord(p)) * 2 * t; } lit /= n;
                half3 f = _NomiFogCol.rgb + _NomiSunCol.rgb * .11 * ph * lerp(lit, .75, saturate((L - 170) / 500)); return half4(src.rgb * T + f * (1 - T), src.a);
            }
            ENDHLSL
        }
    }
}
