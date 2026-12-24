Shader "NOMI/Yuzey"
{
    Properties
    {
        _A("Renk", 2D) = "white" {}
        [Normal] _N("Normal", 2D) = "bump" {}
        _M("Metal Golge Parlaklik", 2D) = "white" {}
        _Tint("Ton", Color) = (1,1,1,1)
        _Tile("1 / metre", Vector) = (0.5,0.5,0,0)
        _NK("Normal gucu", Float) = 1
        _Smooth("Parlaklik carpani", Float) = 1
        _Dirt("Kir", Range(0,1)) = 0.5
        _Streak("Akinti", Range(0,1)) = 0.5
        _Rand("Tekrari kir", Float) = 0
        _A2("Ikinci renk", 2D) = "white" {}
        [Normal] _N2("Ikinci normal", 2D) = "bump" {}
        _M2("Ikinci M", 2D) = "white" {}
        _Mix("Ikinci miktar (0 kapali)", Range(0,1)) = 0
        _Tile2("Ikinci 1 / metre", Vector) = (0.33,0.33,0,0)
        _Tint2("Ikinci ton", Color) = (1,1,1,1)
        _Det("Yakin detay", Range(0,2)) = 0.6
        _Ground("Zemin (islanir)", Float) = 0
        _Coat("Vernik", Range(0,1)) = 0
        [HDR] _Emit("Isik", Color) = (0,0,0,0)
        _EmitDay("Gunduz isigi", Float) = 0.15
        _Sway("Ruzgarda egilme", Float) = 0
        _Pal("Renk yuzeyden", Float) = 0
        _Kiyi("Kiyi kumu", Float) = 0
    }
    HLSLINCLUDE
    #include "NomiOrtak.hlsl"
    CBUFFER_START(UnityPerMaterial)
    float4 _A_ST, _Tint, _Tile, _Emit, _Tile2, _Tint2; float _Streak, _Rand, _Mix, _Det, _NK, _Smooth, _Dirt, _Ground, _Coat, _EmitDay, _Sway, _Pal, _Kiyi;
    CBUFFER_END
    struct A { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; float2 u2 : TEXCOORD1; float2 u3 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_POSITION; float3 pw : TEXCOORD0; float3 n : TEXCOORD1; float4 t : TEXCOORD2; float2 uv : TEXCOORD3; nointerpolation float2 u2 : TEXCOORD4; nointerpolation float2 u3 : TEXCOORD5; UNITY_VERTEX_INPUT_INSTANCE_ID };
    TEXTURE2D(_A); SAMPLER(sampler_A); TEXTURE2D(_N); TEXTURE2D(_M); TEXTURE2D(_A2); TEXTURE2D(_N2); TEXTURE2D(_M2);
    struct Lay { half4 a, m; half3 n; };
    // photographs without a pattern: two copies, each patch of the ground takes its own piece, so the repeat cannot be seen
    Lay Read(TEXTURE2D_PARAM(ta, sa), TEXTURE2D(tn), TEXTURE2D(tm), float2 uv, float k)
    {
        Lay o = (Lay)0; float2 dx = ddx(uv), dy = ddy(uv);
        if (_Rand < .5) { o.a = SAMPLE_TEXTURE2D_GRAD(ta, sa, uv, dx, dy); o.m = SAMPLE_TEXTURE2D_GRAD(tm, sa, uv, dx, dy); o.n = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(tn, sa, uv, dx, dy), k); }
        else {
        float l = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, uv * .043).b * 9.0, i = floor(l), f = l - i; float2 oa = Hash2(float2(i, 3.7)), ob = Hash2(float2(i + 1, 3.7));
        half4 a1 = SAMPLE_TEXTURE2D_GRAD(ta, sa, uv + oa, dx, dy), a2 = SAMPLE_TEXTURE2D_GRAD(ta, sa, uv + ob, dx, dy); half w = smoothstep(.25, .75, f - .25 * dot(a1.rgb - a2.rgb, 1));
        o.a = lerp(a1, a2, w); o.m = lerp(SAMPLE_TEXTURE2D_GRAD(tm, sa, uv + oa, dx, dy), SAMPLE_TEXTURE2D_GRAD(tm, sa, uv + ob, dx, dy), w); o.n = UnpackNormalScale(lerp(SAMPLE_TEXTURE2D_GRAD(tn, sa, uv + oa, dx, dy), SAMPLE_TEXTURE2D_GRAD(tn, sa, uv + ob, dx, dy), w), k); }
        return o;
    }
    float3 Move(float3 p, A i) { if (_Sway > 0) { float4x4 m = GetObjectToWorldMatrix(); p = NomiBend(p, float3(m._m03, m._m13, m._m23), _Sway); } return p; }
    void Clip(V i) {}
    half4 Shade(V i, bool front)
    {
        float2 uv = i.uv * _Tile.xy; float3 v = normalize(GetCameraPositionWS() - i.pw), n0 = normalize(i.n) * (front ? 1 : -1);
        NomiSurf s; float dist = distance(GetCameraPositionWS(), i.pw); Lay q = Read(TEXTURE2D_ARGS(_A, sampler_A), _N, _M, uv, _NK); q.a.rgb *= _Tint.rgb; half mx = _Mix; if (_Pal > .5) { q.a.rgb *= half3(i.u2, i.u3.x); mx = i.u3.y; }
        float2 g = abs(n0.y) > .6 ? i.pw.xz : float2(dot(i.pw.xz, float2(n0.z, -n0.x)), i.pw.y); half4 big = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, g * .021), mid = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, g * .11);
        if (mx > 0) { half b = big.b * .6 + mid.r * .4; half w = smoothstep(-.04, .05, b - (1 - mx) + (q.m.b - .3) * .12); if (w > .01) { Lay e = Read(TEXTURE2D_ARGS(_A2, sampler_A), _N2, _M2, i.uv * _Tile2.xy, _NK); e.a.rgb *= _Tint2.rgb; q.a = lerp(q.a, e.a, w); q.m = lerp(q.m, e.m, w); q.n = lerp(q.n, e.n, w); } }
        half4 a = q.a, m = q.m; half3 c = a.rgb; half rk = 1;
        // dirt from photographs: blotches everywhere, run-off below ledges, splashes at the foot of the wall
        half4 d1 = SAMPLE_TEXTURE2D(_NomiDirt, sampler_NomiNoise, g * .13), d2 = SAMPLE_TEXTURE2D(_NomiDirt, sampler_NomiNoise, g * .047 + .37); half blot = smoothstep(.35, .9, d2.b * .65 + big.r * .5) * _Dirt; c *= lerp(1, half3(.60, .57, .53), blot * .75) * lerp(1, .86 + .22 * mid.b, _Dirt); rk -= blot * .35;
        if (abs(n0.y) < .5) { half4 r1 = SAMPLE_TEXTURE2D(_NomiDirt, sampler_NomiNoise, g * float2(.21, .085)); half run = saturate(r1.r * .9 + r1.g * .7) * smoothstep(.42, .68, big.b * .6 + mid.r * .4) * _Streak; c *= lerp(1, half3(.50, .46, .41), run); half foot = smoothstep(1.5, .0, i.pw.y - mid.r * .9 - d1.b * .4) * _Dirt; c = lerp(c, c * half3(.52, .47, .41), foot); rk -= .3 * max(run, foot); }
        else c *= lerp(1, .80 + .28 * d1.b, _Dirt);
        s.metal = m.r; s.smooth = saturate(m.a * _Smooth * (.80 + .4 * d1.a) * rk); s.ao = m.g; s.trans = 0; s.coat = _Coat; half nk = 1; half near = saturate(1.4 - dist * .07) * _Det; if (near > .01) { half3 dn = UnpackNormalScale(SAMPLE_TEXTURE2D(_NomiDetail, sampler_NomiNoise, i.uv * 1.9), near); q.n = normalize(half3(q.n.xy + dn.xy, q.n.z)); c *= lerp(1, .82 + .36 * SAMPLE_TEXTURE2D(_NomiDirt, sampler_NomiNoise, i.uv * 1.3).a, near * .5); }
        // beach: big dry patches, dark tide line with foam bits, wet mirror near the water
        [branch] if (_Kiyi > 1.5)
        {   // mountains: forest with crowns, bare rock where it is steep
            float2 fp = i.pw.xz + (mid.rb - .5) * 9 + n0.xz * i.pw.y * .4; half4 f1 = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, fp * .017), f2 = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, fp * .017 + float2(.006, .004)), f4 = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, fp * .041 + .3), f5 = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, fp * .041 + .3 + float2(.007, .005)); half4 f3 = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, i.pw.xz * .0027), r1 = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, float2(dot(i.pw.xz, float2(.7, .7)) * .004, i.pw.y * .021)), r2 = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, g * .013);
            half rock = smoothstep(.36, .50, (1 - n0.y) + (f3.b - .5) * .55 + (f1.r - .5) * .35), crown = saturate(f1.g * .45 + f4.g * .45 + (f1.a - .5) * .5); half3 wood = lerp(half3(.012, .024, .008), half3(.060, .082, .022), saturate(crown * 1.15 - .1)) * lerp(half3(.72, .82, .80), half3(1.35, 1.18, .82), f3.r), st = lerp(half3(.085, .076, .062), half3(.235, .205, .165), saturate(r1.r * .75 + r2.a * .5 - .12)) * lerp(.55, 1.15, r2.r);
            c = lerp(wood, st, rock); half2 bump = lerp(half2(f1.g - f2.g + (f4.g - f5.g) * .8, f1.a - f2.a) * 1.3, half2(r1.r - .5, r2.a - .5) * .9, rock); q.n = normalize(half3(q.n.xy * .5 + bump, 1)); s.smooth *= .5; s.ao = lerp(s.ao, .55 + .45 * crown, 1 - rock);
        }
        else if (_Kiyi > .5) { c = lerp(c, dot(c, half3(.3, .55, .15)) * half3(1.10, 1, .84), .38); half h = i.pw.y + (mid.r - .5) * .14 + (big.b - .5) * .22, w1 = smoothstep(-.92, -1.22, h), w2 = smoothstep(-1.28, -1.50, h); c *= lerp(half3(.90, .88, .84), half3(1.08, 1.06, 1.03), big.r); c *= lerp(1, half3(.50, .45, .40), w1 * .8 + w2 * .2); half tide = smoothstep(.10, 0, abs(h + .93)) * smoothstep(.45, .75, mid.g + (d1.b - .5) * .6); c = lerp(c, c * half3(.42, .38, .30), tide * .7); s.smooth = lerp(s.smooth, .55, w1); s.smooth = lerp(s.smooth, .90, w2); q.n.xy *= 1 - .92 * max(w1 * .6, w2); s.ao = lerp(s.ao, 1, w1); }
        // rain: three different grounds next to each other. Dry below awnings and cars, damp (darker, only a little sheen), and real puddles where a mask says so
        half up = saturate(n0.y * 1.6 - .5), wet = _NomiWet.x * lerp(.55, 1, up) * step(-.2, n0.y), pud = 0; float2 ring = 0;
        if (_NomiWet.x > .01) { half open = up > .3 ? NomiOpen(i.pw) : 1; wet *= open * lerp(1, smoothstep(.30, .56, big.r * .45 + mid.g * .55 + (_NomiWet.x - .75) * .5), .72 * up); half pm = big.b * .55 + mid.b * .45 + (.5 - q.m.b) * .05, th = lerp(.765, .645, _NomiWet.y); half on = _Ground * up * open * saturate(_NomiWet.y * 5); pud = smoothstep(th, th + .022, pm) * on; half rim = smoothstep(th - .07, th, pm) * on; wet = max(wet, rim);
            c *= lerp(1, .56, wet * (1 - s.metal)); s.smooth = lerp(s.smooth, saturate(s.smooth * .55 + .30 + .16 * rim), wet); s.smooth = lerp(s.smooth, .96, pud); nk *= 1 - pud * .97; c *= 1 - .45 * pud; s.ao = lerp(s.ao, 1, pud); if (pud > .05 && _NomiYag.x > .02 && dist < 22) ring = NomiRings(i.pw.xz, _NomiYag.x) * saturate(1.4 - dist * .06) * pud * .30; }
        { float3 bt = cross(n0, i.t.xyz) * i.t.w; q.n.xy *= nk; s.n = normalize(q.n.x * i.t.xyz + q.n.y * bt + q.n.z * n0); s.n = normalize(s.n + float3(ring.x, 0, ring.y)); } NomiCover(i.pw, n0, dist, c, s.smooth, s.metal); s.albedo = c; s.emit = _Emit.rgb * lerp(_EmitDay, 1.5, _NomiWet.z) * _NomiYag.w;
        return half4(NomiLight(s, i.pw, v, i.cs), 1);
    }
    V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); o.pw = Move(TransformObjectToWorld(i.p.xyz), i); o.n = TransformObjectToWorldNormal(i.n); o.t = float4(TransformObjectToWorldDir(i.t.xyz), i.t.w * GetOddNegativeScale()); o.uv = i.uv; o.u2 = i.u2; o.u3 = i.u3; o.cs = TransformWorldToHClip(o.pw); return o; }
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
