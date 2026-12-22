// Flood: brown water that rises in the streets, with waves, foam at every edge and rings of rain
Shader "NOMI/Sel"
{
    Properties { [Normal] _N("Dalga", 2D) = "bump" {} }
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite On Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma vertex vert
            #pragma fragment frag
            #include "NomiOrtak.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_N); SAMPLER(sampler_N);
            struct V { float4 cs : SV_POSITION; float3 pw : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.pw = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.pw); return o; }
            half4 frag(V i) : SV_Target
            {
                float2 fl = float2(.35, .12) * _Time.y; half3 a = UnpackNormal(SAMPLE_TEXTURE2D(_N, sampler_N, i.pw.xz * .21 + fl)), b = UnpackNormal(SAMPLE_TEXTURE2D(_N, sampler_N, i.pw.zx * .083 - fl * .6)); float dist = distance(GetCameraPositionWS(), i.pw); float2 g = (a.xy + b.xy * 1.3) * .16 / (1 + dist * .02) + NomiRings(i.pw.xz, _NomiYag.x) * .13 * saturate(1.15 - dist * .10);
                float2 uv = GetNormalizedScreenSpaceUV(i.cs); float3 bg = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP); float dep = max(0, i.pw.y - bg.y); half n = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, i.pw.xz * .31 + fl * .3).g, foam = smoothstep(.055, .0, dep - n * .035) * .55 + smoothstep(.62, .80, SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, i.pw.xz * float2(.035, .11) - fl * .12).b) * n * .16;
                NomiSurf s; s.albedo = lerp(half3(.115, .085, .052), half3(.52, .48, .40), foam); s.metal = 0; s.smooth = lerp(.93, .35, foam); s.n = normalize(float3(g.x, 1, g.y)); s.ao = 1; s.emit = 0; s.trans = 0; s.coat = 0; float3 v = normalize(GetCameraPositionWS() - i.pw); return half4(NomiLight(s, i.pw, v, i.cs), saturate(dep * 9 + foam) * .96);
            }
            ENDHLSL
        }
    }
}
