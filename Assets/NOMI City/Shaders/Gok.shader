Shader "NOMI/Gok"
{
    Properties { _Cloud("Bulut", Range(0,1)) = 0.4 _Steps("Adim", Float) = 26
        _NomiNoise("Gurultu", 2D) = "gray" {} _Hacim("Bulut hacmi", 3D) = "" {} _Kir("Kir", 2D) = "black" {} [Normal] _Detay("Detay", 2D) = "bump" {} _Acik("Aciklik", 3D) = "" {} _AcikMin("", Vector) = (0,0,0,0) _AcikBoy("", Vector) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" } Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_NomiNoise); SAMPLER(sampler_NomiNoise); TEXTURE3D(_Hacim); SAMPLER(sampler_Hacim); float4 _NomiTrueSun, _NomiMoon, _NomiSunCol, _NomiFogCol, _NomiWet, _NomiFogPar; float4 _NomiSimsek, _NomiGokOlay, _NomiHortum; float _Cloud, _Steps, _NomiFrame;
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.cs = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            // one scattering through air and haze (Rayleigh + Mie)
            float2 Dens(float h) { return float2(exp(-h / 8000), exp(-h / 1200)); }
            float Exit(float3 o, float3 d, float R) { float b = dot(o, d); return -b + sqrt(max(0, b * b - dot(o, o) + R * R)); }
            float3 Air(float3 d, float3 s)
            {
                const float Rg = 6360000, Rt = 6420000; const float3 bR = float3(5.8, 13.5, 33.1) * 1e-6; float bM = 9e-6 * (1 + _Cloud * 2); float3 o = float3(0, Rg + 60, 0); d.y = max(d.y, .004); d = normalize(d); float bb = (Rg + 60) * d.y, L = sqrt(bb * bb + (Rt - Rg - 60) * (Rt + Rg + 60)) - bb, dt = L / 14; float2 od = 0; float3 r = 0, m = 0;
                [loop] for (int i = 0; i < 14; i++) { float x = (i + .5) / 14; float3 p = o + d * (x * x * L); float w = 2 * x * dt; float h = length(p) - Rg; float2 q = Dens(h) * w; od += q; float ls = Exit(p, s, Rt) / 6; float2 ol = 0; [loop] for (int j = 0; j < 6; j++) ol += Dens(max(0, length(p + s * (j + .5) * ls) - Rg)) * ls; float cosH = dot(normalize(p), s); float shade = smoothstep(-.12, .02, cosH); float3 T = exp(-(bR * (od.x + ol.x) + bM * 1.1 * (od.y + ol.y))) * shade; r += T * q.x; m += T * q.y; }
                float mu = dot(d, s), g = .78; float pr = .0597 * (1 + mu * mu), pm = .1194 * ((1 - g * g) * (1 + mu * mu)) / ((2 + g * g) * pow(max(1e-4, 1 + g * g - 2 * g * mu), 1.5)); return (r * bR * pr + m * bM * pm) * 21;
            }
            float N(float2 p) { return SAMPLE_TEXTURE2D_LOD(_NomiNoise, sampler_NomiNoise, p, 0).r; }
            float2 Vol(float3 p) { return SAMPLE_TEXTURE3D_LOD(_Hacim, sampler_Hacim, p, 0).rg; }
            #define LOW 1450.0
            #define THICK 1150.0
            // weather map (where clouds stand, how tall) -> billows cut from a 3D noise -> edges eaten by a finer one
            float Cl(float3 p, float cov, bool fine)
            {
                float h = saturate((p.y - LOW) / THICK); p.xz += _Time.y * float2(9, 4); float2 q = float2(p.x * .80 - p.z * .60, p.x * .60 + p.z * .80); float w = Vol(float3(q / 23000, .37)).r * .72 + Vol(float3(q.yx / 7900, .81)).g * .28;
                float c = saturate((w - cov - .02) * 3.3); if (c <= 0) return 0; float shape = smoothstep(0, .07, h) * (1 - smoothstep(.18 + .62 * c, .42 + .60 * c, h)); float n = Vol(float3(q.x, p.y * 1.25, q.y) / 3300).r * shape, d = saturate((n - 1 + c) / max(c, .001)) * saturate(c * 1.6);
                if (fine && d > 0) { float e = Vol(float3(q.x, p.y, q.y) / 760).g * .68 + Vol(float3(q.y, p.y, q.x) / 243).g * .32; e = lerp(1 - e, e, saturate(h * 6)); float k = (1 - e) * .52; d = saturate((d - k * (1 - d * .55)) / (1 - k)); } return d;
            }
            float4 Clouds(float3 d, float3 s, float3 sc, float3 amb, float jit)
            {
                if (d.y < .02 || _Cloud < .02) return float4(0, 0, 0, 1); float cov = lerp(.80, .02, saturate(_Cloud)); float t0 = LOW / d.y, t1 = min((LOW + THICK) / d.y, t0 + 11000); int n = (int)(_Steps * .8); float dt = (t1 - t0) / n, T = 1; float3 c = 0; float mu = dot(d, s); float ph = lerp(.55, 2.6, pow(saturate(mu * .5 + .5), 9)) ;
// long steps through clear air; at the first touch one step back and on with short ones: smooth edges without a comb pattern
                float t = t0 + jit * dt, st = dt; bool inside = false; int miss = 0;
                [loop] for (int i = 0; i < 52 && t < t1; i++) { float3 p = d * t; float k = Cl(p, cov, inside); if (!inside) { if (k > .01) { inside = true; miss = 0; t -= dt * .86; st = dt * .14; } } else if (k > .01) { miss = 0; float l = 0; for (int j = 1; j < 4; j++) l += Cl(p + s * j * j * 52, cov, false) * (125 * j); float sun = exp(-l * .0062) * 1.02 + exp(-l * .0011) * .42; float h = saturate((p.y - LOW) / THICK); float3 e = sc * sun * ph * (1 - exp(-k * 9)) + amb * (.62 + .85 * h); float a = 1 - exp(-k * st * .026); c += T * a * e; T *= 1 - a; if (T < .02) break; } else if (++miss > 7) { inside = false; st = dt; } t += st; }
                float far = saturate((t0 - 9000) / 42000); return float4(lerp(c, c * .5, 0), T) + float4(0, 0, 0, (1 - T) * far) - float4(c * far, 0);
            }
            float H(float3 p) { p = frac(p * .3183 + .1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.d), s = _NomiTrueSun.xyz; float night = _NomiWet.z; float3 up = d; up.y = abs(d.y); float3 c = Air(up, s); float3 grey = dot(c, float3(.25, .4, .35)); c = lerp(c, grey * .85, _Cloud * _Cloud * .75);
                c += float3(.0055, .0085, .018) * night * (1 + 2 * exp(-up.y * 5)) + float3(.055, .034, .022) * night * exp(-up.y * 7);
                float3 mp = floor(d * 260); float st = step(.9975, H(mp)) * smoothstep(.55, .1, length(frac(d * 260) - .5)); c += st * night * (.25 + .75 * H(mp + 3)) * saturate(d.y * 5) * .55;
                float ms = dot(d, _NomiMoon.xyz); c += smoothstep(.99988, .99992, ms) * night * float3(1.3, 1.25, 1.1) + pow(saturate(ms), 900) * .06 * night;
                float jit = frac(52.9829189 * frac(dot(i.cs.xy, float2(.06711056, .00583715))) + _NomiFrame * .61803); float3 sc = _NomiSunCol.rgb * lerp(.62, .30, night), amb = Air(normalize(float3(.3, .8 + _Cloud * .001, .2)), s) * 1.9 + float3(.006, .008, .014) * night + float3(.020, .013, .009) * night;
                c *= lerp(1, .50, smoothstep(.80, .97, _Cloud)); float disc = smoothstep(.99994, .99998, dot(d, s)) * 60 * saturate(d.y * 20); float4 q = Clouds(up, night > .6 ? _NomiMoon.xyz : s, sc, amb, jit); c = (c + disc * _NomiSunCol.rgb) * q.a + q.rgb * lerp(1, .55, smoothstep(.80, .97, _Cloud));
                // lightning: a jagged bolt with branches, and the cloud that lights up around it
                if (_NomiSimsek.z > .01) { float az = atan2(d.x, d.z) - _NomiSimsek.x; az -= 6.28318 * round(az / 6.28318); float y = d.y, sd = _NomiSimsek.y, lit = 0; for (int k = 0; k < 3; k++) { float y0 = k ? .10 + .13 * k : 0, w = k ? saturate((y0 + .14 - y) * 9) * step(y, y0 + .12) : 1; float off = (N(float2(y * .45, sd + k * .13)) - .5) * .34 + (N(float2(y * 2.7, sd + k * .37)) - .5) * .05 + (k ? (y0 + .12 - y) * (k == 1 ? 1.1 : -.9) : 0); lit += w * (.00085 / max(abs(az - off), .0004) + .006 / (abs(az - off) + .02)) * (k ? .45 : 1); } c += half3(.72, .82, 1) * _NomiSimsek.z * (lit * step(0, y) * smoothstep(.62, .45, y) * 2.2 + exp(-az * az * 5 - y * 2) * .5 * (.4 + q.a)); }
                // rainbow: 42 degrees around the point opposite the sun, a faint second one outside
                if (_NomiGokOlay.x > .01) { float an = degrees(acos(clamp(dot(d, -s), -1, 1))); float a = (an - 40.2) / 2.3, b = (53.6 - an) / 3.6; float3 ra = saturate(1 - abs(a * 3 - float3(2.55, 1.6, .6)) * .85) * step(abs(a - .5), .7), rb = saturate(1 - abs(b * 3 - float3(2.55, 1.6, .6)) * .85) * step(abs(b - .5), .7); c += (ra + rb * .28) * _NomiGokOlay.x * smoothstep(-.02, .06, d.y) * dot(_NomiSunCol.rgb, .333) * .085; }
                // shooting stars
                if (_NomiGokOlay.y > .01 && d.y > 0) { for (int k = 0; k < 4; k++) { float tt = _Time.y * (.33 + .07 * k) + k * 3.7, cy = floor(tt), f = frac(tt); float3 p0 = normalize(float3(H(float3(cy, k, 1)) * 2 - 1, .45 + .5 * H(float3(cy, k, 2)), H(float3(cy, k, 3)) * 2 - 1)), dr = normalize(cross(p0, normalize(float3(.3, .5 + .3 * k, -.6)))); float along = dot(d, dr), hd = lerp(-.12, .34, f * 1.6); float3 pl = cross(p0, dr); float ac = abs(dot(d, pl)); float tail = saturate((along - hd + .20) / .20) * step(along, hd) * step(0, dot(d, p0)); c += float3(.85, .95, 1) * tail * tail * exp(-ac * ac * 900000) * 5 * _NomiGokOlay.y * saturate(1.6 - f * 1.6) * night; } }
                float hz = exp(-max(up.y, 0) * (14 - 9 * saturate(_NomiFogPar.x * 220))); c = lerp(c, _NomiFogCol.rgb, hz * saturate(.30 + _NomiFogPar.x * 90)); return half4(lerp(c, (dot(c, float3(.3, .45, .25)) * .45 + _NomiFogCol.rgb * .22) * float3(.92, 1, .97), _NomiHortum.w), 1);
            }
            ENDHLSL
        }
    }
}
