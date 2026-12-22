Shader "NOMI/CamSeffaf"
{
    Properties
    {
        _Tint("Ton", Color) = (0.75,0.88,0.88,0.16)
    }
    HLSLINCLUDE
    #include "NomiOrtak.hlsl"
    CBUFFER_START(UnityPerMaterial)
    float4 _Tint;
    CBUFFER_END
    struct A { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; float2 u2 : TEXCOORD1; float2 u3 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_POSITION; float3 pw : TEXCOORD0; float3 n : TEXCOORD1; float4 t : TEXCOORD2; float2 uv : TEXCOORD3; nointerpolation float2 u2 : TEXCOORD4; nointerpolation float2 u3 : TEXCOORD5; UNITY_VERTEX_INPUT_INSTANCE_ID };
    float3 Move(float3 p, A i) { return p; }
    half4 Shade(V i, bool front)
    {
        float3 v = normalize(GetCameraPositionWS() - i.pw), n = normalize(i.n) * (front ? 1 : -1); half f = .05 + .95 * pow(1 - saturate(dot(n, v)), 5); float4 vis = NomiVis(i.pw, n); half3 r = NomiReflection(i.pw, n, v, .03, vis.w); half a = saturate(_Tint.a + f);
        half3 h = normalize(v + _NomiSunDir.xyz); return half4((r * f + _Tint.rgb * _Tint.a * NomiAmbient(n) * vis.w * .6 + _NomiSunCol.rgb * pow(saturate(dot(n, h)), 900) * 6) / max(a, .001), a);
    }
    V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); o.pw = Move(TransformObjectToWorld(i.p.xyz), i); o.n = TransformObjectToWorldNormal(i.n); o.t = float4(TransformObjectToWorldDir(i.t.xyz), i.t.w * GetOddNegativeScale()); o.uv = i.uv; o.u2 = i.u2; o.u3 = i.u3; o.cs = TransformWorldToHClip(o.pw); return o; }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" } Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); 
            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
            #endif
                return Shade(i, front); }
            ENDHLSL
        }

    }
}
