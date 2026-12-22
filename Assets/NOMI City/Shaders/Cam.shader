Shader "NOMI/Cam"
{
    Properties
    {
        _Tint("Cam tonu", Color) = (0.62,0.78,0.80,1)
        _Refl("Kaplama yansimasi", Range(0,1)) = 0.22
        _Lit("Gece yanan pencere orani", Range(0,1)) = 0.45
        _Oda("Dukkan icleri", 2D) = "grey" {}
        _OdaD("Dukkan derinligi", 2D) = "white" {}
    }
    HLSLINCLUDE
    #include "NomiOrtak.hlsl"
    CBUFFER_START(UnityPerMaterial)
    float4 _Tint; float _Refl, _Lit;
    CBUFFER_END
    struct A { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; float2 u2 : TEXCOORD1; float2 u3 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_POSITION; float3 pw : TEXCOORD0; float3 n : TEXCOORD1; float4 t : TEXCOORD2; float2 uv : TEXCOORD3; nointerpolation float2 u2 : TEXCOORD4; nointerpolation float2 u3 : TEXCOORD5; UNITY_VERTEX_INPUT_INSTANCE_ID };
    float3 Move(float3 p, A i) { return p; }
    void Clip(V i) {}
    float Box2(float2 p, float2 c, float2 h) { float2 q = abs(p - c) - h; return step(max(q.x, q.y), 0); }
    // things on the shelves: a few calm colours, no rainbow
    half3 Goods(float2 k) { float a = Hash1(k + .7), b = Hash1(k + 9.3), c = Hash1(k + 17.1); half3 h = a < .16 ? half3(.42, .07, .05) : a < .30 ? half3(.05, .12, .26) : a < .42 ? half3(.09, .20, .11) : a < .72 ? half3(.60, .56, .48) : a < .88 ? half3(.46, .29, .10) : half3(.05, .05, .06); return lerp(h, half3(.46, .43, .38), b * .35) * (.45 + .6 * c); }
    TEXTURE2D(_Oda); SAMPLER(sampler_Oda); TEXTURE2D(_OdaD); SAMPLER(sampler_OdaD);
    // shops and lobbies: a rendered picture of the room as seen through the window (camera 5 m in front, 1.7 m high) with its depth. The view ray is
    // walked through that depth, so shelves, counters and lamps move against each other like the real thing.
    half3 Shop(V i, float3 v, float3 n, float4 vis)
    {
        float id = floor(i.u3.y * 16), lob = step(12.5, id); float3 W = lerp(float3(4.6, 3.7, 6.2), float3(6.3, 6.4, 9.0), lob); float2 org = float2(fmod(id, 4), floor(id / 4)) * .25;
        float3 T = normalize(float3(-n.z, 1e-4, n.x)); T = dot(T, ddx(i.pw)) * ddx(i.uv.x) + dot(T, ddy(i.pw)) * ddy(i.uv.x) < 0 ? -T : T; float2 sc = W.xy / max(i.u2, .5);
        float3 d = float3(dot(-v, T) * sc.x, -v.y * sc.y, max(dot(v, n), .05)), p = float3(saturate(i.uv) * W.xy, 0); float3 t3 = (float3(d.x > 0 ? W.x : 0, d.y > 0 ? W.y : 0, W.z) - p) / (abs(d) < 1e-4 ? 1e-4 : d); float tm = min(t3.x, min(t3.y, t3.z));
        float2 cen = float2(W.x * .5, 1.7), uv = p.xy / W.xy; float t = 0, gap = 1, st = tm / 30, jit = .3;
        int k = 0; [loop] for (; k < 32; k++) { float tt = min(tm, st * (k + jit)); float3 h = p + d * tt; float s = 5.0 / (5.0 + h.z); uv = saturate((cen + (h.xy - cen) * s) / W.xy); float z = SAMPLE_TEXTURE2D_LOD(_OdaD, sampler_OdaD, org + clamp(uv, .002, .998) * .25, 0).r * W.z; gap = z - h.z; if (gap <= .01) break; }
        if (gap <= .01) { float lo = max(0, st * (k - 1 + jit)), hi = min(tm, st * (k + jit)); for (int b = 0; b < 6; b++) { float m = (lo + hi) * .5; float3 h = p + d * m; uv = saturate((cen + (h.xy - cen) * (5.0 / (5.0 + h.z))) / W.xy); if (SAMPLE_TEXTURE2D_LOD(_OdaD, sampler_OdaD, org + clamp(uv, .002, .998) * .25, 0).r * W.z - h.z <= .01) hi = m; else lo = m; }
            // behind a table or a plant nothing was drawn: carry the wall on instead of smearing the leaves
            float3 q = p + d * hi; uv = saturate((cen + (q.xy - cen) * (5.0 / (5.0 + q.z))) / W.xy); if (q.z - SAMPLE_TEXTURE2D_LOD(_OdaD, sampler_OdaD, org + clamp(uv, .002, .998) * .25, 0).r * W.z > .16) { q = p + d * max(0, lo - st * .12); uv = saturate((cen + (q.xy - cen) * (5.0 / (5.0 + q.z))) / W.xy); } }
        half3 c = SAMPLE_TEXTURE2D_GRAD(_Oda, sampler_Oda, org + clamp(uv, .003, .997) * .25, ddx(i.uv) * .25, ddy(i.uv) * .25).rgb;
        half3 glow = c + max(0, c - .72) * 6; return glow * lerp(2.4, .80, _NomiWet.z) * (.12 + .88 * _NomiYag.w) + c * NomiAmbient(n) * vis.w * .5;
    }
    // a furnished room behind the pane: the view ray is met with the walls, no geometry needed
    half3 Room(V i, float3 v, float3 n, float4 vis)
    {
        float2 cell = floor(i.uv), f = frac(i.uv); float2 sz = max(i.u2, .5); float kind = i.u3.x, sd = i.u3.y; float2 id = cell + floor(sd * 917.0); float r1 = Hash1(id + 3.1), r2 = Hash1(id + 11.7), r3 = Hash1(id + 23.3), r4 = Hash1(id + 5.9);
        float3 T = normalize(float3(-n.z, 1e-4, n.x)); T = dot(T, ddx(i.pw)) * ddx(i.uv.x) + dot(T, ddy(i.pw)) * ddy(i.uv.x) < 0 ? -T : T;
        float3 d = float3(dot(-v, T), -v.y, max(dot(v, n), .02)); float3 p = float3(f * sz, 0); float D = kind < .5 ? 5.5 + 3 * r1 : kind < 1.5 ? 3.8 + 1.5 * r1 : 7.5; float3 B = float3(sz, D);
        float3 t3 = (float3(d.x > 0 ? B.x : 0, d.y > 0 ? B.y : 0, D) - p) / (abs(d) < 1e-4 ? 1e-4 : d); float t = min(t3.x, min(t3.y, t3.z)); float3 h = p + d * t; float bright = _NomiWet.z;
        half lit = step(1 - _Lit * (kind > 1.5 ? 2.2 : 1) * (kind > .5 && kind < 1.5 ? .8 : 1), r2) * saturate(bright * 1.6 - r3 * .5); if (kind > 1.5) lit = max(lit, .55); if (kind < .5) lit = max(lit, step(.45, r2) * .30);
        lit *= (.5 + .95 * r4) * _NomiYag.w; half3 warm = kind < .5 ? (r3 < .55 ? half3(1, .78, .52) : r3 < .85 ? half3(1, .91, .78) : half3(.86, .95, 1)) : kind < 1.5 ? lerp(half3(1, .66, .34), half3(1, .84, .60), r3) : half3(1, .82, .60);
        half3 wallC = kind < .5 ? lerp(half3(.62, .62, .60), half3(.72, .68, .60), r4) : lerp(half3(.70, .60, .48), lerp(half3(.45, .55, .52), half3(.68, .42, .34), r1), r4 * .7); half3 c; half lamp = 0;
        if (t == t3.z) { c = wallC; float2 q = h.xy; c *= 1 - .75 * Box2(q, float2(B.x * (.25 + .5 * r3), 1.02), float2(.45, 1.02)); if (kind > .5) c = lerp(c, half3(.25 + .5 * r1, .30 + .3 * r2, .35 + .3 * r4), Box2(q, float2(B.x * (.75 - .5 * r3), 1.75), float2(.45, .32))); if (kind > 1.5) { float sh = step(.12, frac(q.y / .45)); float2 k = floor(float2(q.x / .13, q.y / .45)) + floor(sd * 77); sh *= step(frac(q.y / .45), .45 + .5 * Hash1(k + 3)); c = q.y > 2.3 ? wallC : lerp(half3(.12, .09, .07), Goods(k), sh * step(.14, frac(q.x / .13))); } }
        else if (t == t3.y) { if (d.y > 0) { c = half3(.78, .78, .76); float2 q = float2(frac(h.x / (B.x / 2)), frac(h.z / 2.4)); lamp = kind < .5 ? Box2(q, .5, float2(.16, .34)) : kind > 1.5 ? smoothstep(.16, .10, length((q - .5) * float2(B.x / 2, 2.4) * .6)) : smoothstep(.35, .2, length(h.xz - B.xz * .5)); } else { c = kind < .5 ? half3(.24, .26, .29) : lerp(half3(.33, .21, .13), half3(.42, .33, .24), r1); c *= .8 + .2 * step(.03, frac(h.x / .22)); } }
        else { c = wallC * .92; if (kind > 1.5) { float2 k = floor(float2(h.z / .18, h.y / .5)); c = lerp(half3(.2, .15, .1), Goods(k + 41), step(.1, frac(h.y / .5)) * step(h.y, 2.4)); } }
        // furniture as cut-outs on two planes inside the room
        for (int k = 0; k < 2; k++) { float z = kind > 1.5 ? 1.3 + 1.9 * k : 1.0 + 1.7 * k; float tz = z / d.z; if (tz < t) { float3 q = p + d * tz; float x = q.x + r1 * 3 + k * 1.7; float a = 0; half3 fc = 0;
            if (kind < .5) { float u = frac(x / 1.9) * 1.9; a = max(Box2(float2(u, q.y), float2(.95, .74), float2(.75, .03)), max(Box2(float2(u, q.y), float2(.3, .36), float2(.04, .36)), Box2(float2(u, q.y), float2(.95, 1.08), float2(.29, .18)))); fc = q.y > .85 ? half3(.03, .035, .045) : half3(.42, .34, .26); float ch = Box2(float2(u, q.y), float2(1.35, .72), float2(.23, .34)); fc = ch > a ? half3(.07, .07, .08) : fc; a = max(a, ch); }
            else if (kind < 1.5) { float so = Box2(q.xy, float2(B.x * (.3 + .4 * r2), .42), float2(.85, .40)); float la = Box2(q.xy, float2(B.x * (.15 + .7 * r4), .75), float2(.025, .75)); float sh = Box2(q.xy, float2(B.x * (.15 + .7 * r4), 1.55), float2(.17, .14)); a = k == 0 ? so * step(.35, r3) : max(la, sh); fc = k == 0 ? half3(.2 + .5 * r1, .2 + .3 * r2, .2 + .3 * r4) : sh > 0 ? half3(.9, .8, .6) : half3(.1, .1, .1); lamp = max(lamp, k == 1 ? sh * .8 : 0); }
            else if (kind < 2.5) { float2 kc = floor(float2(x / .42, q.y / .36)); a = step(q.y, k == 0 ? .75 : 1.5) * step(.12, frac(x / .42)) * step(.08, frac(q.y / .36)) * step(.2, Hash1(kc + sd * 31)); a *= step(frac(q.y / .36), .4 + .55 * Hash1(kc + 5)); fc = Goods(kc + 1); }
            else { a = k == 1 ? Box2(float2(q.x, q.y), float2(B.x * .5, .55), float2(1.5, .55)) : 0; fc = half3(.35, .24, .16); }
            if (a > .5) { t = tz; h = q; c = fc; } } }
        half fall = exp(-h.z * .42); half3 e = (NomiAmbient(n) * vis.w * 1.1 + _NomiSunCol.rgb * .05 * saturate(_NomiSunDir.y)) * fall * .55 + warm * lit * (.55 + .45 * saturate(h.y / B.y)) * 1.15; half3 o = c * e + warm * lamp * lit * 3.2;
        // blinds and curtains right behind the pane
        float x01 = f.x, y01 = f.y; half day = .35 + .65 * vis.w; half3 back = warm * lit * .42;
        if (kind < .5 && r4 > .45) { float bot = 1 - (r4 - .45) * 1.5; if (y01 > bot) { half s = .55 + .45 * step(.25, frac(f.y * sz.y / .07)); o = lerp(o, half3(.66, .66, .62) * s * (NomiAmbient(n) * day * .8 + back), .88); } }
        if (kind > .5 && kind < 1.5) { float wd = .12 + .30 * r3; float e2 = min(x01, 1 - x01); if (r1 > .82) wd = .52; if (e2 < wd) { half fo = .70 + .30 * sin(x01 * sz.x * 34 + sin(y01 * 5) * .4); half3 cu = lerp(half3(.80, .76, .68), half3(.35 + .45 * r2, .36 + .25 * r4, .38 + .2 * r1), step(.6, r4)); o = lerp(o, cu * fo * (NomiAmbient(n) * day * .8 + back), .93); } }
        return o;
    }
    half4 Shade(V i, bool front)
    {
        float3 v = normalize(GetCameraPositionWS() - i.pw), n = normalize(i.n); float4 vis = NomiVis(i.pw, n); half nv = saturate(dot(n, v));
        // panes are never perfectly flat: every pane leans a little, long waves bend the picture
        float2 g = float2(dot(i.pw.xz, float2(n.z, -n.x)), i.pw.y); float2 pn = floor(i.uv * float2(2, 1)); float2 tilt = (Hash2(pn + i.u3.y * 53) - .5) * .010 + (SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, g * .05).rb - .5) * .012; float3 nr = normalize(n + float3(n.z, 0, -n.x) * tilt.x + float3(0, 1, 0) * tilt.y);
        half fr = _Refl + (1 - _Refl) * pow(1 - nv, 5); half3 room = (i.u3.x > 1.5 ? Shop(i, v, n, vis) : Room(i, v, n, vis)) * (i.u3.x > 1.5 ? half3(.93, .97, .96) : _Tint.rgb * _Tint.rgb); half dirt = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, g * .23).r; half3 r = NomiReflection(i.pw, nr, v, .03, vis.w) * lerp(1, _Tint.rgb, .35);
        half3 h = normalize(v + _NomiSunDir.xyz); half sh = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.pw)); half3 c = lerp(room, r, fr) + _NomiSunCol.rgb * sh * (pow(saturate(dot(nr, h)), 1400) * 9 * fr + dirt * .010 * saturate(dot(n, _NomiSunDir.xyz)));
        return half4(clamp(c, 0, 80), 1);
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
