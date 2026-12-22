// Where drops land: small crowns of water on streets, cars and roofs around the camera. Hail stones jump instead.
Shader "NOMI/Sicrama"
{
    SubShader
    {
        Tags { "Queue"="Transparent+30" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma vertex vert
            #pragma fragment frag
            #include "NomiOrtak.hlsl"
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float2 r : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 pw : TEXCOORD1; nointerpolation float4 k : TEXCOORD2; };
            V vert(A v)
            {
                V o = (V)0; o.cs = float4(2, 2, 2, 1); o.uv = v.uv; bool hail = v.r.x > 1 - .5 * _NomiYag.y; if (!hail && v.r.x > _NomiYag.x * .95) return o; float T = hail ? .5 : .24 + .16 * v.r.y, t = _Time.y / T + v.r.y * 37, cy = floor(t), f = t - cy; float2 h = Hash2(float2(cy * 1.37, v.r.x * 991)), h2 = Hash2(float2(v.r.x * 577, cy * 2.71));
                float3 cam = GetCameraPositionWS(), fwd = -UNITY_MATRIX_V[2].xyz; float2 mid = cam.xz + fwd.xz * 7, xz = (frac(h - mid / 20) - .5) * 20 + mid; float y = NomiTop(xz); float3 b = float3(xz.x, y + .004, xz.y), rel = b - cam; float d = length(rel); if (y > cam.y + 1 || d > 13 || d < .6) return o;
                float s = hail ? .011 : (.030 + .035 * h2.x) * (.55 + .7 * f); if (hail) { float2 g = (h2 - .5) * .7 * f; b += float3(g.x, .30 * h2.y * 4 * f * (1 - f) + s, g.y); } float3 sd = normalize(cross(float3(0, 1, 0), rel / d)), up = hail ? normalize(cross(rel / d, sd)) : float3(0, 1, 0); b += sd * v.uv.x * s + up * (hail ? v.uv.y * s : (v.uv.y + 1) * s * .75);
                o.pw = b; o.cs = TransformWorldToHClip(b); o.k = float4(f, h2.x, saturate((13 - d) / 5), hail); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float f = i.k.x; half a = 0; half3 c = (_NomiAmbUp.rgb * .6 + _NomiAmbSide.rgb * .4) * .95;
                if (i.k.w > .5) a = saturate((1 - dot(i.uv, i.uv)) * 4);
                else { float2 p = float2(i.uv.x, i.uv.y * .5 + .5); for (int k = 0; k < 7; k++) { float2 h = Hash2(float2(k * 3.1, i.k.y * 91)); float x = (k / 6.0 * 2 - 1) * (.25 + .7 * f), y = (.35 + .75 * h.x) * 3.4 * f * (1 - f * .95); float r = .05 + .05 * h.y; a = max(a, smoothstep(r, r * .3, length((p - float2(x, y)) * float2(1, .75)))); } a = max(a, smoothstep(.16, 0, abs(p.y - .03)) * smoothstep(1, .5, abs(p.x) / (.3 + .7 * f)) * .5); a *= (1 - f) * .62; }
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; inputData.positionWS = i.pw; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); uint n = GetAdditionalLightsCount(); half3 l = 0;
                LIGHT_LOOP_BEGIN(n) Light q = GetAdditionalLight(lightIndex, i.pw, half4(1, 1, 1, 1)); l += q.color * q.distanceAttenuation; LIGHT_LOOP_END
                c += min(l * .30, 4);
                #endif
                return half4(c, a * i.k.z);
            }
            ENDHLSL
        }
    }
}
