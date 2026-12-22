Shader "NOMI/Arac"
{
    Properties
    {
        _BaseColor("Boya", Color) = (.7,.02,.03,1)
        _Glow("Lamba", Float) = 1
    }
    HLSLINCLUDE
    #include "NomiOrtak.hlsl"
    CBUFFER_START(UnityPerMaterial)
    float4 _BaseColor; float _Glow;
    CBUFFER_END
    struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; half4 m : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_POSITION; float3 pw : TEXCOORD0; float3 n : TEXCOORD1; half4 c : TEXCOORD2; half4 m : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
    void Clip(V i) {}
    V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); o.pw = TransformObjectToWorld(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n); half3 s = i.c.rgb; s = s * (s * (s * 0.305306011 + 0.682171111) + 0.012522878); o.c = half4(s * lerp(half3(1, 1, 1), _BaseColor.rgb, i.c.a), i.c.a); o.m = i.m; o.cs = TransformWorldToHClip(o.pw); return o; }
    half4 Shade(V i, bool front)
    {
        float3 v = normalize(GetCameraPositionWS() - i.pw); NomiSurf s; s.n = normalize(i.n); half dust = SAMPLE_TEXTURE2D(_NomiDirt, sampler_NomiNoise, i.pw.xz * .4 + i.pw.y * .7).b * saturate(.9 - i.pw.y) * .35; half paint = i.c.a;
        half fl = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, i.pw.xz * 9 + i.pw.y * 7).a; s.albedo = lerp(i.c.rgb * (1 + (fl - .5) * .25 * paint), half3(.20, .17, .14), dust * (.4 + .6 * paint)); s.metal = max(i.m.x, paint * .45); s.smooth = lerp(max(i.m.y, paint * .62), .2, dust); s.ao = i.m.w; s.trans = 0; s.coat = paint * i.m.w * (1 - dust); s.emit = i.c.rgb * i.m.z * _Glow * lerp(.6, 6, _NomiWet.z);
        return half4(NomiLight(s, i.pw, v, i.cs), 1);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" } Cull Back ZWrite On 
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
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } Cull Back ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma vertex VS
            #pragma fragment FS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            V VS(A i) { V o = Vert(i);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - o.pw);
            #else
                float3 l = _LightDirection;
            #endif
                o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.pw, o.n, l))); return o; }
            half4 FS(V i) : SV_Target { Clip(i); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } Cull Back ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #pragma vertex Vert
            #pragma fragment FD
            half4 FD(V i) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); Clip(i);
            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
            #endif
                return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #pragma vertex Vert
            #pragma fragment FN
            half4 FN(V i, bool front : SV_IsFrontFace) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); Clip(i);
            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
            #endif
                return half4(normalize(i.n) * (front ? 1 : -1), 0); }
            ENDHLSL
        }
    }
}
