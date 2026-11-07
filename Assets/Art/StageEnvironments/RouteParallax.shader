Shader "Game/StageEnvironments/RouteParallax"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _UseVertexAlpha ("Use Sprite Fade", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float _UseVertexAlpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half opacity : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 position = float3(input.positionOS.xy * unity_SpriteProps.xy, input.positionOS.z);
                output.positionCS = TransformObjectToHClip(position);
                output.uv = input.uv;
                output.opacity = lerp(1.0h, input.color.a * unity_SpriteColor.a, _UseVertexAlpha);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // These plates carry their own painted palette while Parallax drives their placement.
                half4 sprite = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                sprite.a *= input.opacity;
                return sprite;
            }
            ENDHLSL
        }
    }
}
