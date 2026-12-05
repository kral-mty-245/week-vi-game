// Vice City skybox - URP (HLSL) version.
// The original CGPROGRAM/built-in pass was silently skipped by URP, which is why
// the sky rendered black. Everything now runs through URP's shader library.
Shader "ViceCity/Sky"
{
    Properties
    {
        _TopColor ("Top Color", Color) = (0.08, 0.18, 0.45, 1)
        _HorizonColor ("Horizon Color", Color) = (1.0, 0.56, 0.32, 1)
        _GroundColor ("Ground Color", Color) = (0.05, 0.09, 0.16, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.82, 0.55, 1)
        _SunDir ("Sun Direction", Vector) = (0.3, 0.5, 0.2, 0)
        _SunSize ("Sun Size", Range(0.001, 1)) = 0.12
        _Night ("Night", Range(0, 1)) = 0
        _StarIntensity ("Star Intensity", Range(0, 2)) = 0.8
        _Cloud ("Cloud", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            half4 _TopColor;
            half4 _HorizonColor;
            half4 _GroundColor;
            half4 _SunColor;
            float4 _SunDir;
            float _SunSize;
            float _Night;
            float _StarIntensity;
            float _Cloud;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(v.vertex.xyz);
                o.dir = v.vertex.xyz;
                return o;
            }

            float hash13(float3 p3)
            {
                p3 = frac(p3 * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float noise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash13(i + float3(0, 0, 0));
                float n100 = hash13(i + float3(1, 0, 0));
                float n010 = hash13(i + float3(0, 1, 0));
                float n110 = hash13(i + float3(1, 1, 0));
                float n001 = hash13(i + float3(0, 0, 1));
                float n101 = hash13(i + float3(1, 0, 1));
                float n011 = hash13(i + float3(0, 1, 1));
                float n111 = hash13(i + float3(1, 1, 1));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);
                return lerp(nxy0, nxy1, f.z);
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = saturate(d.y);

                // Three-stop vertical gradient: bright haze at the horizon, deep blue up top.
                float3 col = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(h, 0.48));
                float haze = pow(1.0 - h, 7.0);
                col = lerp(col, _HorizonColor.rgb * 1.12 + float3(0.03, 0.02, 0.0), haze * 0.55);
                col = lerp(col, _GroundColor.rgb, saturate(-d.y * 3.0));

                float3 sd = normalize(_SunDir.xyz);
                float sun = saturate(dot(d, sd));
                // Warm scattering around the sun, then the disc itself.
                float forward = pow(sun, 4.0) * 0.22 + pow(sun, 24.0) * 0.5;
                col += _SunColor.rgb * forward * (1.0 - _Night * 0.55);
                float disk = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.45, sun);
                col += _SunColor.rgb * disk * 2.9;

                // City glow hugging the horizon after dark.
                float3 horizDir = normalize(float3(d.x, 0.0, d.z) + 1e-5);
                float cityGlow = pow(1.0 - h, 6.0) * _Night * 0.45;
                col += float3(0.42, 0.10, 0.36) * cityGlow;

                float starSeed = hash13(floor(d * 280.0));
                float star = step(0.9975, starSeed) * _Night * _StarIntensity * smoothstep(0.02, 0.25, d.y);
                float twinkle = 0.65 + 0.35 * sin(_Time.y * 2.5 + starSeed * 30.0);
                col += star * twinkle * (1.0 - disk);

                // Two drifting cloud layers, lit from the sun side.
                float3 cp = d * 4.2;
                cp.x += _Time.y * 0.004;
                cp.z += _Time.y * 0.0022;
                float n = noise3(cp) * 0.52 + noise3(cp * 2.4) * 0.29 + noise3(cp * 6.1) * 0.12;
                float cloudMask = smoothstep(0.5, 0.74, n) * _Cloud * saturate(d.y * 3.2);
                float lit = saturate(sun * 0.55 + 0.45);
                float3 cloudCol = lerp(_HorizonColor.rgb * 0.9 + 0.035, _SunColor.rgb * 1.05 + 0.02, lit * 0.7);
                cloudCol = lerp(cloudCol, cloudCol * 0.55, _Night * 0.6);
                col = lerp(col, cloudCol, cloudMask * 0.92);

                // Dither to kill gradient banding on the skybox.
                float dither = hash13(float3(floor(i.pos.xy), _Time.y)) - 0.5;
                col += dither * (1.0 / 255.0) * 1.35;

                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
