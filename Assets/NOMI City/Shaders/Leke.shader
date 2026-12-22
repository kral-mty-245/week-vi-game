Shader "NOMI/Leke"
{
    Properties
    {
        _A("Renk", 2D) = "white" {}
        _Tint("Ton", Color) = (1,1,1,1)
        _Smooth("Parlaklik", Float) = 0.2
        [Normal] _N("Normal", 2D) = "bump" {}
        _Grain("Asinma", Range(0,1)) = 0
    }
    HLSLINCLUDE
    #include "NomiOrtak.hlsl"
    CBUFFER_START(UnityPerMaterial)
    float4 _A_ST, _Tint; float _Smooth, _Grain;
    CBUFFER_END
    struct A { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; float2 u2 : TEXCOORD1; float2 u3 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_POSITION; float3 pw : TEXCOORD0; float3 n : TEXCOORD1; float4 t : TEXCOORD2; float2 uv : TEXCOORD3; nointerpolation float2 u2 : TEXCOORD4; nointerpolation float2 u3 : TEXCOORD5; UNITY_VERTEX_INPUT_INSTANCE_ID };
    TEXTURE2D(_A); SAMPLER(sampler_A); TEXTURE2D(_N);
    float3 Move(float3 p, A i) { return p; }
    half4 Shade(V i, bool front)
    {
        half4 a = SAMPLE_TEXTURE2D(_A, sampler_A, i.uv) * _Tint; half4 big = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, i.pw.xz * .31), mid = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, i.pw.xz * 1.7); half worn = SAMPLE_TEXTURE2D(_NomiDirt, sampler_NomiNoise, i.pw.xz * .37).a * .55 + mid.a * .2 + big.r * .35; a.a *= lerp(1, smoothstep(_Grain * .62, _Grain * .62 + .22, worn), saturate(_Grain * 4));
        NomiSurf s; s.albedo = a.rgb * lerp(1, .6, _NomiWet.x); s.metal = 0; s.smooth = lerp(_Smooth, .75, _NomiWet.x); s.n = NomiNormal(SAMPLE_TEXTURE2D(_N, sampler_A, i.uv), 1, normalize(i.n), i.t); s.ao = 1; s.trans = 0; s.coat = 0; s.emit = 0; return half4(NomiLight(s, i.pw, normalize(GetCameraPositionWS() - i.pw), i.cs), a.a);
    }
    V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); o.pw = Move(TransformObjectToWorld(i.p.xyz), i); o.n = TransformObjectToWorldNormal(i.n); o.t = float4(TransformObjectToWorldDir(i.t.xyz), i.t.w * GetOddNegativeScale()); o.uv = i.uv; o.u2 = i.u2; o.u3 = i.u3; o.cs = TransformWorldToHClip(o.pw); return o; }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+60" }
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" } Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha Offset -1,-1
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
