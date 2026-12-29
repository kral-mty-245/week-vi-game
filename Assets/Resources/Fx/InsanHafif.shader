// The realistic people on phones and smart boards: one picture, clothes and hair tinted like on the PC, one sun per vertex, no normal map.
// In NOMI City (_NomiFogPar.w = 1) the light of that city, everywhere else the light of the scene.
Shader "ViceCity/InsanHafif"
{
    Properties
    {
        _A("Renk", 2D) = "white" {}
        _Ust("Ust boya", Color) = (1,1,1,0)
        _Alt("Alt boya", Color) = (1,1,1,0)
        _Sac("Sac boya", Color) = (1,1,1,0)
    }
    HLSLINCLUDE
    #pragma target 2.0
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
    float4 _A_ST; half4 _Ust, _Alt, _Sac;
    CBUFFER_END
    TEXTURE2D(_A); SAMPLER(sampler_A);
    // colour of a vertex: r upper clothes, g lower clothes, b hair, a gloss (.86 skin, 1 eyes)
    struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 u2 : TEXCOORD1; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct D { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half3 n : TEXCOORD1; };
    D Flat(A i) { D o; UNITY_SETUP_INSTANCE_ID(i); o.cs = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; o.n = TransformObjectToWorldNormal(i.n); return o; }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" } Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _NomiSunCol, _NomiSunDir, _NomiAmbUp, _NomiAmbSide, _NomiAmbDown, _NomiFogCol, _NomiFogPar;
            struct V { float4 cs : SV_POSITION; float3 uv : TEXCOORD0; half4 lit : TEXCOORD1; half4 c : TEXCOORD2; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); float3 w = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(w); half3 n = TransformObjectToWorldNormal(i.n);
                half skin = smoothstep(.72, .80, i.c.a); o.uv = float3(i.uv, 1 / max(pow(abs(i.u2.x), 2.2), .004)); o.c = half4(i.c.rgb, skin);
                if (_NomiFogPar.w > .5)
                {
                    half3 a = n.y > 0 ? lerp(_NomiAmbSide.rgb, _NomiAmbUp.rgb, n.y) : lerp(_NomiAmbSide.rgb, _NomiAmbDown.rgb, -n.y);
                    o.lit.rgb = _NomiSunCol.rgb * saturate(dot(n, _NomiSunDir.xyz)) + a * .85; float q = distance(GetCameraPositionWS(), w) * _NomiFogPar.x; o.lit.a = 1 - exp(-q * q * 1.25);
                }
                else { o.lit.rgb = _MainLightColor.rgb * saturate(dot(n, _MainLightPosition.xyz)) + SampleSH(n) * 1.15 + .02; o.lit.a = ComputeFogFactor(o.cs.z); }
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 a = SAMPLE_TEXTURE2D(_A, sampler_A, i.uv.xy); clip(a.a - .36);
                half r = min(dot(a.rgb, half3(.2126, .7152, .0722)) * i.uv.z, 2.4), m = saturate((a.a - .62) * 2.8); half3 c = a.rgb * lerp(half3(1, 1, 1), half3(.74, .67, .62), i.c.a);
                c = lerp(c, _Ust.rgb * r, i.c.r * _Ust.a * m); c = lerp(c, _Alt.rgb * r, i.c.g * _Alt.a * m); c = lerp(c, _Sac.rgb * r, i.c.b * _Sac.a * .85);
                c *= i.lit.rgb; if (_NomiFogPar.w > .5) { c = lerp(c, _NomiFogCol.rgb, i.lit.a); return half4(c * (1 + c * .11) / (1 + c * .55), 1); }
                return half4(MixFog(c, i.lit.a), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } Cull Off ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            D vs(A i) { D o = Flat(i); o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(i.p.xyz), o.n, _LightDirection))); return o; }
            half4 fs(D i) : SV_Target { clip(SAMPLE_TEXTURE2D(_A, sampler_A, i.uv).a - .36); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } Cull Off ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Flat
            #pragma fragment fd
            #pragma multi_compile_instancing
            half fd(D i) : SV_Target { clip(SAMPLE_TEXTURE2D(_A, sampler_A, i.uv).a - .36); return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Flat
            #pragma fragment fn
            #pragma multi_compile_instancing
            half4 fn(D i) : SV_Target { clip(SAMPLE_TEXTURE2D(_A, sampler_A, i.uv).a - .36); return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
