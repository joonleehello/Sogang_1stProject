// UI image that burns away like paper: a ragged front climbs from the bottom (or wherever _Dir points),
// the paper just ahead of it scorches brown, the front itself glows as flickering embers, and behind it
// the picture is gone. _Progress 0 shows the whole picture, 1 has burned all of it.
// Used by the bag for the fire talisman's big picture (BagScreen.burnMaterial).
Shader "Game/UIBurn"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Progress ("Burned", Range(0, 1)) = 0
        _Ember ("Ember colour", Color) = (1, 0.45, 0.1, 1)
        _Char ("Scorch colour", Color) = (0.22, 0.11, 0.05, 1)
        _EmberWidth ("Ember width", Range(0.005, 0.2)) = 0.045
        _CharWidth ("Scorch width", Range(0.01, 0.4)) = 0.14
        _Ragged ("Front raggedness", Range(0, 0.8)) = 0.32
        _Flicker ("Ember flicker speed", Float) = 6

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            fixed4 _Color, _Ember, _Char;
            float _Progress, _EmberWidth, _CharWidth, _Ragged, _Flicker;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float hash (float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                // how far up this pixel is, broken up by noise so the front tears like paper
                float n = noise(i.uv * 7) * 0.6 + noise(i.uv * 23 + 3.1) * 0.4;
                float level = i.uv.y + (n - 0.5) * _Ragged;
                // the front sweeps from below the lowest pixel to above the highest one
                float span = 1 + _Ragged + _CharWidth;
                float front = -(_Ragged * 0.5 + _EmberWidth) + _Progress * span;
                float t = level - front;                       // < 0 burned, small > 0 scorched, large > 0 untouched
                float keep = smoothstep(-_EmberWidth * 0.35, 0, t);
                float scorch = 1 - smoothstep(0, _CharWidth, t);
                float flick = 0.65 + 0.35 * noise(i.uv * 40 + _Time.y * _Flicker);
                float ember = (1 - smoothstep(0, _EmberWidth, abs(t))) * flick;
                c.rgb = lerp(c.rgb, c.rgb * _Char.rgb * 2.2, scorch * 0.9);
                c.rgb += _Ember.rgb * ember * 1.6;
                c.a *= max(keep, ember * 0.9 * step(0.02, c.a));
                return saturate(c);
            }
            ENDCG
        }
    }
}
