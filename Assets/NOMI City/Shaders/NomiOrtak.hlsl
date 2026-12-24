#ifndef NOMI_ORTAK
#define NOMI_ORTAK
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// ---- set once by NomiCity.cs for the whole district
TEXTURECUBE(_NomiSky); SAMPLER(sampler_NomiSky); TEXTURECUBE(_NomiCube);   // sky alone, sky with the streets around the camera
TEXTURE3D(_NomiVis); SAMPLER(sampler_NomiVis);
TEXTURE2D(_NomiNoise); SAMPLER(sampler_NomiNoise);
TEXTURE2D(_NomiDirt); TEXTURE2D(_NomiDetail);   // run-off / thin run-off / blotches / grain, fine surface relief
float4 _NomiVisMin, _NomiVisInv;      // world -> 0..1 of the sky visibility volume
float4 _NomiWet;                      // x wetness, y puddles, z night 0..1, w hour
float4 _NomiSunCol, _NomiSunDir;      // colour * intensity, direction to the sun or moon
float4 _NomiAmbUp, _NomiAmbSide, _NomiAmbDown;
float4 _NomiFogCol, _NomiFogPar;      // rgb, density / height falloff / base height / sun glow
float _NomiFrame;

float Hash1(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float2 Hash2(float2 p) { float3 q = frac(p.xyx * float3(.1031, .1030, .0973)); q += dot(q, q.yzx + 33.33); return frac((q.xx + q.yz) * q.zy); }

#include "NomiHava.hlsl"

// xyz = direction the open sky comes from, w = share of the sky that is open
float4 NomiVis(float3 pw, float3 n)
{
    float3 u = (pw + n * 1.2 - _NomiVisMin.xyz) * _NomiVisInv.xyz;
    float4 v = SAMPLE_TEXTURE3D_LOD(_NomiVis, sampler_NomiVis, u, 0); v.xyz = v.xyz * 2 - 1;
    float e = max(max(abs(u.x - .5), abs(u.z - .5)), u.y - .5); return lerp(v, float4(0, 1, 0, 1), saturate((e - .46) * 25) * _NomiVisMin.w + (1 - _NomiVisMin.w));
}
half3 NomiAmbient(float3 n)
{
    half3 up = _NomiAmbUp.rgb, side = _NomiAmbSide.rgb, dn = _NomiAmbDown.rgb;
    return n.y > 0 ? lerp(side, up, n.y) : lerp(side, dn, -n.y);
}
half3 NomiSkyRef(float3 r, half rough) { r.y = abs(r.y) + .001; return SAMPLE_TEXTURECUBE_LOD(_NomiSky, sampler_NomiSky, r, rough * (1.7 - .7 * rough) * 6).rgb; }

#ifdef _NOMI_RT
RaytracingAccelerationStructure _NomiScene;
StructuredBuffer<float4> _NomiRtMat;   // rgb average colour, a = kind: 0 matt, 1 glass, 2+ light (strength)
bool NomiShadowRay(float3 o, float3 d)
{
    RayQuery<RAY_FLAG_ACCEPT_FIRST_HIT_AND_END_SEARCH | RAY_FLAG_FORCE_OPAQUE | RAY_FLAG_SKIP_PROCEDURAL_PRIMITIVES> q; RayDesc r; r.Origin = o; r.Direction = d; r.TMin = .02; r.TMax = 400;
    q.TraceRayInline(_NomiScene, 0, 1, r); q.Proceed(); return q.CommittedStatus() == COMMITTED_TRIANGLE_HIT;
}
/// mirror ray; what it meets is lit with the average colour of that part, its true shape and a real shadow
half3 NomiTrace(float3 pw, float3 nw, float3 d, half3 miss, out float dist)
{
    RayQuery<RAY_FLAG_FORCE_OPAQUE | RAY_FLAG_SKIP_PROCEDURAL_PRIMITIVES> q; RayDesc r; r.Origin = pw + nw * .02; r.Direction = d; r.TMin = .01; r.TMax = 500;
    q.TraceRayInline(_NomiScene, 0, 1, r); q.Proceed(); dist = 500;
    bool hit = q.CommittedStatus() == COMMITTED_TRIANGLE_HIT; float t = hit ? q.CommittedRayT() : 500; float3 h = r.Origin + d * t;
    float3 gn = cross(ddy(h), ddx(h)); float gl = length(gn); gn = gl > 1e-9 ? gn / gl : -d; if (dot(gn, d) > 0) gn = -gn;
    if (!hit) return miss;
    dist = t; float4 m = _NomiRtMat[q.CommittedInstanceID() + q.CommittedGeometryIndex()];
    float4 v = NomiVis(h, gn); half3 amb = NomiAmbient(normalize(gn + v.xyz * .5)) * (v.w * .9 + .1); half3 c;
    if (m.a >= 1.5) c = m.rgb * (m.a - 1.5) * (.05 + .95 * _NomiWet.z);
    else if (m.a > .5) { c = SAMPLE_TEXTURECUBE_LOD(_NomiSky, sampler_NomiSky, float3(1, 1, 1) * reflect(d, gn) + float3(0, .15, 0), 2).rgb * .45 * (.25 + .75 * v.w) + amb * .06; float2 cell = floor(float2(dot(h.xz, float2(gn.z, -gn.x)) / 3.4, h.y / 3.7)); c += step(.62, Hash1(cell + 7)) * _NomiWet.z * half3(1.0, .72, .42) * .8; }
    else { float nl = saturate(dot(gn, _NomiSunDir.xyz)); half s = nl > 0 && !NomiShadowRay(h + gn * .05, _NomiSunDir.xyz) ? 1 : 0; c = m.rgb * (amb + _NomiSunCol.rgb * nl * s); }
    float f = 1 - exp(-t * _NomiFogPar.x * 1.3); return lerp(c, _NomiFogCol.rgb, f);
}
#endif

half3 NomiReflection(float3 pw, float3 n, float3 v, half rough, float vis)
{
    float3 r = reflect(-v, n); half3 sky = r.y < -.05 ? NomiSkyRef(r, rough) * .35 : SAMPLE_TEXTURECUBE_LOD(_NomiCube, sampler_NomiSky, r, rough * (1.7 - .7 * rough) * 6).rgb; sky *= lerp(1, saturate(vis * 1.6 + r.y * .5 + .25), .7);
    #ifdef _NOMI_RT
    if (rough < .42) { float t; half3 c = NomiTrace(pw, n, r, NomiSkyRef(r, rough), t); return lerp(c, sky, smoothstep(.24, .42, rough)); }
    #endif
    return sky;
}

struct NomiSurf { half3 albedo; half metal; half smooth; float3 n; half ao; half3 emit; half trans; half coat; };

static half NomiAoSoft = 0;   // faces: the screen-space shadow in eye sockets and under noses would look like dirt
half3 NomiLight(NomiSurf s, float3 pw, float3 v, float4 posCS)
{
    InputData inputData = (InputData)0; inputData.positionWS = pw; inputData.normalWS = s.n; inputData.viewDirectionWS = v; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(posCS);
    half a = 1; BRDFData b; InitializeBRDFData(s.albedo, s.metal, half3(0, 0, 0), s.smooth, a, b);
    float4 vis = NomiVis(pw, s.n); half ao = s.ao; half dao = 1;
    #ifdef _SCREEN_SPACE_OCCLUSION
    AmbientOcclusionFactor f = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV); ao *= lerp(f.indirectAmbientOcclusion, 1, NomiAoSoft); dao = lerp(f.directAmbientOcclusion, 1, NomiAoSoft);
    #endif
    Light L = GetMainLight(TransformWorldToShadowCoord(pw)); half sh = lerp(L.shadowAttenuation, 1, GetMainLightShadowFade(pw));
    L.shadowAttenuation = 1; half3 c = LightingPhysicallyBased(b, L.color, L.direction, sh * dao, s.n, v);
    if (s.trans > 0) c += s.albedo * L.color * (s.trans * (pow(saturate(dot(-v, L.direction)), 4) * .9 + .28) * sh);
    // sky through the opening of the street + light thrown back by sunny ground and walls
    float3 bn = normalize(s.n + vis.xyz * .55); half3 amb = NomiAmbient(bn) * (pow(saturate(vis.w), .5) * 1.02 + .24);
    half3 bounce = _NomiSunCol.rgb * _NomiSunDir.y * half3(.205, .182, .152) * (.55 + .45 * vis.w) * (.75 - .35 * s.n.y);
    half3 refl = NomiReflection(pw, s.n, v, b.perceptualRoughness, vis.w); half fr = Pow4(1 - saturate(dot(s.n, v)));
    half spao = saturate(ao + .25 * s.smooth); c += EnvironmentBRDF(b, (amb + bounce) * ao, refl * spao, fr);
    if (s.coat > 0) { half cf = (.04 + .96 * Pow4(1 - saturate(dot(s.n, v))) * (1 - saturate(dot(s.n, v)))) * s.coat; half3 cr = NomiReflection(pw, s.n, v, .03, vis.w); c = c * (1 - cf) + cr * cf; }
    #if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount(); half3 lamp = 0;
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light q = GetAdditionalLight(lightIndex, pw, half4(1, 1, 1, 1)); lamp += LightingPhysicallyBased(b, q, s.n, v);
        if (s.trans > 0) lamp += s.albedo * q.color * q.distanceAttenuation * q.shadowAttenuation * s.trans * .3;
    LIGHT_LOOP_END
    c += lamp / (1 + .55 * max(lamp.r, max(lamp.g, lamp.b)));   // snow right under a lamp does not burn out
    #endif
    return clamp(c + s.emit, 0, 80);   // no broken pixel may reach the bloom
}
float3 NomiNormal(half4 t, half k, float3 n, float4 tan) { float3 m = UnpackNormalScale(t, k); float3 bt = cross(n, tan.xyz) * tan.w; return normalize(m.x * tan.xyz + m.y * bt + m.z * n); }
#endif
