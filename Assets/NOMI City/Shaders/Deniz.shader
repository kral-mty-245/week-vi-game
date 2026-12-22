// The sea of NOMI City: three moving wave pictures, calm slicks, white caps in strong wind, foam where the water meets a wall, mirror of the harbour
Shader "NOMI/Deniz"
{
    Properties { [Normal] _N("Dalga", 2D) = "bump" {} }
    SubShader
    {
        Tags { "Queue"="Transparent-30" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Back ZWrite On Blend SrcAlpha OneMinusSrcAlpha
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
            half2 W(float2 uv) { return UnpackNormal(SAMPLE_TEXTURE2D(_N, sampler_N, uv)).xy; }
            half2 WG(float2 uv, float2 x, float2 y) { return UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_N, sampler_N, uv, x, y)).xy; }
            half4 frag(V i) : SV_Target
            {
                float2 p = i.pw.xz, d = _NomiWind.xy; float t = _Time.y, dist = distance(GetCameraPositionWS(), i.pw); half g = saturate(_NomiWind.z);
                half slick = smoothstep(.36, .62, SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, p * .0023 + t * .0004).b * .7 + SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, p * .011 - t * .001).r * .3), amp = lerp(.105, .26, g) * lerp(.55, 1.25, slick);
                float2 q = float2(p.x * .82 - p.y * .57, p.x * .57 + p.y * .82);
                half2 a = W(p * .031 + d * t * .020), b = W(q * .083 - d.yx * t * .031), c = 0, e = 0; float2 px = ddx(p), py = ddy(p), qx = ddx(q), qy = ddy(q); [branch] if (dist < 260) { c = WG(p * .27 + float2(.05, .034) * t, px * .27, py * .27); e = WG(q * .71 - float2(.09, .06) * t, qx * .71, qy * .71); }
                half2 s2 = a * 1.0 / (1 + dist * .0015) + b * .9 / (1 + dist * .006) + c * .7 / (1 + dist * .03) + e * .45 / (1 + dist * .09); s2 *= amp; [branch] if (dist < 11 && _NomiYag.x > .01) s2 += NomiRings(p, _NomiYag.x) * .13 * saturate(1.15 - dist * .10);
                float2 uv = GetNormalizedScreenSpaceUV(i.cs); float3 bg = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP); float dep = max(0, i.pw.y - bg.y);
                half n = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, p * .27 + t * .02).g, n2 = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, p * 1.1 - t * .03).a;
                half foam = smoothstep(.30 + .12 * sin(t * .9 + p.x * .13 + p.y * .11), 0, dep - n * .20) * smoothstep(.25, .75, n * .7 + n2 * .5) * .55; half cap = smoothstep(.78, .92, SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, p * float2(.021, .057) + d * t * .012).b + n2 * .10) * saturate(_NomiWind.z * 1.7 - .95) * n; foam = saturate(foam + cap * .8);
                NomiSurf s; s.albedo = lerp(half3(.006, .022, .026) + half3(.004, .016, .015) * saturate(a.x + b.y + .4), half3(.55, .60, .60), foam); s.metal = 0; s.smooth = lerp(lerp(.95, .74, saturate(dist / 420)), .35, foam); s.n = normalize(float3(s2.x, 1, s2.y)); s.ao = 1; s.emit = 0; s.trans = 0; s.coat = 0;
                float3 v = normalize(GetCameraPositionWS() - i.pw); s.n = normalize(s.n + v * saturate(.02 - dot(s.n, v))); return half4(NomiLight(s, i.pw, v, i.cs), saturate(1.02 - exp(-dep * 4.2) + foam));
            }
            ENDHLSL
        }
    }
}
