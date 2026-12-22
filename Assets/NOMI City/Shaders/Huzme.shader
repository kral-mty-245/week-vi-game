// Beam of the light house: only seen at night or in fog, soft at the edges, fades with the distance
Shader "NOMI/Huzme"
{
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend One One
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex vert
            #pragma fragment frag
            #include "NomiOrtak.hlsl"
            struct V { float4 cs : SV_POSITION; float3 pw : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; };
            V vert(float4 p : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0) { V o; o.pw = TransformObjectToWorld(p.xyz); o.n = TransformObjectToWorldNormal(n); o.uv = uv; o.cs = TransformWorldToHClip(o.pw); return o; }
            half4 frag(V i) : SV_Target
            {
                float3 v = normalize(GetCameraPositionWS() - i.pw); half e = pow(abs(dot(normalize(i.n), v)), 2.2), l = pow(saturate(1 - i.uv.y), 1.8), k = (.10 + .9 * _NomiWet.z) * saturate(_NomiFogPar.x * 260 + .10);
                return half4(half3(1.0, .84, .56) * (e * l * k * .85 * saturate(distance(GetCameraPositionWS(), i.pw) * .05)) * _NomiYag.w, 0);
            }
            ENDHLSL
        }
    }
}
