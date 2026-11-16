// Shallow glowing cave water laid over a floor: a wavy bright surface line, a soft sheen just under
// it, drifting caustic bands, and a body that darkens and thickens with depth. Drawn in front of the
// actors so feet sink into it; the body stays see-through near the surface.
Shader "Game/WaterStrip"
{
    Properties
    {
        _Top ("Surface world y", Float) = 0
        _Depth ("Visible depth (u)", Float) = 0.6
        _Shallow ("Shallow colour", Color) = (0.25,0.85,0.85,0.35)
        _Deep ("Deep colour", Color) = (0.03,0.18,0.25,0.85)
        _Line ("Surface line colour (HDR)", Color) = (0.7,1.3,1.3,1)
        _Wave ("Wave height (u)", Float) = 0.025
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Top, _Depth, _Wave; half4 _Shallow, _Deep, _Line;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float2 w : TEXCOORD0; };
            V vert(A v) { V o; float3 ws = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(ws); o.w = ws.xy; return o; }
            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y); }
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float x = i.w.x;
                float wave = (sin(x * 2.3 + t * 1.4) * 0.6 + sin(x * 5.1 - t * 2.1) * 0.3 + sin(x * 11.0 + t * 3.3) * 0.1) * _Wave;
                float surf = _Top + wave;
                float d = surf - i.w.y;                 // depth below the surface
                if (d < -0.03) return 0;
                float aa = max(fwidth(d), 1e-4);
                float inside = smoothstep(-aa, aa, d);
                float k = saturate(d / _Depth);
                half4 body = lerp(_Shallow, _Deep, k * k);
                // caustic bands drifting under the surface
                float c = vnoise(float2(x * 3.0 + t * 0.35, i.w.y * 6.0 - t * 0.2)) * vnoise(float2(x * 5.0 - t * 0.5, i.w.y * 9.0));
                body.rgb += _Line.rgb * smoothstep(0.35, 0.6, c) * 0.18 * (1 - k);
                // sheen just under the line and the bright line itself
                float sheen = exp(-d / 0.06) * 0.35;
                float lit = exp(-abs(d) / max(aa * 1.5, 0.008));
                half3 col = body.rgb * body.a + _Line.rgb * (sheen + lit * 0.9);
                float a = saturate(body.a * inside + lit * 0.9 + sheen * 0.5);
                return half4(col * inside + _Line.rgb * lit * (1 - inside), a);
            }
            ENDHLSL
        }
    }
}
