#ifndef NOMI_HAVA
#define NOMI_HAVA
// ---- weather, set every frame by NomiCity.Nature
float4 _NomiYag;      // x rain in the air, y hail, z snow cover, w electricity 0..1
float4 _NomiWind;     // xy direction (world xz), z strength 0..1.3, w running phase
float4 _NomiAkis;     // xy way the air has travelled, z hail on the ground, w dust
float4 _NomiKam;      // xyz speed of the camera, w flood height
TEXTURE2D_FLOAT(_NomiTop); float4 _NomiTopPar, _NomiTopFar;   // picture of the heights around the camera: centre xz, 1 / size, camera height; near, range, valid

/// height of the first thing the rain meets (roof, awning, car, street)
float NomiTop(float2 xz)
{
    float2 u = (xz - _NomiTopPar.xy) * _NomiTopPar.z + .5; if (_NomiTopFar.z < .5 || any(abs(u - .5) > .495)) return _NomiFogPar.z;
    float d = SAMPLE_TEXTURE2D_LOD(_NomiTop, sampler_PointClamp, u, 0).r; return d <= 0 ? _NomiFogPar.z : _NomiTopPar.w - _NomiTopFar.x - (1 - d) * _NomiTopFar.y;
}
/// 1 = the rain reaches this place, 0 = something is above it
float NomiOpen(float3 p) { float2 u = abs((p.xz - _NomiTopPar.xy) * _NomiTopPar.z); float edge = smoothstep(.49, .40, max(u.x, u.y)); return 1 - smoothstep(.25, .7, NomiTop(p.xz) - p.y) * edge; }

float NomiGust(float2 xz) { float g = SAMPLE_TEXTURE2D_LOD(_NomiNoise, sampler_NomiNoise, (xz - _NomiAkis.xy) * .0085, 0).r; return _NomiWind.z * (.66 + .72 * g); }
/// trunks bend with the square of the height and swing back
float3 NomiBend(float3 p, float3 piv, float sway)
{
    float h = max(0, p.y - piv.y); if (h <= 0 || sway <= 0) return p; float s = NomiGust(piv.xz), ph = _NomiWind.w * 1.35 + dot(piv.xz, float2(.37, .23)); float a = h * h / (h + 9) * sway; float2 side = float2(-_NomiWind.y, _NomiWind.x);
    float2 o = _NomiWind.xy * (s * (.26 + .055 * sin(ph) + .03 * sin(ph * 2.7))) * a + side * (sin(ph * .8 + 1.7) * .035 * s * a); float l = dot(o, o); return float3(p.x + o.x, p.y - l / (2 * h + 1), p.z + o.y);
}
/// rings of falling drops on standing water: slope of the surface
float2 NomiRings(float2 xz, float amount)
{
    float2 o = 0; for (int k = 0; k < 3; k++) { float2 q = xz * (3.1 + k * 1.9) + k * 7.7, c = floor(q), f = q - c - .5; float2 h = Hash2(c + k * 31.7); float tt = _Time.y * (1.15 + h.x * .7) + h.y * 9, cy = floor(tt), fr = tt - cy; float2 h2 = Hash2(c + cy * 17.3 + k * 5.1); float on = step(h2.x, amount * .95); float2 d = f - (h2.yx - .5) * .36; float r = length(d), w = sin((r - fr * .40) * 62) * exp(-abs(r - fr * .40) * 26) * (1 - fr) * (1 - fr) * on; o += d / max(r, .02) * w; } return o;
}
/// snow and hail lying on whatever looks up
void NomiCover(float3 pw, float3 n, float dist, inout half3 c, inout half smooth, inout half metal)
{
    if (_NomiYag.z + _NomiAkis.z < .01) return; half up = saturate(n.y * 1.5 - .25), b = SAMPLE_TEXTURE2D(_NomiNoise, sampler_NomiNoise, pw.xz * .09 + pw.y * .05).r; half s = up * smoothstep(1.05 - _NomiYag.z * 1.25, 1.25 - _NomiYag.z * 1.25, b);
    half far = saturate(dist * .32 - .7), st = 0; for (int k = 0; k < 2; k++) { float2 q = mul(float2x2(.8, -.6, .6, .8), pw.xz) * (k ? 47 : 31) + k * 5.3, g = floor(q), j = Hash2(g + k * 17); st = max(st, step(1 - _NomiAkis.z * .20, Hash1(g + 3.3)) * smoothstep(.30, .16, length(q - g - .25 - .5 * j))); } half h = up * _NomiAkis.z * lerp(st, (.10 + .30 * smoothstep(.45, .7, b)) * _NomiAkis.z, far) * smoothstep(.2, .6, b + .15); s = max(s, h); c = lerp(c, half3(.80, .83, .87), s); smooth = lerp(smooth, .32, s); metal *= 1 - s;
}
#endif
