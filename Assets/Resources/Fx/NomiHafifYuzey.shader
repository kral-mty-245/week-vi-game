Shader "NOMI/HafifYuzey"
{
    Properties
    {
        _A("Renk", 2D) = "white" {}
        _Tint("Ton", Color) = (1,1,1,1)
        _Tile("1 / metre", Vector) = (0.5,0.5,0,0)
        [HDR] _Emit("Isik", Color) = (0,0,0,0)
        _EmitDay("Gunduz isigi", Float) = 0.15
        _Pal("Renk yuzeyden", Float) = 0
        _Kiyi("Kiyi kumu", Float) = 0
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
            float4 _Tint, _Tile, _Emit; float _EmitDay, _Pal, _Kiyi;
            CBUFFER_END
            TEXTURE2D(_A); SAMPLER(sampler_A);
            half4 Frag(V i) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D(_A, sampler_A, i.uv * _Tile.xy).rgb * _Tint.rgb; if (_Pal > .5) c *= i.u.xyz;
                if (_Kiyi > 1.5) c = lerp(half3(.036, .053, .016), half3(.16, .14, .12), smoothstep(.36, .55, 1 - i.n.y));
                c *= 1 - .35 * _NomiWet.x * saturate(i.n.y); c = Snow(c, i.n);
                return half4(Out(c * i.lit + min(_Emit.rgb * lerp(_EmitDay, 1.5, _NomiWet.z) * _NomiYag.w, 3), i.pw), 1);
            }
            ENDHLSL
        }
    }
}
