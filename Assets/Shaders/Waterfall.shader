// Waterfall for the painted maps. Layer recipe from the two references (a Ghibli-style Blender water
// tutorial and a stylised waterfall showcase), drawn in the pool water's own language so the two read
// as one body of water: see-through and refracting like Game/WaterBody, tinted with the same shallow
// teal, highlights in the pool's lip colour, soft edges rather than hard cel steps.
//   base       the rock behind, bent by the falling water, under a teal tint that deepens toward the foot
//   big waves  long warped streaks (noise stretched ~25x vertically) sliding slowly (screen blend)
//   threads    thin bright strands of random length falling fast
//   glints     two horizontal reflection bands at fixed heights, broken up by a fast flicker
//   shadow     darker spikes rising from the foot
//   foam       bright spikes flaring up from the foot, a churn of soft blobs on the pool surface
//   lip        a bright lip where it leaves the rock, short drips hanging from it
// Below _Bottom (the pool surface) the sheet fades into the pool. "GameWater" pass of the water feature.
Shader "Game/Waterfall"
{
    Properties
    {
        _Top ("Top y", Float) = 0
        _Bottom ("Bottom y (pool surface)", Float) = -10
        _X0 ("Left x", Float) = 0
        _X1 ("Right x", Float) = 1
        _Shallow ("Tint (rgb) and its strength at the top (a)", Color) = (0.2, 0.72, 0.78, 0.32)
        _Deep ("Tint toward the foot (rgb) and its strength (a)", Color) = (0.05, 0.3, 0.42, 0.55)
        _Line ("Highlights (HDR, the pool's lip colour)", Color) = (0.7, 1.3, 1.3, 1)
        _Shadow ("Shadow tint", Color) = (0.05, 0.2, 0.3, 1)
        _Speed ("Fall speed (u/s)", Float) = 2.4
        _Distort ("Refraction (screen uv)", Float) = 0.012
        _Soft ("Edge softness of the layers", Range(0.01, 0.4)) = 0.14
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="GameWater" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Top, _Bottom, _X0, _X1, _Speed, _Distort, _Soft;
            half4 _Shallow, _Deep, _Line, _Shadow;
            CBUFFER_END
            TEXTURE2D(_WaterGrabTex); SAMPLER(sampler_WaterGrabTex);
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
            float2 hash2(float2 p) { return float2(hash(p), hash(p + 17.31)); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            float fbm(float2 p) { return vnoise(p) * 0.6 + vnoise(p * 2.13 + 7.1) * 0.3 + vnoise(p * 4.37 + 3.3) * 0.1; }
            float cells(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float d = 8;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y);
                        float2 r = g + hash2(i + g) - f;
                        d = min(d, dot(r, r));
                    }
                return sqrt(d);
            }
            // a soft step: _Soft wide (in the value's own units), never narrower than a pixel
            float soft(float edge, float v, float k) { float s = max(fwidth(v), _Soft * k); return smoothstep(edge - s, edge + s, v); }

            half4 frag(V i) : SV_Target
            {
                float2 w = i.w;
                float t = _Time.y;
                float width = max(_X1 - _X0, 1e-3);
                float height = max(_Top - _Bottom, 1e-3);
                float fromTop = _Top - w.y, toBottom = w.y - _Bottom;
                float yS = w.y + t * _Speed;
                half3 hi = _Line.rgb;

                // ---- sheet outline: soft, wobbling with the flow, widening a little as it falls
                float spread = 0.08 * saturate(fromTop / height);
                float eL = _X0 - spread * width + (fbm(float2(yS * 0.45, 2.3)) - 0.5) * 0.14 * width;
                float eR = _X1 + spread * width + (fbm(float2(yS * 0.45, 9.7)) - 0.5) * 0.14 * width;
                float din = min(w.x - eL, eR - w.x);
                float sheet = smoothstep(-0.03, 0.14, din) * smoothstep(-0.02, 0.08, fromTop);
                // under the pool surface the sheet fades into the pool
                float submerged = saturate(-toBottom / 0.35);
                sheet *= 1 - submerged;

                // ---- churn on the pool surface at the foot: soft blobs, wider than the sheet
                float cx = (w.x - (_X0 + _X1) * 0.5) / (width * 0.5);
                // a white foam cloud piled on the pool surface, wider than the fall, billowing up and boiling
                float rise = 1.0 + 0.5 * fbm(float2(w.x * 1.4 + t * 0.3, 2.0)) * (1 - saturate(abs(cx) / 1.7));
                float env = saturate(1 - cx * cx / 3.2) * (1 - smoothstep(0.0, rise, toBottom)) * smoothstep(-0.22, -0.06, toBottom); // covers the waterline a little
                float boil = 1 - cells(float2(w.x * 2.2 + sin(t * 0.7) * 0.2, w.y * 2.6 - t * 1.1));
                float puff = fbm(float2(w.x * 3.0 - t * 0.2, w.y * 3.2 - t * 0.9));
                float blob = env * (0.62 + 0.6 * boil + 0.5 * puff);
                float litV = blob + (toBottom - 0.25) * 0.25;
                float churnA = soft(0.36, blob, 0.55) * 0.97;

                // mist: a soft haze billowing up off the foot, wider than the sheet
                // broad, soft and slow: big rolls of haze, no specks
                float mistEnv = saturate(1 - cx * cx / 3.6) * (1 - smoothstep(0.2, 2.6, toBottom)) * smoothstep(-0.3, 0.1, toBottom);
                float mistN = fbm(float2(w.x * 0.7 + t * 0.12, w.y * 0.9 - t * 0.4)) * 0.7 + fbm(float2(w.x * 1.4 - t * 0.1, w.y * 1.6 - t * 0.6)) * 0.3;
                float mist = smoothstep(0.0, 0.7, mistEnv * (mistN * 1.5 - 0.2)) * 0.5;
                if (sheet <= 0.002)
                {
                    half3 fw = half3(1.1, 1.22, 1.22);
                    float lit0 = soft(0.62, litV, 0.8);
                    half3 c0 = lerp(hi * 0.62, fw, lit0);
                    c0 = lerp(c0, hi * 0.8, mist * (1 - churnA));
                    return half4(c0, saturate(churnA + mist * (1 - churnA)));
                }
                float u = saturate((w.x - eL) / max(eR - eL, 1e-3));
                float uw = u * width;

                // ---- base: refracted rock under a teal tint that thickens toward the foot (like the pool)
                float2 suv = i.sp.xy / i.sp.w;
                float2 n = float2(fbm(float2(uw * 2.2, yS * 0.9)) - 0.5, (fbm(float2(uw * 1.3 + 4.0, yS * 0.5)) - 0.5) * 0.5);
                n += float2(vnoise(float2(w.x * 3.1 + t * 0.7, w.y * 4.0 - t * 0.5)), vnoise(float2(w.x * 2.3 - t * 0.6, w.y * 3.3 + t * 0.4))) - 0.5; // the pool's own wobble
                float mid = smoothstep(0.0, 0.35, u) * smoothstep(0.0, 0.35, 1 - u);
                half3 refr = SAMPLE_TEXTURE2D(_WaterGrabTex, sampler_WaterGrabTex, suv + n * _Distort * (0.5 + mid)).rgb;
                float depthK = saturate(fromTop / height);
                half4 tint = lerp(_Shallow, _Deep, depthK);
                half3 col = lerp(refr, tint.rgb, tint.a + 0.08 * mid);
                // caustic flicker, as in the pool
                float cs = vnoise(float2(w.x * 4.0 + t * 0.45, w.y * 2.5 + t * _Speed * 0.6)) * vnoise(float2(w.x * 6.5 - t * 0.6, w.y * 3.6 + t * _Speed * 0.8));
                col += hi * smoothstep(0.32, 0.55, cs) * 0.08;

                // ---- big waves: long warped streaks sliding slowly (screen)
                float warp = fbm(float2(uw * 1.1, yS * 0.03));
                float bigN = fbm(float2(uw * 3.2 + warp * 2.2, yS * 0.12));
                float big = soft(0.6, bigN, 0.35);
                col = 1 - (1 - col) * (1 - hi * 0.14 * big);

                // ---- shadow spikes rising from the foot
                float shN = vnoise(float2(uw * 5.5, (w.y + t * _Speed * 0.35) * 0.55));
                float shadow = soft(0.0, shN * 1.9 - toBottom / 1.5, 1.0);
                col = lerp(col, col * _Shadow.rgb * 2.4, shadow * 0.3);

                // ---- threads: thin bright strands of random length falling fast
                float colId = floor(uw * 13.0);
                float inCol = abs(frac(uw * 13.0) - 0.5);
                float thick = 0.06 + 0.1 * hash(float2(colId, 4.0));
                float seg = vnoise(float2(colId * 7.3, (w.y + t * _Speed * 1.7) * (0.35 + 0.4 * hash(float2(colId, 9.0)))));
                float threads = smoothstep(-0.04, 0.1, thick - inCol) * soft(0.62, seg, 0.4) * step(0.35, hash(float2(colId, 1.7)));
                threads *= smoothstep(0.1, 0.5, fromTop);
                col = lerp(col, hi, threads * 0.12);

                // ---- glints: horizontal reflection bands at fixed heights, broken by a fast flicker
                float b1 = exp(-pow((fromTop - 0.55) / 0.15, 2));
                float bandShape = b1 * saturate(1 - pow(abs(u - 0.5) * 2.1, 3));
                float flick = cells(float2(uw * 1.6, (w.y + t * _Speed * 2.6) * 5.0)); // cells stretched sideways: broken strokes, not beads
                float glint = soft(0.55, bandShape * (1.25 - flick), 0.5);
                col = lerp(col, hi, glint * 0.2);

                // ---- foam spikes flaring up from the foot
                float fN = vnoise(float2(uw * 7.0, t * 2.4)) * 0.6 + vnoise(float2(uw * 15.0 + 3.0, t * 3.7)) * 0.4;
                float foamUp = soft(0.0, fN * 1.2 - toBottom / 1.0, 1.0);
                col = lerp(col, hi * 0.85, foamUp * 0.4);

                // ---- lip where it leaves the rock, with short drips hanging from it
                float dripId = floor(uw * 9.0);
                float dripLen = 0.12 + 0.45 * hash(float2(dripId, 2.2)) * hash(float2(dripId, 5.5));
                float drip = smoothstep(0.0, 0.05, 0.14 - abs(frac(uw * 9.0) - 0.5)) * smoothstep(0.0, 0.08, dripLen - fromTop);
                float lip = smoothstep(0.0, 0.08, 0.12 + 0.05 * vnoise(float2(uw * 6.0, t)) - fromTop);
                col = lerp(col, hi, saturate(lip + drip * 0.5) * 0.5);

                // ---- edges catch a little light
                col = lerp(col, hi * 0.7, smoothstep(0.1, 0.0, din) * smoothstep(-0.03, 0.02, din) * 0.18);

                // the churn sits over the sheet's foot and the pool surface
                // lit tops white, a teal shade low down and in the folds
                half3 foamWhite = half3(1.1, 1.22, 1.22);
                float lit = soft(0.62, litV, 0.8);
                half3 churnC = lerp(hi * 0.62, foamWhite, lit);
                col = lerp(col, churnC, churnA);
                col = lerp(col, hi * 0.8, mist);
                return half4(col, saturate(max(max(sheet, churnA), mist)));
            }
            ENDHLSL
        }
    }
}
