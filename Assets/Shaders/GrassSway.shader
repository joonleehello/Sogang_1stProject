// Vertex-coloured blades, hanging roots and tufts generated along terrain edges.
// uv.x = sway weight (0 at the root, 1 at the tip), uv.y = per-blade phase.
// Tips can glow: colour channels above 1 are kept (HDR) so bloom picks up the cave moss.
Shader "Game/GrassSway"
{
    Properties
    {
        _Sway ("Sway amplitude (u)", Float) = 0.05
        _Speed ("Sway speed", Float) = 1.6
        _Glow ("Tip glow multiplier", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Sway, _Speed, _Glow;
            CBUFFER_END
            float4 _GamePlayerPos; // xy feet, z horizontal speed (set by ZoneBackdrop)
            struct A { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct V { float4 positionCS : SV_POSITION; half4 color : COLOR; };
            V vert(A v)
            {
                V o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float t = _Time.y * _Speed + v.uv.y * 6.2831 + ws.x * 0.9;
                float gust = sin(_Time.y * 0.37 + ws.x * 0.11) * 0.5 + 0.5;
                ws.x += (sin(t) * 0.7 + sin(t * 2.3) * 0.3) * _Sway * v.uv.x * v.uv.x * (0.6 + gust);
                // blades part around the player's legs and lean the way they walk
                float2 dp = ws.xy - _GamePlayerPos.xy;
                // a smooth push: zero right under the player and at the edge, strongest in between (no flip at the
                // centre), applied by the square of the height so blades bend from the root instead of shearing
                float nx = clamp(dp.x / 0.5, -1, 1);
                float push = nx * (1 - abs(nx)) * (1 - abs(nx)) * 2.4;
                float nearY = saturate(1 - abs(dp.y) / 0.7);
                float bend = v.uv.x * v.uv.x * nearY;
                ws.x += (push * 0.2 + _GamePlayerPos.z * 0.012 * (1 - abs(nx))) * bend;
                ws.y -= abs(push) * 0.045 * bend;
                o.positionCS = TransformWorldToHClip(ws);
                o.color = v.color;
                o.color.rgb *= lerp(1, _Glow, v.uv2.x);
                return o;
            }
            half4 frag(V i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
}
