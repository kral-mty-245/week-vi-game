Shader "NOMI/HafifCam"
{
    Properties
    {
        _Tint("Cam tonu", Color) = (0.62,0.78,0.80,1)
        _Lit("Gece yanan pencere orani", Range(0,1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" } Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "NomiHafif.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint; float _Lit;
            CBUFFER_END
            half H(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            half4 Frag(V i) : SV_Target
            {
                float2 id = floor(i.uv) + floor(i.u.w * 917.0); half r = H(id + 3.1), s = H(id + 11.7); float3 v = normalize(i.pw - GetCameraPositionWS()); half3 n = normalize(i.n); float3 d = reflect(v, n); half fr = .22 + .6 * pow(1 - abs(dot(n, v)), 4);
                half3 sky = lerp(_NomiFogCol.rgb, _NomiAmbUp.rgb, saturate(d.y * 1.4)) * (d.y < 0 ? .35 : 1); half shop = step(1.5, i.u.z); half2 f = frac(i.uv); half in_ = .10 + .16 * s + .10 * f.y;
                half3 room = _Tint.rgb * in_ * (_NomiAmbSide.rgb * .8 + .02); half on = max(step(r, _Lit) * _NomiWet.z, shop * (.25 + .75 * _NomiWet.z)) * _NomiYag.w; room += lerp(half3(1, .74, .42), half3(.85, .92, 1), step(.7, s)) * on * (.35 + .45 * s) * (.6 + .5 * f.y);
                return half4(Out(lerp(room, sky, fr), i.pw), 1);
            }
            ENDHLSL
        }
    }
}
