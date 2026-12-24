Shader "NOMI/Insan"
{
    Properties
    {
        _A("Renk", 2D) = "white" {}
        _N("Normal", 2D) = "bump" {}
        _Ust("Ust boya", Color) = (1,1,1,0)
        _Alt("Alt boya", Color) = (1,1,1,0)
        _Sac("Sac boya", Color) = (1,1,1,0)
    }
    HLSLINCLUDE
    #include "NomiOrtak.hlsl"
    CBUFFER_START(UnityPerMaterial)
    float4 _A_ST, _Ust, _Alt, _Sac;
    CBUFFER_END
    // colour of a vertex: r upper clothes, g lower clothes, b hair, a gloss (.86 skin, 1 eyes)
    struct A { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; float2 u2 : TEXCOORD1; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_POSITION; float3 pw : TEXCOORD0; float3 n : TEXCOORD1; float4 t : TEXCOORD2; float3 uv : TEXCOORD3; half4 c : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };
    TEXTURE2D(_A); SAMPLER(sampler_A); TEXTURE2D(_N); SAMPLER(sampler_N);
    void Clip(V i) { clip(SAMPLE_TEXTURE2D(_A, sampler_A, i.uv.xy).a - .36); }
    half4 Shade(V i, bool front)
    {
        half4 a = SAMPLE_TEXTURE2D(_A, sampler_A, i.uv.xy); clip(a.a - .36); float3 v = normalize(GetCameraPositionWS() - i.pw), n = normalize(i.n); float4 t = float4(normalize(i.t.xyz), i.t.w); n = NomiNormal(SAMPLE_TEXTURE2D(_N, sampler_N, i.uv.xy), .9, n, t); if (!front) n = -n;
        half l = dot(a.rgb, half3(.2126, .7152, .0722)), r = l / max(pow(abs(i.uv.z), 2.2), .004), m = saturate((a.a - .62) * 2.8); half skin = smoothstep(.72, .80, i.c.a) * (1 - smoothstep(.92, .96, i.c.a)), eye = smoothstep(.95, .98, i.c.a);
        half3 c = a.rgb * lerp(half3(1, 1, 1), half3(.56, .50, .465), skin); c = lerp(c, _Ust.rgb * min(r, 2.2), i.c.r * _Ust.a * m); c = lerp(c, _Alt.rgb * min(r, 2.2), i.c.g * _Alt.a * m); c = lerp(c, _Sac.rgb * clamp(r, 0, 2.5), i.c.b * _Sac.a * .85);
        float up = NomiOpen(i.pw + float3(0, .4, 0)); half wet = _NomiWet.x * up; NomiSurf s; s.albedo = c * lerp(1, .74, wet * (1 - skin) * (1 - eye)); s.metal = 0; s.smooth = lerp(lerp(i.c.a, .36, skin), .93, eye); s.smooth = lerp(s.smooth, max(s.smooth, lerp(.36, .55, skin)), wet * .8); s.n = n; s.ao = 1; s.smooth *= lerp(.35, 1, saturate(i.c.b + skin + eye + smoothstep(.2, .4, i.c.a))); s.emit = 0; s.trans = i.c.b * .12; s.coat = 0;
        // light that travels a little through skin: the edge of a shadow on a face is warm, not black
        NomiAoSoft = .75 * saturate(skin + eye + i.c.b * .5); half3 o = NomiLight(s, i.pw, v, i.cs); half w = saturate(dot(n, _NomiSunDir.xyz) * .5 + .5); o += skin * c * _NomiSunCol.rgb * half3(.055, .016, .008) * (w * (1 - w) * 4) * saturate(_NomiSunDir.y * 4);
        o += skin * c * (_NomiAmbSide.rgb + _NomiAmbUp.rgb) * .16; return half4(o, 1);
    }
    V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); o.pw = TransformObjectToWorld(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n); o.t = float4(TransformObjectToWorldDir(i.t.xyz), i.t.w * GetOddNegativeScale()); o.uv = float3(i.uv, i.u2.x); o.c = i.c; o.cs = TransformWorldToHClip(o.pw); return o; }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" } Cull Off ZWrite On 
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
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } Cull Off ZWrite On ColorMask 0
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
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } Cull Off ZWrite On ColorMask R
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
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } Cull Off ZWrite On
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
