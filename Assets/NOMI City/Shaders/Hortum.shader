// Tornado: a turning funnel of dust, walked through step by step inside a box
Shader "NOMI/Hortum"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Front ZWrite Off ZTest Always Blend One SrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex vert
            #pragma fragment frag
            #include "NomiOrtak.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _NomiHortum;   // world position of the foot, w strength
            struct V { float4 cs : SV_POSITION; float3 pw : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.pw = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.pw); return o; }
            float2 N(float2 p) { return SAMPLE_TEXTURE2D_LOD(_NomiNoise, sampler_NomiNoise, p, 0).rg; }
            float Den(float3 p)
            {
                float h = p.y / 480; if (h < 0 || h > 1) return 0; float2 q = p.xz - float2(sin(h * 5.3 + _Time.y * .6), cos(h * 4.1 + _Time.y * .47)) * 24 * h; float r = length(q), R = 8 + 92 * pow(abs(h), 1.75), a = atan2(q.y, q.x) * .1591549; float sw = a - _Time.y * (.75 - .45 * h) + h * 2.2;
                float n = N(float2(sw, h * 2.6 - _Time.y * .16)).x * .62 + N(float2(sw * 3, h * 8 - _Time.y * .33)).y * .38; float k = r / R; float d = smoothstep(1.12, .72, k) * lerp(.45, 1, smoothstep(.25, .85, k)) * smoothstep(.30, .72, n + .08); d *= 1 - smoothstep(.82, 1, h) * .6;
                float b = smoothstep(58, 8, r + 26 * (n - .5)) * smoothstep(46, 0, p.y + 22 * (n - .5)) * (.25 + n); return max(d, b);
            }
            half4 frag(V i) : SV_Target
            {
                float3 o = GetCameraPositionWS(), d = normalize(i.pw - o); float2 uv = GetNormalizedScreenSpaceUV(i.cs); float z = SampleSceneDepth(uv); float far = z <= 1e-7 ? 1e5 : distance(ComputeWorldSpacePosition(uv, z, UNITY_MATRIX_I_VP), o);
                float3 lo = _NomiHortum.xyz - float3(130, 0, 130), hi = _NomiHortum.xyz + float3(130, 480, 130), iv = 1 / (abs(d) < 1e-5 ? 1e-5 : d), a = (lo - o) * iv, b = (hi - o) * iv; float t0 = max(0, max(max(min(a.x, b.x), min(a.y, b.y)), min(a.z, b.z))), t1 = min(far, min(min(max(a.x, b.x), max(a.y, b.y)), max(a.z, b.z))); if (t1 <= t0) return half4(0, 0, 0, 1);
                const int n = 30; float st = (t1 - t0) / n, T = 1, j = frac(52.9829189 * frac(dot(i.cs.xy, float2(.06711056, .00583715)))); half3 c = 0; half3 amb = _NomiAmbUp.rgb * .30 + _NomiAmbSide.rgb * .32;
                for (int k = 0; k < n; k++) { float3 p = o + d * (t0 + (k + j) * st) - _NomiHortum.xyz; float q = Den(p); if (q > .01) { float s2 = saturate(q - Den(p + _NomiSunDir.xyz * 14) + .35); float e = 1 - exp(-q * st * .24 * _NomiHortum.w); c += T * e * (amb * half3(.17, .15, .13) * (.35 + .9 * saturate(p.y / 330)) * (.45 + .75 * s2) + _NomiSunCol.rgb * .006 * s2); T *= 1 - e; if (T < .02) break; } }
                return half4(c, T);
            }
            ENDHLSL
        }
    }
}
