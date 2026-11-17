// Painted terrain over the whole level. One quad samples a baked signed distance field of the solid
// tiles (world units, positive inside rock) and:
//   - paints painted edge strips along the surface, chosen by the surface direction: a mossy ledge on
//     top faces, a rock / root wall on sides, a hanging ceiling on undersides (forest and cave sets,
//     blended by height). Each strip is mapped by depth from the surface, so it bends with the noisy,
//     rounded outline and its tufts and hanging roots reach outside the rock;
//   - fills the interior with textured rock that darkens with depth but never to pure black;
//   - casts a soft contact shadow on the background just outside the rock.
// Strip params (x = height u, y = surface line from the picture's top, z = tile width u).
Shader "Game/TerrainSkin"
{
    Properties
    {
        _SDF ("Signed distance (R, world units)", 2D) = "black" {}
        _Rect ("Level rect x0 y0 w h", Vector) = (0,0,1,1)
        _Fade ("Fade", Float) = 1
        _SolidOnly ("Draw only the rock body (covers)", Float) = 0
        _Mask ("Mask rect x0 y0 x1 y1 (off when empty)", Vector) = (0,0,0,0)
        _RockTex ("Rock detail", 2D) = "gray" {}
        _RockScale ("Rock detail scale", Float) = 0.22
        _SurfaceY ("Surface line (world y)", Float) = 0
        _SurfBase ("Surface rock", Color) = (0.10,0.11,0.07,1)
        _CaveBase ("Cave rock", Color) = (0.05,0.08,0.12,1)
        _SurfMoss ("Surface moss", Color) = (0.42,0.58,0.20,1)
        _CaveMoss ("Cave moss", Color) = (0.18,0.62,0.58,1)
        _SurfRim ("Surface key rim", Color) = (1.0,0.86,0.55,1)
        _CaveRim ("Cave key rim", Color) = (0.45,0.95,1.0,1)
        _Bounce ("Under-ledge bounce", Color) = (0.25,0.45,0.55,1)
        _EdgeNoise ("Edge noise (u)", Float) = 0.16
        _MossWidth ("Moss width (u)", Float) = 0.13
        _InkDepth ("Fade to ink depth (u)", Float) = 1.4
        _ShadowWidth ("Contact shadow width (u)", Float) = 0.7
        _ShadowAlpha ("Contact shadow strength", Float) = 0.45
        _LedgeS ("Forest ledge strip", 2D) = "black" {}
        _LedgeC ("Cave ledge strip", 2D) = "black" {}
        _WallS ("Forest wall strip", 2D) = "black" {}
        _WallC ("Cave wall strip", 2D) = "black" {}
        _CeilS ("Forest ceiling strip", 2D) = "black" {}
        _CeilC ("Cave ceiling strip", 2D) = "black" {}
        _LedgeSP ("Forest ledge params", Vector) = (1.5,0.135,4.25,0)
        _LedgeCP ("Cave ledge params", Vector) = (1.2,0.095,4.27,0)
        _WallSP ("Forest wall params", Vector) = (1.2,0.158,4.6,0)
        _WallCP ("Cave wall params", Vector) = (1.2,0.1,4.6,0)
        _CeilSP ("Forest ceiling params", Vector) = (1.8,0.43,4.27,0)
        _CeilCP ("Cave ceiling params", Vector) = (1.8,0.43,4.27,0)
        _StripTintS ("Forest strip tint", Color) = (1,1,1,1)
        _StripTintC ("Cave strip tint", Color) = (1,1,1,1)
        _CaveStrips ("Use painted strips in caves (0/1)", Float) = 0
        _Wet0 ("Wet bed rect x0 y0 x1 y1", Vector) = (0,0,0,0)
        _Wet1 ("Wet bed rect", Vector) = (0,0,0,0)
        _Wet2 ("Wet bed rect", Vector) = (0,0,0,0)
        _Wet3 ("Wet bed rect", Vector) = (0,0,0,0)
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

            TEXTURE2D(_SDF); SAMPLER(sampler_SDF);
            TEXTURE2D(_RockTex); SAMPLER(sampler_RockTex);
            TEXTURE2D(_LedgeS); TEXTURE2D(_LedgeC); TEXTURE2D(_WallS); TEXTURE2D(_WallC); TEXTURE2D(_CeilS); TEXTURE2D(_CeilC);
            SAMPLER(sampler_LedgeS);
            CBUFFER_START(UnityPerMaterial)
            float4 _SDF_TexelSize, _Rect;
            float _RockScale, _SurfaceY, _EdgeNoise, _MossWidth, _InkDepth, _ShadowWidth, _ShadowAlpha;
            half4 _SurfBase, _CaveBase, _SurfMoss, _CaveMoss, _SurfRim, _CaveRim, _Bounce, _StripTintS, _StripTintC;
            float4 _LedgeSP, _LedgeCP, _WallSP, _WallCP, _CeilSP, _CeilCP;
            float _CaveStrips;
            float4 _Wet0, _Wet1, _Wet2, _Wet3;
            float4 _Mask; float _Fade, _SolidOnly;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float2 w : TEXCOORD0; };

            V vert(A v)
            {
                V o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.w = ws.xy;
                return o;
            }

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            float fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 4; k++) { s += a * vnoise(p); p = p * 2.03 + 17.1; a *= 0.5; } return s; }

            float SD(float2 w) { return SAMPLE_TEXTURE2D_LOD(_SDF, sampler_SDF, (w - _Rect.xy) / _Rect.zw, 0).r; }

            // s = distance from the picture's top edge in world units; along = position along the surface
            half4 Strip(TEXTURE2D_PARAM(tex, smp), float4 p, float s, float along)
            {
                if (s < 0 || s > p.x) return 0;
                float2 uv = float2(along / p.z, 1 - s / p.x);
                half4 c = SAMPLE_TEXTURE2D_LOD(tex, smp, uv, 0);
                c.a *= smoothstep(0.0, 0.35, uv.y); // melt the inner end of the strip into the rock fill
                return c;
            }
            // straight-alpha "over"
            // soft-edged rect (0.35 u falloff) so a wet bed blends into the dry bank
            float InRect(float4 r, float2 w)
            {
                if (r.z <= r.x) return 0;
                const float f = 0.35;
                return smoothstep(r.x - f, r.x + f, w.x) * (1 - smoothstep(r.z - f, r.z + f, w.x)) * smoothstep(r.y - f, r.y + f, w.y) * (1 - smoothstep(r.w - f, r.w + f, w.y));
            }
            half4 Over(half4 lo, half4 hi)
            {
                half a = hi.a + lo.a * (1 - hi.a);
                half3 pm = hi.rgb * hi.a + lo.rgb * lo.a * (1 - hi.a);
                return half4(pm / max(a, 1e-4), a);
            }

            half4 frag(V i) : SV_Target
            {
                float2 w = i.w;
                float d = SD(w);
                if (d < -2.2) return 0; // open air far from rock

                float e = 0.12;
                float2 g = float2(SD(w + float2(e, 0)) - SD(w - float2(e, 0)), SD(w + float2(0, e)) - SD(w - float2(0, e)));
                float2 outN = -g / max(length(g), 1e-4); // points out of the rock

                float n1 = fbm(w * 1.3), n2 = fbm(w * 5.1 + 3.7);
                float de = d + (n1 - 0.5) * _EdgeNoise + (n2 - 0.5) * _EdgeNoise * 0.35;
                float aa = max(fwidth(de), 1e-4) * 0.75;
                float solid = smoothstep(-aa, aa, de);

                float zone = smoothstep(_SurfaceY - 4.0, _SurfaceY - 0.8, w.y + (n1 - 0.5) * 1.2);
                half3 baseC = lerp(_CaveBase.rgb, _SurfBase.rgb, zone);
                half3 rimC = lerp(_CaveRim.rgb, _SurfRim.rgb, zone);

                // ---- interior rock
                half rock = SAMPLE_TEXTURE2D(_RockTex, sampler_RockTex, w * _RockScale).r;
                half strata = vnoise(float2(w.x * 0.35, w.y * 2.2 + n1 * 2.0));
                half3 c = baseC * lerp(0.62, 1.35, rock) * lerp(0.85, 1.15, strata);
                c *= lerp(0.8, 1.25, fbm(w * 0.12 + 9.1));
                c *= lerp(1.0, 0.42, saturate(de / _InkDepth));
                float2 L = normalize(float2(0.45, 0.9));
                float band = 1 - saturate(de / 0.28);
                // caves keep the procedural look: a glowing moss lip on top faces, a darker ledge under it,
                // a stronger key rim and a cool bounce under ledges (the forest uses painted strips instead)
                float cave = 1 - zone;
                float upF = saturate(outN.y), downF = saturate(-outN.y);
                float mw = _MossWidth * (0.6 + 0.9 * n2);
                float mossBand = (1 - smoothstep(mw * 0.6, mw, de)) * smoothstep(0.35, 0.85, upF) * cave;
                half3 mossC = _CaveMoss.rgb * lerp(0.55, 1.25, n2) * lerp(0.75, 1.1, rock);
                c = lerp(c, mossC, mossBand);
                c *= 1 - 0.45 * smoothstep(mw, mw * 2.4, de) * (1 - smoothstep(mw * 2.4, mw * 4.5, de)) * upF * cave;
                c += rimC * saturate(dot(outN, L)) * band * band * lerp(0.35, 0.55 * (1 - mossBand * 0.6), cave);
                c += _Bounce.rgb * downF * band * 0.22 * cave;
                half4 col = half4(c * solid, solid);
                col.rgb /= max(col.a, 1e-4); // straight colour for compositing

                // ---- painted strips along the surface
                float up = outN.y;
                float wTop = smoothstep(0.3, 0.72, up), wCeil = smoothstep(0.3, 0.72, -up);
                float wWall = saturate(1 - wTop - wCeil);
                half4 sTop = lerp(Strip(TEXTURE2D_ARGS(_LedgeC, sampler_LedgeS), _LedgeCP, _LedgeCP.y * _LedgeCP.x + de, w.x) * _StripTintC * float4(1, 1, 1, _CaveStrips),
                                  Strip(TEXTURE2D_ARGS(_LedgeS, sampler_LedgeS), _LedgeSP, _LedgeSP.y * _LedgeSP.x + de, w.x) * _StripTintS, zone);
                half4 sWall = lerp(Strip(TEXTURE2D_ARGS(_WallC, sampler_LedgeS), _WallCP, _WallCP.y * _WallCP.x + de, w.y) * _StripTintC * float4(1, 1, 1, _CaveStrips),
                                   Strip(TEXTURE2D_ARGS(_WallS, sampler_LedgeS), _WallSP, _WallSP.y * _WallSP.x + de, w.y) * _StripTintS, zone);
                half4 sCeil = lerp(Strip(TEXTURE2D_ARGS(_CeilC, sampler_LedgeS), _CeilCP, _CeilCP.y * _CeilCP.x - de, w.x) * _StripTintC * float4(1, 1, 1, _CaveStrips),
                                   Strip(TEXTURE2D_ARGS(_CeilS, sampler_LedgeS), _CeilSP, _CeilSP.y * _CeilSP.x - de, w.x) * _StripTintS, zone);
                // under water: a dark wet bed, no moss or grass strips
                float wet = saturate(InRect(_Wet0, w) + InRect(_Wet1, w) + InRect(_Wet2, w) + InRect(_Wet3, w));
                col.rgb = lerp(col.rgb, col.rgb * half3(0.55, 0.62, 0.66) + half3(0.0, 0.02, 0.03), wet);
                sTop.a *= 1 - wet; sWall.a *= 1 - wet; sCeil.a *= 1 - wet;
                half4 strips = 0;
                strips = Over(strips, half4(sWall.rgb, sWall.a * wWall));
                strips = Over(strips, half4(sCeil.rgb, sCeil.a * wCeil));
                strips = Over(strips, half4(sTop.rgb, sTop.a * wTop));
                col = Over(col, strips);

                // ---- contact shadow on the background just outside the rock
                float sh = (1 - saturate(-de / _ShadowWidth));
                sh = sh * sh * _ShadowAlpha * (1 - col.a);
                float a = saturate(col.a + sh);
                float k = _Fade;
                if (_SolidOnly > 0) k *= smoothstep(-0.08, 0.04, de); // no second copy of glow and contact shadow
                if (_Mask.z > _Mask.x)
                {
                    const float mf = 0.6;
                    k *= smoothstep(_Mask.x - mf, _Mask.x + mf, w.x) * (1 - smoothstep(_Mask.z - mf, _Mask.z + mf, w.x))
                       * smoothstep(_Mask.y - mf, _Mask.y + mf, w.y) * (1 - smoothstep(_Mask.w - mf, _Mask.w + mf, w.y));
                }
                return half4(col.rgb * col.a, a) * k; // premultiplied (Blend One OneMinusSrcAlpha), shadow adds black
            }
            ENDHLSL
        }
    }
}
