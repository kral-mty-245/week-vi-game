// Light things in the wind: leaves, leaflets, plastic bags, newspapers. They follow the air, tumble, touch the street and rise again.
Shader "NOMI/Ucusan"
{
    SubShader
    {
        Tags { "Queue"="AlphaTest+20" "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off ZWrite On
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma vertex vert
            #pragma fragment frag
            #include "NomiOrtak.hlsl"
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float2 r : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 pw : TEXCOORD1; float3 n : TEXCOORD2; nointerpolation float2 r : TEXCOORD3; };
            float3 Rot(float3 v, float3 k, float a) { float s, c; sincos(a, s, c); return v * c + cross(k, v) * s + k * dot(k, v) * (1 - c); }
            V vert(A v)
            {
                V o = (V)0; o.cs = float4(2, 2, 2, 1); o.uv = v.uv; o.r = v.r; float am = saturate((_NomiWind.z - .38) * 1.7); if (v.r.x > am) return o;
                float3 q = v.p.xyz; float type = v.r.y, t = _NomiWind.w, id = v.r.x * 613; float sf = type < .66 ? .62 + .3 * q.x : type < .86 ? .5 + .25 * q.x : .42; float2 box = 46, cam = GetCameraPositionWS().xz - UNITY_MATRIX_V[2].xz * 14;
                float2 xz = q.xz * box + _NomiAkis.xy * sf + float2(sin(t * .9 + id), cos(t * .7 + id * 1.7)) * 1.1; xz = (frac((xz - cam) / box) - .5) * box + cam; float g = NomiTop(xz); if (g > _NomiFogPar.z + 2.4) return o;
                float hop = abs(sin(t * (.55 + .5 * q.y) + id)); float h = pow(abs(q.y), 2.4) * 8.5 * am * (.5 + .5 * sin(t * .31 + id * 2.3)) + hop * hop * (.25 + 1.1 * q.z) * am + .03; float2 s = type < .66 ? float2(.030, .046) * (.8 + .9 * q.x) : type < .86 ? float2(.075, .105) : type < .95 ? float2(.15, .19) : float2(.19, .27);
                float2 u = v.uv; float curl = type < .66 ? .25 : .45; float3 l = float3(u.x * s.x, 0, u.y * s.y), nn = float3(0, 1, 0); float wob = sin(t * 5.3 + id + u.x * 2.2 + u.y * 1.4); l.y = (u.x * u.x * curl + wob * .22) * s.x * 1.6; nn = normalize(float3(-u.x * curl * 2 - cos(t * 5.3 + id + u.x * 2.2 + u.y * 1.4) * .5, 1, -wob * .3));
                float lift = saturate(h * 1.4 - .05); float3 ax = normalize(float3(sin(id * 3.1), .35, cos(id * 2.3))); float an = t * (1.7 + 2.4 * q.z) + id; l = Rot(l, ax, an * lift + sin(an) * .25); nn = Rot(nn, ax, an * lift + sin(an) * .25);
                float3 pw = float3(xz.x, g + h, xz.y) + l; o.pw = pw; o.n = nn; o.cs = TransformWorldToHClip(pw); return o;
            }
            half4 frag(V i, bool ff : SV_IsFrontFace) : SV_Target
            {
                float2 u = i.uv; float ty = i.r.y, k = Hash1(i.r * 71); half3 a; half tr = .35;
                if (ty < .66) { float w = .62 * sqrt(saturate(1 - u.y * u.y)) * (1 - .25 * u.y); clip(w - abs(u.x) - .06 * frac(u.y * 7)); a = k < .4 ? half3(.36, .19, .035) : k < .75 ? half3(.24, .20, .04) : half3(.10, .17, .035); a *= .75 + .4 * smoothstep(.0, .06, abs(u.x)); }
                else if (ty < .86) { a = half3(.68, .67, .62); half b = step(abs(u.x), .78) * step(.45, frac(u.y * 7)) * step(u.y, .35); a = lerp(a, half3(.15, .15, .16), b * .7); a = u.y > .5 ? (k < .33 ? half3(.55, .06, .05) : k < .66 ? half3(.05, .18, .42) : half3(.70, .42, .05)) : a; }
                else if (ty < .95) { float e = length(u * float2(1, .82)); clip(1.02 - e + .1 * sin(atan2(u.y, u.x) * 5 + k * 9)); clip(.80 - Hash1(i.cs.xy + 3) * step(.0, 1)); a = k < .5 ? half3(.74, .75, .76) : half3(.34, .52, .62); tr = .8; }
                else { a = half3(.56, .54, .48); half ln = step(.4, frac(u.y * 17)) * step(.08, frac(u.x * 2.5 + .5)); half ph = step(abs(u.x - .35), .4) * step(abs(u.y - .3), .22); a = lerp(a, half3(.18, .18, .18), (ln * step(u.y, .72) + step(.78, u.y) * step(abs(u.x), .8)) * .62); a = lerp(a, half3(.25, .25, .26), ph); }
                float3 v = normalize(GetCameraPositionWS() - i.pw); NomiSurf s; s.albedo = a; s.metal = 0; s.smooth = .25; s.n = normalize(i.n) * (ff ? 1 : -1); s.ao = 1; s.emit = 0; s.trans = tr; s.coat = 0; return half4(NomiLight(s, i.pw, v, i.cs), 1);
            }
            ENDHLSL
        }
    }
}
