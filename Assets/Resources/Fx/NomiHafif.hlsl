// NOMI City on phones: one sun and the light of the sky per vertex, fog per pixel. The game already scales every light to the screen.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float4 _NomiWet, _NomiSunCol, _NomiSunDir, _NomiAmbUp, _NomiAmbSide, _NomiAmbDown, _NomiFogCol, _NomiFogPar, _NomiYag;
struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 u2 : TEXCOORD1; float2 u3 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct V { float4 cs : SV_POSITION; float3 pw : TEXCOORD0; float2 uv : TEXCOORD1; half3 lit : TEXCOORD2; half3 n : TEXCOORD3; nointerpolation float4 u : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };
half3 Amb(half3 n) { return n.y > 0 ? lerp(_NomiAmbSide.rgb, _NomiAmbUp.rgb, n.y) : lerp(_NomiAmbSide.rgb, _NomiAmbDown.rgb, -n.y); }
V Vert(A i)
{
    V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); o.pw = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.pw); o.uv = i.uv; o.u = float4(i.u2, i.u3);
    o.n = TransformObjectToWorldNormal(i.n); o.lit = _NomiSunCol.rgb * saturate(dot(o.n, _NomiSunDir.xyz)) + Amb(o.n) * .85; return o;
}
half3 Out(half3 c, float3 pw) { float q = distance(GetCameraPositionWS(), pw) * _NomiFogPar.x; half f = 1 - exp(-q * q * 1.25); c = lerp(c, _NomiFogCol.rgb, f); return c * (1 + c * .11) / (1 + c * .55); }
half3 Snow(half3 c, half3 n) { return lerp(c, half3(.80, .83, .88), saturate(n.y * 2 - .9) * _NomiYag.z * .85); }
