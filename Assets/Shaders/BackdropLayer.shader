// One painted parallax layer of the zone backdrop. Multiplied by the SpriteRenderer colour, mixed
// towards _FogColor by _Haze (aerial perspective), faded to fog over the bottom _BottomFog of each
// tile, and cut softly to the world-y band [_ClipLo, _ClipHi] so the forest layers never show in
// the caves and the other way round. _Additive = 1 draws it additively (light shafts, glows).
Shader "Game/BackdropLayer"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _FogColor ("Fog colour", Color) = (0.8,0.9,0.85,1)
        _Haze ("Haze", Range(0,1)) = 0
        _BottomFog ("Bottom fog (share of height)", Range(0,1)) = 0
        _ClipLo ("Clip below world y", Float) = -100000
        _ClipHi ("Clip above world y", Float) = 100000
        _ClipSoft ("Clip softness (u)", Float) = 0.6
        _Brightness ("Brightness", Float) = 1
        _Additive ("Additive (0/1)", Float) = 0
        _TopFade ("Top fade (share of height)", Range(0,1)) = 0
        _ActionBand ("Action band: viewport y0, y1, min alpha, on", Vector) = (0,0,1,0)
        _Hole ("See-through hole: world xy, radius, min alpha", Vector) = (0,0,0,1)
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
            half4 _FogColor; float4 _Hole; float4 _ActionBand;
            float _TopFade, _Haze, _BottomFog, _ClipLo, _ClipHi, _ClipSoft, _Brightness, _Additive;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 w : TEXCOORD1; float4 sp : TEXCOORD2; };
            V vert(A v)
            {
                V o;
                float3 pos = float3(v.positionOS.xy * unity_SpriteProps.xy, v.positionOS.z);
                float3 ws = TransformObjectToWorld(pos);
                o.positionCS = TransformWorldToHClip(ws);
                o.color = v.color * unity_SpriteColor;
                o.uv = v.uv; o.w = ws.xy; o.sp = ComputeScreenPos(o.positionCS);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half3 c = t.rgb * i.color.rgb * _Brightness;
                float fogK = saturate(_Haze + (_BottomFog > 0 ? (1 - saturate(i.uv.y / _BottomFog)) : 0));
                c = lerp(c, _FogColor.rgb, fogK);
                float a = t.a * i.color.a;
                if (_TopFade > 0) a *= 1 - smoothstep(1 - _TopFade, 1, i.uv.y);
                a *= smoothstep(_ClipLo - _ClipSoft, _ClipLo + _ClipSoft, i.w.y);
                a *= 1 - smoothstep(_ClipHi - _ClipSoft, _ClipHi + _ClipSoft, i.w.y);
                if (_ActionBand.w > 0)
                {
                    float sy = i.sp.y / i.sp.w;
                    float inBand = smoothstep(_ActionBand.x - 0.12, _ActionBand.x, sy) * (1 - smoothstep(_ActionBand.y, _ActionBand.y + 0.12, sy));
                    a *= lerp(1, _ActionBand.z, inBand);
                }
                // foreground occluders thin out around the player so the silhouette stays readable
                if (_Hole.z > 0)
                {
                    float2 dv = (i.w - _Hole.xy) * float2(1, 0.75);
                    a *= lerp(_Hole.w, 1, smoothstep(_Hole.z * 0.2, _Hole.z, length(dv)));
                }
                return half4(c * a, a * (1 - _Additive));
            }
            ENDHLSL
        }
    }
}
