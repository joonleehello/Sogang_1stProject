// UI image that appears the way ink soaks into paper: the picture's alpha is read as ink density,
// and _Progress (0..1) is a rising waterline over it, so the densest ink shows first and the
// thin washes creep in last. The moving front is drawn a little darker, like the wet edge of a
// fresh bleed. Used by the pause menu's ink frame (PauseMenu.inkEdge).
Shader "Game/UIInkReveal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Ink (alpha = density)", 2D) = "white" {}
        _Color ("Tint", Color) = (0, 0, 0, 1)
        _Progress ("Progress", Range(0, 1)) = 1
        _Soft ("Front softness", Range(0.01, 0.5)) = 0.12
        _WetEdge ("Wet edge darkening", Range(0, 1)) = 0.35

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
            fixed4 _Color;
            float _Progress, _Soft, _WetEdge;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            // cheap value noise so the front breaks up instead of following the density exactly
            float hash (float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float ink = tex2D(_MainTex, i.uv).a;
                float n = noise(i.uv * 18) * 0.6 + noise(i.uv * 47) * 0.4;
                float level = ink + (n - 0.5) * 0.22;
                float edge = 1 - _Progress * (1 + _Soft);       // waterline: 1 hides all, below 0 shows all
                float shown = smoothstep(edge, edge + _Soft, level);
                float front = shown * (1 - shown) * 4;          // 1 on the moving edge, 0 behind and ahead of it
                fixed4 c = i.color;
                c.rgb *= 1 - front * _WetEdge;
                c.a *= ink * shown * (1 + front * _WetEdge * 0.6);
                return saturate(c);
            }
            ENDCG
        }
    }
}
