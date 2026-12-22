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
            V vert(float4 p : POSITION) { V o; o.pw = TransformObjectToWorld(p.xyz); o.pw.y += .055 * sin(_Time.y * .52) + .03 * sin(_Time.y * .83 + 1.); o.cs = TransformWorldToHClip(o.pw); return o; }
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
                // the beach: rows of surf run to the shore (same line as NomiCity.Shore), clear turquoise water over the sand
                float mx = -p.x, off = -852 + 10 * sin(mx * .013) + 5 * sin(mx * .041 + 1) + (p.y - 9000); half bay = smoothstep(431, 450, mx) * (1 - smoothstep(905, 935, mx)) * step(-14, off) * (1 - smoothstep(130, 330, off)), surf = 0, clr = 0;
                [branch] if (bay > .005)
                {
                    half big = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, float2(mx, off * .4) * .0085 + t * .0012).b, v1 = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, p * .083 + float2(.003, .006) * t).r, v2 = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, p * .21 - float2(.004, -.009) * t + v1 * .12).r, lace = max(smoothstep(.80, .97, 1 - abs(v1 * 2 - 1)), smoothstep(.84, .98, 1 - abs(v2 * 2 - 1)) * .85); float ph = off / 19 + t * .125 + big * 1.5 + mx * .0021, f = frac(ph); half live = smoothstep(62, 30, off) * smoothstep(-6, 3, off), sel = smoothstep(.34, .56, SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, float2(mx * .0063, floor(ph) * .37)).r + (1 - off / 62) * .28);
                    half front = smoothstep(0, .035, f) * smoothstep(.16, .05, f), tail = smoothstep(.0, .06, f) * smoothstep(.80, .08, f) * lace * (.55 + .6 * n2); surf = saturate(front * smoothstep(.12, .42, n + n2 * .5) + tail * .8) * live * sel; surf = max(surf, smoothstep(4.5, .2, off) * saturate(lace + smoothstep(.55, .8, v2 + n2 * .25)) * .85 * step(-9, off)) * bay;
                    half hump = smoothstep(.30, .02, f) * smoothstep(0, .02, f) * live * sel * bay; s2.y += hump * .30; clr = bay * (1 - smoothstep(35, 210, off + (big - .5) * 60)); foam = max(foam, surf);
                }
                NomiSurf s; s.albedo = lerp(lerp(half3(.006, .022, .026) + half3(.004, .016, .015) * saturate(a.x + b.y + .4), half3(.012, .125, .135), clr), half3(.62, .66, .66), foam); s.metal = 0; s.smooth = lerp(lerp(.95, .74, saturate(dist / 420)), .35, foam); s.n = normalize(float3(s2.x, 1, s2.y)); s.ao = 1; s.emit = 0; s.trans = 0; s.coat = 0;
                float3 v = normalize(GetCameraPositionWS() - i.pw); s.n = normalize(s.n + v * saturate(.02 - dot(s.n, v))); return half4(NomiLight(s, i.pw, v, i.cs), saturate(1.02 - exp(-dep * lerp(4.2, 1.7, clr)) + foam));
            }
            ENDHLSL
        }
    }
}
