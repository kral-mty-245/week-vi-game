// Vehicle glass: thin tint, sky reflection that grows at a flat angle, sun glint and a crack picture once it is hit.
Shader "ViceCity/CarGlass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.03,0.045,0.05,0.34)
        _CrackTex ("Cracks", 2D) = "black" {}
        _Crack ("Cracked", Range(0,1)) = 0
        _Hit ("Hit point (uv)", Vector) = (0.5,0.5,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            Name "Glass"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_CrackTex); SAMPLER(sampler_CrackTex);
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint; float4 _Hit; half _Crack;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; };
            V vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n);
                o.uv = i.uv; o.fog = ComputeFogFactor(o.pos.z); return o;
            }
            half4 frag(V i) : SV_Target
            {
                half3 v = GetWorldSpaceNormalizeViewDir(i.ws), n = normalize(i.n);
                if (dot(n, v) < 0) n = -n;
                Light sun = GetMainLight();
                half3 sky = GlossyEnvironmentReflection(reflect(-v, n), 0.03h, 1.0h);
                half fr = 0.05 + 0.75 * Pow4(1 - saturate(dot(n, v)));
                half spec = pow(saturate(dot(n, normalize(v + sun.direction))), 420) * 3;
                half light = saturate(dot(n, sun.direction) * 0.5 + 0.5);
                half3 amb = SampleSH(n) + sun.color * light * 0.6;
                half a = _Tint.a;
                half3 c = _Tint.rgb * amb * a + sky * fr + sun.color * spec;
                half4 k = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, (i.uv - _Hit.xy) * 0.62 + 0.5) * _Crack;
                half ca = saturate(k.r * 0.95 + k.g * 0.34);
                a = max(saturate(a + fr), ca);
                c = lerp(c, amb * half3(0.78, 0.86, 0.88), ca);
                c = MixFogColor(c, unity_FogColor.rgb * a, InitializeInputDataFog(float4(i.ws, 1), i.fog));
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
