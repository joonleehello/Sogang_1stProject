// The prototype's camera bloom (Phaser 3 BloomFX), ported pass for pass:
// a 5-tap blur run horizontally then vertically `steps` times, then
// result = mix(original, blurred * strength, 0.5). The last pass blends onto the untouched
// camera colour with Blend One SrcAlpha, which is that mix with alpha 0.5.
Shader "Hidden/Ofuda/PhaserBloom"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        float4 _Offset;      // one tap step in uv (x horizontal, y vertical)
        float _BlurStrength; // weight of the centre tap (Phaser blurStrength)
        float4 _Tint;        // Phaser bloom colour
        float _Strength;     // Phaser strength

        half4 Tap(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv); }

        half4 Blur(float2 uv, float2 o)
        {
            half4 sum = Tap(uv) * 0.204164 * _BlurStrength;
            sum += Tap(uv + o * 1.407333) * 0.304005;
            sum += Tap(uv - o * 1.407333) * 0.304005;
            sum += Tap(uv + o * 3.294215) * 0.093913;
            sum += Tap(uv - o * 3.294215) * 0.093913;
            return sum * half4(_Tint.rgb, 1);
        }
        ENDHLSL

        Pass
        {
            Name "BlurH"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return Blur(i.texcoord, float2(_Offset.x, 0)); }
            ENDHLSL
        }
        Pass
        {
            Name "BlurV"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return Blur(i.texcoord, float2(0, _Offset.y)); }
            ENDHLSL
        }
        Pass
        {
            Name "Mix"
            Blend One SrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return half4(Tap(i.texcoord).rgb * _Strength * 0.5, 0.5); }
            ENDHLSL
        }
    }
}
