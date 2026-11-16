// Ori-style water body for an orthographic side view, drawn by Game.Rendering.WaterFeature after the
// scene (it reads the frame copy _WaterGrabTex):
//   - front face (below _Top): the scene behind, refracted and wobbling, tinted from clear teal at the
//     surface to deep navy with depth, caustic flicker and slow light shafts inside the water;
//   - front lip (at _Top): a bright glowing line that carries waves and ripples;
//   - receding surface (_Top .. _Top + _Band): the far part of the water seen from slightly above,
//     mirroring the scene above it (backgrounds get a reflected ground line), drawn only where no
//     actor stands (stencil 8, marked by SilhouetteFill's GameStencilMark pass).
// Water never draws inside terrain (_SDF > 0). Up to four ripples (_Ripple0..3: x, start time).
Shader "Game/WaterBody"
{
    Properties
    {
        _Top ("Front lip world y", Float) = 0
        _Band ("Receding surface height (u)", Float) = 0.32
        _Depth ("Depth to full tint (u)", Float) = 1.4
        _Shallow ("Shallow tint (a = strength)", Color) = (0.22,0.75,0.78,0.35)
        _Deep ("Deep tint (a = strength)", Color) = (0.02,0.10,0.20,0.88)
        _Line ("Lip colour (HDR)", Color) = (0.75,1.4,1.4,1)
        _Refl ("Reflection tint (a = strength)", Color) = (0.55,0.85,0.95,0.7)
        _Distort ("Refraction strength (uv)", Float) = 0.006
        _SDF ("Terrain distance", 2D) = "black" {}
        _SDFRect ("Terrain rect", Vector) = (0,0,1,1)
        _X0 ("Left end", Float) = -100000
        _X1 ("Right end", Float) = 100000
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_WaterGrabTex); SAMPLER(sampler_WaterGrabTex);
    TEXTURE2D(_SDF); SAMPLER(sampler_SDF);
    CBUFFER_START(UnityPerMaterial)
    float _Top, _Band, _Depth, _Distort, _X0, _X1;
    half4 _Shallow, _Deep, _Line, _Refl;
    float4 _SDFRect, _Ripple0, _Ripple1, _Ripple2, _Ripple3;
    CBUFFER_END

    struct A { float4 positionOS : POSITION; };
    struct V { float4 positionCS : SV_POSITION; float2 w : TEXCOORD0; float4 sp : TEXCOORD1; };
    V vert(A v)
    {
        V o;
        float3 ws = TransformObjectToWorld(v.positionOS.xyz);
        o.positionCS = TransformWorldToHClip(ws);
        o.w = ws.xy;
        o.sp = ComputeScreenPos(o.positionCS);
        return o;
    }
    float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
    float vnoise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
        return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y); }
    float2 ScreenUV(float2 world)
    {
        float4 cs = TransformWorldToHClip(float3(world, 0));
        float4 sp = ComputeScreenPos(cs);
        return sp.xy / sp.w;
    }
    float Ripple(float4 r, float x)
    {
        float age = _Time.y - r.y;
        if (r.y <= 0 || age < 0 || age > 4.5) return 0;
        float d = abs(x - r.x);
        // the original small, tight ripple, only allowed to run further before it dies out
        float front = age * 1.6;
        return sin((d - front) * 22.0) * exp(-abs(d - front) * 6.0) * exp(-age * 0.75) * (1 - saturate(d / 7.0));
    }
    float Ripples(float x) { return Ripple(_Ripple0, x) + Ripple(_Ripple1, x) + Ripple(_Ripple2, x) + Ripple(_Ripple3, x); }
    float Wave(float x, float t)
    {
        return (sin(x * 2.1 + t * 1.3) * 0.55 + sin(x * 4.7 - t * 1.9) * 0.3 + sin(x * 9.3 + t * 2.7) * 0.15) * 0.018 + Ripples(x) * 0.035;
    }
    float Mask(float2 w)
    {
        float sdf = SAMPLE_TEXTURE2D_LOD(_SDF, sampler_SDF, (w - _SDFRect.xy) / _SDFRect.zw, 0).r;
        float inside = 1 - smoothstep(0.02, 0.12, sdf); // stop at the bed: the water never runs into the ground below it
        float ends = smoothstep(_X0, _X0 + 0.3, w.x) * (1 - smoothstep(_X1 - 0.3, _X1, w.x));
        return inside * ends;
    }
    ENDHLSL

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        // front face and lip
        Pass
        {
            Tags { "LightMode"="GameWater" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float2 w = i.w;
                float lip = _Top + Wave(w.x, t);
                float d = lip - w.y;
                float m = Mask(w);
                if (d < -0.02 || m <= 0) return 0;
                float2 suv = i.sp.xy / i.sp.w;
                float k = saturate(d / _Depth);
                float2 n = float2(vnoise(float2(w.x * 3.1 + t * 0.7, w.y * 4.0 - t * 0.5)), vnoise(float2(w.x * 2.3 - t * 0.6, w.y * 3.3 + t * 0.4))) - 0.5;
                float2 off = n * _Distort * saturate(d * 5) * (1 + Ripples(w.x) * 2);
                half3 refr = SAMPLE_TEXTURE2D(_WaterGrabTex, sampler_WaterGrabTex, suv + off).rgb;
                half4 tint = lerp(_Shallow, _Deep, k * (2 - k));
                half3 col = lerp(refr, tint.rgb, tint.a);
                // caustic flicker near the top and slow diagonal shafts inside
                float c = vnoise(float2(w.x * 4.0 + t * 0.45, w.y * 7.0 - t * 0.3)) * vnoise(float2(w.x * 6.5 - t * 0.6, w.y * 10.0));
                col += _Line.rgb * smoothstep(0.32, 0.55, c) * 0.12 * (1 - k);
                float sh = saturate(sin((w.x + w.y * 0.55) * 1.7 + t * 0.25) * 0.5 + 0.5);
                col += _Line.rgb * pow(sh, 6) * 0.07 * (1 - k * 0.6);
                // bright lip with a soft glow under it
                float aa = max(fwidth(d), 1e-4);
                float lit = exp(-abs(d) / max(aa * 1.2, 0.006));
                float glow = exp(-max(d, 0) / 0.09) * 0.45;
                col += _Line.rgb * (lit * 1.1 + glow * 0.5);
                float a = (d > 0 ? 1 : 0) + lit * 0.9;
                return half4(col, saturate(a) * m);
            }
            ENDHLSL
        }

        // receding surface behind the actors, mirroring what is above it
        Pass
        {
            Tags { "LightMode"="GameWaterTop" }
            Stencil { Ref 8 ReadMask 8 Comp NotEqual }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float2 w = i.w;
                float lip = _Top + Wave(w.x, t);
                float back = _Top + _Band;
                float v = (w.y - lip) / max(back - lip, 1e-3);   // 0 at the lip, 1 at the far edge
                float m = Mask(w);
                if (v < 0 || v > 1 || m <= 0) return 0;
                // mirror about the far edge, stretched (a thin band reflects a tall slice of the scene)
                float rip = Ripples(w.x);
                float2 n = float2(vnoise(float2(w.x * 4.5 + t * 0.35, v * 9 - t * 0.8)) - 0.5, 0);
                float ry = back + (back - w.y) * 4.5;
                float2 ruv = ScreenUV(float2(w.x + n.x * 0.25 + rip * 0.08, ry));
                half3 refl = SAMPLE_TEXTURE2D(_WaterGrabTex, sampler_WaterGrabTex, ruv).rgb;
                // streaks along the surface, brighter towards the far edge
                float streak = vnoise(float2(w.x * 1.3 + t * 0.15, v * 22)) * 0.5 + 0.5;
                // a dark glossy sheen: mostly the mirrored scene, dimmed, so it reads as the same water seen
                // from slightly above rather than a second, lighter layer
                half3 col = lerp(_Deep.rgb * 1.6, refl * _Refl.rgb * 0.75, _Refl.a * lerp(0.75, 0.95, v));
                col *= lerp(0.9, 1.08, streak);
                col += _Line.rgb * abs(rip) * 0.3;
                float a = smoothstep(1.0, 0.55, v) * 0.7;
                return half4(col, a * m);
            }
            ENDHLSL
        }
    }
}
