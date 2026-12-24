// The surfaces of the old cities (Los Angeles, Ortakoy) on real computers: real photo textures laid over the painted ones in world space,
// recessed windows with glass that mirrors the sky, snow that lies in patches and on top of things, wet ground and leaves that let light through.
// Same material block as URP/Lit, so its shadow and depth passes can be used as they are.
// _ClearCoatMask = strength of the photo texture, _DetailNormalMapScale = its tiles per metre, _Parallax = how much snow stays here,
// _ClearCoatSmoothness = kind: 0 plain, 1 facade (alpha of the base map = glass), 2 road with lanes, 3 leaves.
Shader "ViceCity/Yuzey"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Float) = 0.4
        _Smoothness("Smoothness", Float) = 0.2
        _Metallic("Metallic", Float) = 0
        _BumpScale("Bump", Float) = 0
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _Parallax("Snow", Float) = 0
        _OcclusionStrength("Strength", Float) = 1
        [HDR] _EmissionColor("Emission", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "black" {}
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _DetailAlbedoMapScale("Scale", Float) = 1
        _DetailAlbedoMap("Photo", 2D) = "linearGrey" {}
        _DetailNormalMapScale("Tiles per metre", Float) = 0.4
        [Normal] _DetailNormalMap("Photo normal", 2D) = "bump" {}
        _ClearCoatMask("Photo strength", Float) = 0
        _ClearCoatSmoothness("Kind", Float) = 0
        [HideInInspector] _Surface("__surface", Float) = 0
        [HideInInspector] _Cull("__cull", Float) = 2
        [HideInInspector] _AlphaClip("__clip", Float) = 0
        [HideInInspector] _SrcBlend("__src", Float) = 1
        [HideInInspector] _DstBlend("__dst", Float) = 0
        [HideInInspector] _ZWrite("__zw", Float) = 1
        [HideInInspector] _AlphaToMask("__a2m", Float) = 0
        [HideInInspector] _AddPrecomputedVelocity("_AddPrecomputedVelocity", Float) = 0
        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _Color("Base Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_VcNoise); SAMPLER(sampler_VcNoise); TEXTURE2D(_VcSnowN); ;
            float4 _VcSnow;      // rgb colour of the snow, a how much lies
            float4 _VcWet;       // x wetness
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V
            {
                float4 pos : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; half4 fog : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO
            };
            V Vert(A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.fog.x = ComputeFogFactor(o.pos.z);
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                o.fog.yzw = VertexLighting(o.ws, o.n);
                #endif
                return o;
            }
            half4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 P = i.ws, G = normalize(i.n), N = G, view = GetWorldSpaceNormalizeViewDir(P); float kind = _ClearCoatSmoothness;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv); half3 alb = tex.rgb * _BaseColor.rgb; half smooth = _Smoothness, metal = _Metallic, occ = 1, glass = 0;
                bool leaf = kind > 2.5, road = kind > 1.5 && kind < 2.5;
                #ifdef _ALPHATEST_ON
                clip(tex.a - _Cutoff);
                #endif
                float dist = distance(GetCameraPositionWS(), P);
                // the window glass and its frame
                [branch] if (_BumpScale > 0.001)
                {
                    float3 dp1 = ddx(P), dp2 = ddy(P); float2 du1 = ddx(i.uv), du2 = ddy(i.uv); float3 q2 = cross(dp2, G), q1 = cross(G, dp1), T = q2 * du1.x + q1 * du2.x, B = q2 * du1.y + q1 * du2.y; float inv = rsqrt(max(max(dot(T, T), dot(B, B)), 1e-20));
                    half3 b = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale); float3 w = T * (inv * b.x) + B * (inv * b.y) + G * b.z; N = normalize(w); occ *= saturate(0.35 + 0.65 * b.z * b.z);
                }
                if (kind > 0.5 && kind < 1.5) glass = tex.a;
                // the photo texture, laid on from the side the surface faces
                float3 a = abs(G); bool flat = a.y > max(a.x, a.z) * 0.9; float2 wp = flat ? P.xz : (a.x > a.z ? float2(P.z, P.y) : float2(P.x, P.y));
                float3 tx = flat ? float3(1, 0, 0) : (a.x > a.z ? float3(0, 0, 1) : float3(1, 0, 0)), ty = flat ? float3(0, 0, 1) : float3(0, 1, 0);
                half4 big = SAMPLE_TEXTURE2D(_VcNoise, sampler_VcNoise, wp * 0.021), mid = SAMPLE_TEXTURE2D(_VcNoise, sampler_VcNoise, wp * 0.137 + 0.37);
                [branch] if (_ClearCoatMask > 0.001 && !leaf)
                {
                    float2 du = wp * _DetailNormalMapScale; half k = _ClearCoatMask * (1 - glass); half3 d = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, du).rgb, m = SAMPLE_TEXTURE2D_LOD(_DetailAlbedoMap, sampler_DetailAlbedoMap, du, 9).rgb;
                    // the same picture again, turned and larger, so that its repeats do not show from afar
                    half3 d2 = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, float2(du.y, -du.x) * 0.23 + 0.4).rgb; half3 r = d / max(m, 0.02), r2 = d2 / max(m, 0.02);
                    alb *= lerp(half3(1, 1, 1), r, k) * lerp(1, dot(r2, half3(0.3, 0.5, 0.2)), k * 0.5);
                    half3 dn = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailAlbedoMap, du), k * 1.35); N = normalize(N + tx * dn.x + ty * dn.y);
                }
                // weather and time: large soft stains, darker towards the foot of a wall
                if (!leaf) { alb *= lerp(1, 0.80 + 0.40 * big.r, 0.75 * (1 - glass)); smooth = saturate(smooth + (mid.g - 0.5) * 0.12 * (1 - glass)); }
                // glass: dark, smooth, a little uneven from pane to pane
                if (glass > 0.01) { smooth = lerp(smooth, 0.94, glass); metal = lerp(metal, 0.55, glass); alb = lerp(alb, alb * 0.55 + half3(0.10, 0.12, 0.14), glass * 0.8); occ = lerp(occ, 1, glass); N = normalize(N + (tx * (mid.r - 0.5) + ty * (mid.b - 0.5)) * 0.035 * glass); }
                // wet ground: darker, and puddles where it is lowest
                half up = saturate(G.y), wet = _VcWet.x * up; if (wet > 0.01 && !leaf) { half pud = smoothstep(0.52, 0.68, mid.r * 0.6 + big.g * 0.4) * wet; alb *= lerp(1, 0.62, wet); smooth = max(smooth, lerp(0.62 * wet, 0.96, pud)); N = normalize(lerp(N, float3(0, 1, 0), pud * 0.92)); }
                // snow: lies on what faces the sky, in patches; trodden and driven away where people and cars pass
                half sn = 0; [branch] if (_VcSnow.a * _Parallax > 0.01)
                {
                    half hold = _VcSnow.a * _Parallax, h = mid.r * 0.55 + big.b * 0.45 + (SAMPLE_TEXTURE2D(_VcNoise, sampler_VcNoise, wp * 0.71).r - 0.5) * 0.30; if (road) { float u = frac(i.uv.x); float tr = min(min(abs(u - 0.135), abs(u - 0.345)), min(abs(u - 0.655), abs(u - 0.865))); hold -= 0.34 * (1 - smoothstep(0.02, 0.075, tr)); }
                    float lie = leaf ? saturate(G.y * 0.9 + 0.42) : smoothstep(0.30, 0.72, G.y + (N.y - G.y) * 0.6); half edge = leaf ? 0.22 : 0.13; sn = smoothstep(1 - hold - edge, 1 - hold + edge, h) * lie;
                    if (leaf) sn = saturate(sn * (0.55 + tex.g * 1.6));
                    if (sn > 0.005)
                    {
                        half3 s1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_VcSnowN, sampler_VcNoise, wp * 0.33), 0.55); half3 lay = normalize(G + tx * s1.x + ty * s1.y); half dirt = saturate((1 - hold) * 1.15 - 0.1) * (0.55 + 0.45 * mid.g);
                        half3 col = _VcSnow.rgb * lerp(1, half3(0.66, 0.65, 0.64), dirt) * (0.90 + 0.16 * big.g); alb = lerp(alb, col, sn); N = normalize(lerp(N, lay, leaf ? sn * 0.3 : sn)); metal *= 1 - sn; glass *= 1 - sn;
                        half spark = SAMPLE_TEXTURE2D(_VcNoise, sampler_VcNoise, wp * 9.7 + view.xz * 0.7).r; smooth = lerp(smooth, 0.30 + 0.45 * smoothstep(0.90, 0.97, spark) * saturate(1 - dist * 0.05), sn);
                    }
                    // melted snow keeps the open patches of the ground damp
                    if (!leaf) { half damp = up * (1 - sn) * saturate(hold * 1.6); alb *= lerp(1, 0.66, damp); smooth = max(smooth, 0.52 * damp * (0.6 + 0.8 * mid.b)); }
                }
                InputData d0 = (InputData)0; if (leaf && dot(N, view) < -0.3) N = normalize(N + view * 0.6);
                d0.positionWS = P; d0.positionCS = i.pos; d0.normalWS = N; d0.viewDirectionWS = view;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                d0.shadowCoord = TransformWorldToShadowCoord(P);
                #endif
                d0.fogCoord = InitializeInputDataFog(float4(P, 1), i.fog.x); d0.vertexLighting = i.fog.yzw; d0.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos); d0.bakedGI = SampleSH(N); d0.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0; s.albedo = alb; s.alpha = 1; s.metallic = metal; s.smoothness = saturate(smooth); s.occlusion = occ; s.normalTS = half3(0, 0, 1);
                if (kind > 0.5 && kind < 1.5) s.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb * (1 - sn);
                half4 col = UniversalFragmentPBR(d0, s);
                if (leaf) { Light l = GetMainLight(d0.shadowCoord); col.rgb += alb * (1 - sn) * l.color * (l.shadowAttenuation * saturate(dot(-N, l.direction) * 0.6 + 0.4) * pow(saturate(dot(-view, l.direction)), 3) * 0.9 + 0.05); }
                col.rgb = MixFog(col.rgb, d0.fogCoord); col.a = 1; return col;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
    Fallback Off
}
