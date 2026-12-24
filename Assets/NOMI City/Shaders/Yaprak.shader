Shader "NOMI/Yaprak"
{
    Properties
    {
        _A("Renk", 2D) = "white" {}
        _Tint("Ton", Color) = (1,1,1,1)
        _Cut("Kesme", Float) = 0.42
        _Wind("Ruzgar", Float) = 1
        _Sway("Govde egilmesi", Float) = 0.4
        _Palm("Palmiye", Float) = 0
    }
    HLSLINCLUDE
    #include "NomiOrtak.hlsl"
    CBUFFER_START(UnityPerMaterial)
    float4 _A_ST, _Tint; float _Cut, _Wind, _Sway, _Palm;
    CBUFFER_END
    struct A { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; float2 u2 : TEXCOORD1; float2 u3 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_POSITION; float3 pw : TEXCOORD0; float3 n : TEXCOORD1; float4 t : TEXCOORD2; float2 uv : TEXCOORD3; nointerpolation float2 u2 : TEXCOORD4; nointerpolation float2 u3 : TEXCOORD5; UNITY_VERTEX_INPUT_INSTANCE_ID };
    TEXTURE2D(_A); SAMPLER(sampler_A);
    float3 Move(float3 p, A i)
    {
        float4x4 m = GetObjectToWorldMatrix(); float3 piv = float3(m._m03, m._m13, m._m23), w = float3(_NomiWind.x, 0, _NomiWind.y); float s = NomiGust(piv.xz), t = _NomiWind.w; float3 res;
        if (_Palm > .5)
        {
            // the whole head moves with the trunk; every frond turns away from the wind, those on the windward side are blown over the top
            float H = i.u2.x * length(float3(m._m01, m._m11, m._m21)), u = i.u3.x, id = i.u3.y; float3 cr = piv + float3(0, H, 0), top = NomiBend(cr, piv, _Sway), o = p - cr; float L = max(length(o), 1e-3); float3 d = o / L; float ag = dot(d, w);
            float k = saturate(s * 1.25) * smoothstep(0, .6, u) * (.80 + .20 * sin(t * 2.1 + id * 5.3)); float3 g = normalize(w + float3(0, -.10 - .12 * sin(t * 1.7 + id * 3.1), 0) + d * .42); d = normalize(d * (1 - k) + g * k + float3(0, 1, 0) * (k * (1 - k) * 1.9 * saturate(-ag)));
            float3 sd = float3(-w.z, 0, w.x); float fl = sin(t * 6.3 + id * 7.1 + u * 5) * .5 + sin(t * 10.7 + id * 3.3 - u * 8) * .3; res = top + d * L + (sd * fl * .16 + float3(0, fl * .13, 0)) * u * u * (.12 + s);
        }
        else { float ph = dot(p, float3(1.7, 1.1, 1.5)); float3 b = NomiBend(p, piv, _Sway); float h = saturate((p.y - piv.y) * .35), a = sin(t * 1.5 + p.x * .35 + p.z * .28) * .5 + sin(t * 4.1 + ph) * .25 + sin(t * 9.3 + ph * 2.3) * .16 * s; res = b + (w * (a * .5 + .55 * s) + float3(-w.z, .4, w.x) * a * .35) * h * (.05 + .30 * s) * _Wind; } return res;
    }
    void Clip(V i) { clip(SAMPLE_TEXTURE2D(_A, sampler_A, i.uv).a - _Cut); }
    half4 Shade(V i, bool front)
    {
        half4 a = SAMPLE_TEXTURE2D(_A, sampler_A, i.uv); half w = max(fwidth(a.a), .001); clip(a.a - _Cut); float3 v = normalize(GetCameraPositionWS() - i.pw), n = normalize(i.n); if (dot(n, v) < -.35) n = normalize(n + v * .7);
        half4 big = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, i.pw.xz * .07 + i.pw.y * .03); NomiSurf s; s.albedo = a.rgb * _Tint.rgb * lerp(half3(.72, .85, .70), half3(1.25, 1.12, .9), big.r) * lerp(1, .7, _NomiWet.x); s.metal = 0; s.smooth = .32 + .08 * _NomiWet.x; NomiCover(i.pw, float3(0, .12 + .55 * n.y, 0), 0, s.albedo, s.smooth, s.metal); s.n = n; s.ao = .82; s.trans = .55; s.coat = 0; s.emit = 0;
        return half4(NomiLight(s, i.pw, v, i.cs), 1);
    }
    V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); o.pw = Move(TransformObjectToWorld(i.p.xyz), i); o.n = TransformObjectToWorldNormal(i.n); o.t = float4(TransformObjectToWorldDir(i.t.xyz), i.t.w * GetOddNegativeScale()); o.uv = i.uv; o.u2 = i.u2; o.u3 = i.u3; o.cs = TransformWorldToHClip(o.pw); return o; }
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
