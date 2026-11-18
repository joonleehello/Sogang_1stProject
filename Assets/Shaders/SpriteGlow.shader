// Soft halo around a sprite's silhouette, drawn by a copy of the sprite placed just behind it
// (InteractPrompt highlights what F would use). The quad is grown by _Expand around the sprite's
// centre so the halo is not cut at the picture's edge; the uv grows with it and samples outside the
// sprite's own rect (_UVRect) count as empty. The halo is the widest alpha found in a ring of taps
// at _Radius texels, minus the sprite itself, so only the outside glows. Additive.
Shader "Game/SpriteGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _GlowColor ("Glow", Color) = (1, 0.85, 0.55, 1)
        _Radius ("Radius (texels)", Float) = 12
        _Expand ("Quad growth", Float) = 1.2
        _Center ("Sprite centre (local)", Vector) = (0, 0, 0, 0)
        _UVRect ("Sprite uv rect", Vector) = (0, 0, 1, 1)
        _ClipBottom ("No halo below (local y)", Float) = -1000
        _ClipFade ("Fade-in height above it", Float) = 0.2
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float ly : TEXCOORD1; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _GlowColor;
            float _Radius, _Expand;
            float4 _Center, _UVRect;
            float _ClipBottom, _ClipFade;

            v2f vert (appdata v)
            {
                v2f o;
                float4 p = v.vertex;
                p.xy = _Center.xy + (p.xy - _Center.xy) * _Expand;
                o.pos = UnityObjectToClipPos(p);
                o.ly = p.y;
                float2 uc = (_UVRect.xy + _UVRect.zw) * 0.5;
                o.uv = uc + (v.uv - uc) * _Expand;
                o.color = v.color * _GlowColor;
                return o;
            }

            float A (float2 uv)
            {
                float inside = step(_UVRect.x, uv.x) * step(uv.x, _UVRect.z) * step(_UVRect.y, uv.y) * step(uv.y, _UVRect.w);
                return tex2D(_MainTex, uv).a * inside;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy * _Radius;
                float far = 0, near = 0;
                [unroll] for (int k = 0; k < 16; k++)
                {
                    float an = k * 0.3926991;
                    float2 d = float2(cos(an), sin(an));
                    far = max(far, A(i.uv + d * t));
                    near = max(near, A(i.uv + d * t * 0.5));
                }
                float self = A(i.uv);
                float halo = saturate(far * 0.55 + near * 0.6) * (1 - self);
                fixed4 c = i.color;
                c.a *= halo * smoothstep(_ClipBottom, _ClipBottom + _ClipFade, i.ly);
                return c;
            }
            ENDCG
        }
    }
}
