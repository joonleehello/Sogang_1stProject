// UI picture of a sword whose lower blade gives off a faint glow, like light catching polished steel.
// Only the metal below _MetalTop (the guard and the blade, in the picture's UV) that is not strongly
// coloured is touched, so the red hilt wrap stays as painted. The glow starts at _GlowFrom along the
// blade (0 at the guard, 1 at the tip) and is full from _GlowTo on. Only about the top third of the
// blade is on screen in the pause menu (the rest runs off the bottom edge), hence the low range. It lifts the lighter strokes more than
// the dark ink, so the brush texture stays. Kept very soft on purpose: it should read as a sheen,
// not a light source. Used by the pause menu's sword.
Shader "Game/UIMetal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _MetalTop ("Metal starts below (uv.y)", Range(0, 1)) = 0.771
        _GlowFrom ("Glow starts at (0 guard .. 1 tip)", Range(0, 1)) = 0.05
        _GlowTo ("Glow full at", Range(0, 1)) = 0.36
        _Glow ("Glow strength", Range(0, 1)) = 0.12
        _GlowColor ("Glow colour", Color) = (0.93, 0.97, 1, 1)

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
            fixed4 _Color, _GlowColor;
            float _MetalTop, _GlowFrom, _GlowTo, _Glow;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));
                float sat = max(c.r, max(c.g, c.b)) - min(c.r, min(c.g, c.b));
                float metal = smoothstep(_MetalTop + 0.004, _MetalTop - 0.004, i.uv.y) * saturate(1 - sat * 4);
                float along = saturate((_MetalTop - i.uv.y) / max(_MetalTop, 0.001)); // 0 guard .. 1 tip
                float k = smoothstep(_GlowFrom, _GlowTo, along);
                // screen-style lift: brightens toward the glow colour without clipping the light washes flat
                float w = metal * k * _Glow * (0.4 + 0.6 * lum);
                c.rgb = 1 - (1 - c.rgb) * (1 - _GlowColor.rgb * w);
                return c * i.color;
            }
            ENDCG
        }
    }
}
