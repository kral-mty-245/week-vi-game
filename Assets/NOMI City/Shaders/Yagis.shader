// Falling rain or hail: one mesh of streaks that wraps around the camera. Thin, short and see-through; slanted by the wind; stops at the first roof.
Shader "NOMI/Yagis"
{
    Properties { _Mode("0 yagmur 1 dolu", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+40" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
            CBUFFER_START(UnityPerMaterial)
            float _Mode;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float2 r : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 pw : TEXCOORD1; half a : TEXCOORD2; };
            V vert(A v)
            {
                V o = (V)0; o.cs = float4(2, 2, 2, 1); o.uv = v.uv; bool hail = _Mode > .5; if (v.r.x > (hail ? _NomiYag.y * .35 : _NomiYag.x)) return o;
                float3 box = float3(26, 15, 26), cam = GetCameraPositionWS(); float fall = hail ? 13 + 3 * v.r.y : 8.2 + 2.2 * v.r.y; float3 vel = float3(_NomiWind.x * _NomiWind.z * 5.2, -fall, _NomiWind.y * _NomiWind.z * 5.2);
                float3 fwd = -UNITY_MATRIX_V[2].xyz; float3 mid = cam + float3(fwd.x, 0, fwd.z) * 8; float3 p = v.p.xyz * box + float3(_NomiAkis.x * .58, -fall * _Time.y, _NomiAkis.y * .58); float3 pw = (frac((p - mid) / box) - .5) * box + mid;
                if (pw.y < NomiTop(pw.xz) + .02) return o; float3 rel = pw - cam; float d = length(rel); float3 vr = vel - _NomiKam.xyz; float sp = length(vr); float3 al = vr / sp, sd = normalize(cross(al, rel / d));
                float px = d / (UNITY_MATRIX_P._m11 * _ScreenParams.y * .5); float w0 = hail ? .006 : .0016 + .0010 * v.r.y, w = max(w0, px * .62), len = hail ? w * 1.6 : min(.05 + sp * .0085, .30); pw += sd * v.uv.x * w + al * v.uv.y * len;
                o.pw = pw; o.cs = TransformWorldToHClip(pw); o.a = (hail ? 1 : .42) * lerp(.35, 1, saturate(w0 / w)) * saturate((d - .7) / .9) * saturate((13.5 - d) / 5); return o;
            }
            half4 frag(V i) : SV_Target
            {
                half e = saturate(1 - i.uv.x * i.uv.x); e *= _Mode > .5 ? saturate(1 - i.uv.y * i.uv.y) * 2 : smoothstep(1, .15, abs(i.uv.y)); half3 c = (_NomiAmbUp.rgb * .62 + _NomiAmbSide.rgb * .38) * (_Mode > .5 ? .95 : .80) + _NomiSunCol.rgb * .05;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; inputData.positionWS = i.pw; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); uint n = GetAdditionalLightsCount(); half3 l = 0;
                LIGHT_LOOP_BEGIN(n) Light q = GetAdditionalLight(lightIndex, i.pw, half4(1, 1, 1, 1)); l += q.color * q.distanceAttenuation; LIGHT_LOOP_END
                c += min(l * .30, 4);
                #endif
                return half4(c, saturate(e * i.a));
            }
            ENDHLSL
        }
    }
}
