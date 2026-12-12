// 5.0: the glass of a shop front. Shows what the portal camera sees (see ShopPortals.cs), in screen space.
Shader "ViceCity/ShopPortal"
{
    Properties
    {
        _MainTex ("View", 2D) = "black" {}
        _Alpha ("Alpha", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Geometry+450" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off ZWrite On ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Name "Portal"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half _Alpha;
            CBUFFER_END
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; };
            v2f vert(appdata v) { v2f o; o.pos = TransformObjectToHClip(v.vertex.xyz); return o; }
            half4 frag(v2f i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.pos);
                return half4(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb, _Alpha);
            }
            ENDHLSL
        }
    }
}
