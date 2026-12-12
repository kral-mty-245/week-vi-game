// 5.0: clear shop glass. A faint tint and two soft diagonal glints, never an opaque sky reflection.
Shader "ViceCity/ShopGlass"
{
    Properties { _Color ("Tint", Color) = (0.8,0.93,1,0.07) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Name "Glass"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            CBUFFER_END
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata v) { v2f o; o.pos = TransformObjectToHClip(v.vertex.xyz); o.uv = v.uv; return o; }
            half4 frag(v2f i) : SV_Target
            {
                float s = i.uv.x * 1.2 + i.uv.y * 0.8;
                half g = smoothstep(0.55, 0.62, s) * (1 - smoothstep(0.74, 0.8, s)) + 0.6 * smoothstep(0.86, 0.89, s) * (1 - smoothstep(0.93, 0.96, s));
                half4 c = _Color;
                c.a += g * 0.06;
                return c;
            }
            ENDHLSL
        }
    }
}
