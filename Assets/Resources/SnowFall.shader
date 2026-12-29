// Falling snow: one mesh of flakes that wraps around the camera, so it never runs out however fast the player drives.
Shader "ViceCity/SnowFall"
{
    Properties { _Color ("Color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Name "Snow"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _VcDry; float _VcDryOn;   // the flat the player is in: no flakes inside its walls
            CBUFFER_START(UnityPerMaterial)
            float4 _Color, _Box, _Drift, _Vel;   // _Drift: xz wind offset, y fall time; _Vel: wind minus camera speed
            float _Amount, _Near;
            CBUFFER_END
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float2 r : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half a : TEXCOORD1; };
            v2f vert(appdata v)
            {
                v2f o; o.uv = v.uv; o.a = 0; o.pos = float4(2, 2, 2, 1);
                if (v.r.x > _Amount) return o;
                float3 cam = _WorldSpaceCameraPos; float fall = 1.7 + v.r.y * 1.5;
                float3 p = v.vertex.xyz * _Box.xyz + float3(_Drift.x, -_Drift.y * fall, _Drift.z);
                float3 rel = (frac((p - cam) / _Box.xyz) - 0.5) * _Box.xyz;
                float w = _Drift.y * (0.8 + v.r.y) + v.r.x * 60.0;
                rel.x += sin(w) * 0.22; rel.z += cos(w * 0.8) * 0.22;
                if (_VcDryOn > 0.5) { float3 q = abs(mul(_VcDry, float4(cam + rel, 1)).xyz); if (max(q.x, max(q.y, q.z)) < 0.5) return o; }
                float3 c = mul((float3x3)UNITY_MATRIX_V, rel), vel = mul((float3x3)UNITY_MATRIX_V, _Vel.xyz - float3(0, fall, 0));
                float d = length(rel), sp = length(vel.xy), size = lerp(0.014, 0.034, v.r.y);
                float2 along = sp > 0.01 ? vel.xy / sp : float2(0, 1), side = float2(along.y, -along.x);
                float len = size + min(sp * 0.008, 0.45);
                c.xy += side * v.uv.x * size + along * v.uv.y * len;
                o.pos = mul(UNITY_MATRIX_P, float4(c, 1));
                o.a = saturate((d - _Near) / 1.2) * saturate((_Box.x * 0.5 - d) / 5.0) * lerp(1.0, 0.5, saturate(sp * 0.02));
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half f = saturate(1.0 - dot(i.uv, i.uv));
                return half4(_Color.rgb, _Color.a * i.a * saturate(f * 1.6));
            }
            ENDHLSL
        }
    }
}
