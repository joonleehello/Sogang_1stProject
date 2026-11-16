// Painted plant sprite that sways in the wind and parts around the player (_GamePlayerPos, set by
// ZoneBackdrop). The bend grows with height in the sprite (uv.y), the base stays planted.
Shader "Game/SpriteSway"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Sway ("Sway (u)", Float) = 0.04
        _Speed ("Speed", Float) = 1.4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float _Sway, _Speed;
            CBUFFER_END
            float4 _GamePlayerPos;
            struct A { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            V vert(A v)
            {
                V o;
                float3 pos = float3(v.positionOS.xy * unity_SpriteProps.xy, v.positionOS.z);
                float3 ws = TransformObjectToWorld(pos);
                float3 root = TransformObjectToWorld(float3(0, 0, 0));
                float h = saturate(v.uv.y);
                float t = _Time.y * _Speed + root.x * 1.3;
                float gust = sin(_Time.y * 0.37 + root.x * 0.11) * 0.5 + 0.5;
                ws.x += (sin(t) * 0.7 + sin(t * 2.1 + 1.7) * 0.3) * _Sway * h * h * (0.5 + gust);
                float2 dp = root.xy - _GamePlayerPos.xy;
                float near = saturate(1 - abs(dp.x) / 0.6) * saturate(1 - abs(dp.y) / 0.8);
                ws.x += (sign(dp.x) * 0.14 + _GamePlayerPos.z * 0.015) * near * h * h;
                o.positionCS = TransformWorldToHClip(ws);
                o.color = v.color * unity_SpriteColor;
                o.uv = v.uv;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                return half4(t.rgb * t.a, t.a);
            }
            ENDHLSL
        }
    }
}
