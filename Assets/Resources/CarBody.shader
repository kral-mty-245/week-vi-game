// Own vehicle shader: the whole car (paint, rubber, chrome, leather, lamps) is ONE draw call.
// Vertex colour = base colour (sRGB, a = how much of the body paint shows), uv0 = metal, smoothness, emission, baked shade.
Shader "ViceCity/CarBody"
{
    Properties
    {
        _BaseColor ("Paint", Color) = (0.7,0.02,0.03,1)
        _Glow ("Lamp strength", Float) = 1
        _Burnt ("Burnt", Range(0,1)) = 0
        _Dirt ("Dirt", Range(0,1)) = 0
        _Snow ("Snow", Range(0,1)) = 0
        _Scratch ("Scratches", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half _Glow;
        half _Burnt; half _Dirt; half _Snow; half _Scratch;
        CBUFFER_END
    float WearHash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
    float WearNoise(float3 x) { float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(lerp(lerp(WearHash(i), WearHash(i + float3(1,0,0)), f.x), lerp(WearHash(i + float3(0,1,0)), WearHash(i + float3(1,1,0)), f.x), f.y), lerp(lerp(WearHash(i + float3(0,0,1)), WearHash(i + float3(1,0,1)), f.x), lerp(WearHash(i + float3(0,1,1)), WearHash(i + float3(1,1,1)), f.x), f.y), f.z); }
    // 7.7: dirt from below, scratches on the paint, snow on what looks up; returns how much of the paint is covered
    half CarWear(float3 ws, half3 n, half paint, inout half3 alb, inout half metal, inout half smooth)
    {
        if (_Dirt + _Snow + _Scratch < 0.01) return 0; float3 p = TransformWorldToObject(ws); half a = WearNoise(p * 5), b = WearNoise(p * 21);
        half sc = _Scratch * paint * step(abs(WearNoise(p * float3(5, 34, 3)) - 0.5), 0.014) * smoothstep(0.74 - _Scratch * 0.3, 0.8, WearNoise(p * 2.3 + 7)); alb = lerp(alb, half3(0.42, 0.42, 0.44), sc); smooth = lerp(smooth, 0.35, sc);
        half d = saturate(_Dirt * (1.5 - saturate(p.y * 0.75)) * (0.35 + 0.9 * a * (0.6 + 0.6 * b))) * 0.92; alb = lerp(alb, half3(0.075, 0.056, 0.038), d); smooth = lerp(smooth, 0.08, d); metal *= 1 - d;
        half s = smoothstep(0.35, 0.7, n.y + (a - 0.5) * 0.4) * saturate(_Snow * 1.6 - b * 0.5); alb = lerp(alb, half3(0.86, 0.89, 0.93), s); smooth = lerp(smooth, 0.25, s); metal *= 1 - s; return saturate(sc + d + s);
    }
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 c : COLOR; half4 m : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V
            {
                float4 pos : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half4 c : TEXCOORD2; half4 m : TEXCOORD3; half4 fog : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO
            };
            V vert(A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n);
                half3 s = i.c.rgb; s = s * (s * (s * 0.305306011 + 0.682171111) + 0.012522878);   // sRGB to linear
                o.c = half4(s * lerp(half3(1, 1, 1), _BaseColor.rgb, i.c.a), i.c.a); o.m = i.m;
                o.fog.x = ComputeFogFactor(o.pos.z);
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                o.fog.yzw = VertexLighting(o.ws, o.n);
                #endif
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.positionCS = i.pos; d.normalWS = NormalizeNormalPerPixel(i.n); d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                #endif
                d.fogCoord = InitializeInputDataFog(float4(i.ws, 1), i.fog.x);
                d.vertexLighting = i.fog.yzw;
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                d.bakedGI = SampleSH(d.normalWS); d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                half keep = 1 - _Burnt;
                s.albedo = lerp(i.c.rgb, half3(0.018, 0.016, 0.015), _Burnt * 0.96); s.alpha = 1;
                s.metallic = max(i.m.x, i.c.a * 0.35) * keep; s.smoothness = lerp(i.m.y, 0.12, _Burnt); s.occlusion = i.m.w;
                half cover = CarWear(i.ws, d.normalWS, i.c.a, s.albedo, s.metallic, s.smoothness); keep *= 1 - cover;
                s.emission = i.c.rgb * (i.m.z * 5.0 * _Glow * keep); s.normalTS = half3(0, 0, 1);
                half4 col = UniversalFragmentPBR(d, s);
                #if !defined(SHADER_API_GLES3) && !defined(SHADER_API_VULKAN_MOBILE)
                // the lacquer: a sharp sky reflection over the paint, strongest at a flat angle
                half f = Pow4(1 - saturate(dot(d.normalWS, d.viewDirectionWS))) * i.c.a * keep * i.m.w;
                col.rgb += GlossyEnvironmentReflection(reflect(-d.viewDirectionWS, d.normalWS), 0.04, 1.0h) * (f * 0.45 + 0.035 * i.c.a * keep * i.m.w);
                #endif
                col.rgb = MixFog(col.rgb, d.fogCoord); col.a = 1;
                return col;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct A { float4 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 w = TransformObjectToWorld(i.pos.xyz), n = TransformObjectToWorldNormal(i.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - w);
                #else
                float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w, n, l)));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.pos.xyz); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct A { float4 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.pos = TransformObjectToHClip(i.pos.xyz); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target
            {
                float3 n = NormalizeNormalPerPixel(i.n);
                #if defined(_GBUFFER_NORMALS_OCT)
                float2 o = saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5); return half4(PackFloat2To888(o), 0);
                #else
                return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
