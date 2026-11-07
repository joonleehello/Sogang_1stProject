// Pause menu grey: the game view turns to grey ink from the screen edges inward.
// _Progress 0..1 is how far the grey has spread; distance is measured from the nearest edge, so the
// corners go first and the centre last. Noise breaks up the front, and the front itself is drawn a
// little darker, like the wet edge of ink soaking into paper.
Shader "Hidden/Game/PauseGrey"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "Grey"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Progress;

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                half4 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                // distance to the nearest edge, 0 at the border and 1 at the middle row
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 e = min(uv, 1 - uv);
                float d = min(e.x * aspect, e.y) * 2;
                float n = Noise(uv * float2(aspect, 1) * 5) * 0.6 + Noise(uv * float2(aspect, 1) * 13) * 0.4;
                float level = d + (n - 0.5) * 0.35;
                const float soft = 0.18;
                float p = _Progress * (1.2 + soft + 0.2) - 0.2;
                float grey = 1 - smoothstep(p - soft, p, level);
                float front = grey * (1 - grey) * 4;
                float g = dot(c.rgb, float3(0.299, 0.587, 0.114));
                g = saturate((g - 0.5) * 1.1 + 0.5);
                half3 ink = g * half3(1.02, 1.0, 0.95);
                half3 o = lerp(c.rgb, ink, grey);
                o *= 1 - front * 0.18;
                return half4(o, c.a);
            }
            ENDHLSL
        }
    }
}
