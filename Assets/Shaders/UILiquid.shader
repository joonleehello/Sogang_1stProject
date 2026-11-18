// The healing gourd's liquid (Hud vessel). The Image's sprite is the gourd's inside mask; the liquid
// fills it from _Bottom up to a surface at _Level (0..1 of _Bottom.._Top in the picture's height).
// The surface moves: a slow standing wave all the time, plus _Slosh (kicked by drinking or a refill
// and decaying in script) that tilts and ripples it. Below the surface: a deep-to-light gradient,
// drifting caustic light and a bright meniscus line. Above it: faint glass so the empty part still
// reads. _Segments draws thin tick marks on the glass at each sip (2 sips: one mark at the middle).
Shader "Game/UILiquid"
{
    Properties
    {
        [PerRendererData] _MainTex ("Inside mask (alpha)", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Deep ("Deep colour", Color) = (0.55, 0.06, 0.08, 1)
        _Light ("Light colour", Color) = (0.98, 0.42, 0.32, 1)
        _Surface ("Surface line colour", Color) = (1, 0.88, 0.78, 1)
        _Glass ("Empty glass", Color) = (1, 1, 1, 0.07)
        _Level ("Level", Range(0, 1)) = 1
        _Bottom ("Bottom (uv y)", Range(0, 1)) = 0.06
        _Top ("Top (uv y)", Range(0, 1)) = 0.8
        _Wave ("Idle wave height", Range(0, 0.05)) = 0.008
        _Slosh ("Slosh", Range(-1, 1)) = 0
        _Segments ("Segments", Float) = 2
        _Time2 ("Time (script)", Float) = 0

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
            fixed4 _Color, _Deep, _Light, _Surface, _Glass;
            float _Level, _Bottom, _Top, _Wave, _Slosh, _Segments, _Time2;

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
                float inside = tex2D(_MainTex, i.uv).a;
                float t = _Time2;
                float x = i.uv.x - 0.5;
                float lvl = lerp(_Bottom, _Top, saturate(_Level));
                // idle standing wave + slosh: a tilt that swings with the slosh sign and faster ripples
                float wave = sin(x * 9 + t * 2.1) * _Wave + sin(x * 17 - t * 3.3) * _Wave * 0.5;
                float slosh = _Slosh * (x * 0.16 + sin(x * 22 - t * 9) * 0.012);
                float surface = lvl + wave + slosh;
                // nothing to draw at an empty gourd (no stray wave crests at the bottom)
                float any = step(0.002, _Level);
                float below = smoothstep(surface + 0.004, surface - 0.004, i.uv.y) * any;

                // liquid body: deep at the bottom, lighter up to the surface, drifting light
                float depth = saturate((surface - i.uv.y) / max(0.05, surface - _Bottom));
                fixed3 col = lerp(_Light.rgb, _Deep.rgb, pow(depth, 0.7));
                float caus = noise(float2(i.uv.x * 14 + t * 0.6, i.uv.y * 10 - t * 0.9)) * noise(float2(i.uv.x * 23 - t * 0.4, i.uv.y * 19 + t * 0.5));
                col += _Light.rgb * caus * 0.35 * (1 - depth * 0.6);
                // a soft lit side (the glass is lit from the upper left)
                col += 0.12 * smoothstep(0.15, -0.25, x) * (1 - depth);
                // meniscus: a bright line on the surface
                float men = exp(-pow((i.uv.y - surface) / 0.009, 2)) * any;
                col = lerp(col, _Surface.rgb, saturate(men * 0.9));

                fixed4 liquid = fixed4(col, 1);
                fixed4 glass = _Glass;
                // sip marks on the glass, from the bottom: k / segments of the way to the top
                float seg = max(1, _Segments);
                float mark = 0;
                for (int k = 1; k < 6; k++)
                {
                    if (k >= seg) break;
                    float my = lerp(_Bottom, _Top, k / seg);
                    mark = max(mark, exp(-pow((i.uv.y - my) / 0.004, 2)) * smoothstep(0.32, 0.18, abs(x)));
                }
                glass.a = saturate(glass.a + mark * 0.35);
                glass.rgb = lerp(glass.rgb, 1, mark);

                fixed4 c = lerp(glass, liquid, saturate(below + men * 0.6));
                c.a = max(c.a, mark * 0.3 * (1 - below)) * inside;
                c *= i.color;
                return c;
            }
            ENDCG
        }
    }
}
