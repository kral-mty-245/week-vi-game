Shader "WeeK/Puf"
{
    // soft round puff for fire and smoke; the shape is torn by noise and eaten away as the vertex alpha falls
    Properties { _Glow("Glow", Float) = 0 _Soft("Soft", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Glow, _Soft; CBUFFER_END
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; };
            float h(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float n(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h(i), h(i + float2(1, 0)), f.x), lerp(h(i + float2(0, 1)), h(i + 1), f.x), f.y); }
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.c = i.c; o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float2 q = i.uv * 2 - 1; float r = dot(q, q); float2 s = i.uv * 3.1 + i.c.rg * 17.0;
                float f = n(s) * 0.55 + n(s * 2.3 + 7) * 0.3 + n(s * 5.1 + 3) * 0.15;
                float body = saturate(1 - r) * 1.25 - f * 0.55; float a = saturate((body - (1 - i.c.a) * 0.75) * 3.2) * saturate(i.c.a * 2);
                clip(a - 0.004);
                Light l = GetMainLight(); float side = saturate(0.55 + 0.45 * dot(normalize(float3(q, 0.7)), normalize(mul((float3x3)UNITY_MATRIX_V, l.direction) + 1e-4)));
                float3 lit = i.c.rgb * (SampleSH(float3(0, 1, 0)) * 0.9 + l.color * side * 0.55);
                float3 hot = i.c.rgb * lerp(0.7, 2.6, saturate(body * 1.6)) + float3(1, 0.75, 0.35) * pow(saturate(body), 3) * 1.6;
                float3 col = lerp(lit, hot * _Glow, saturate(_Glow));
                return half4(col * a, a * lerp(1, 0.55, saturate(_Glow)));
            }
            ENDHLSL
        }
    }
}
