// Unlit vertex-colour shader for procedural meshes (hit effects, enemy gauges, overlays).
Shader "Ofuda/VertexColor"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                // mesh colours are written in sRGB (the palette hex values); convert in a linear project
                #if !defined(UNITY_COLORSPACE_GAMMA)
                float3 c = o.color.rgb;
                o.color.rgb = c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); // sRGB to linear
                #endif
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
}
