Shader "DiamondPuzzle/Board Outline Gradient"
{
    Properties
    {
        _OuterShadowColor ("Outer Shadow", Color) = (0.42, 0.45, 0.61, 1)
        _OuterRimColor ("Outer Rim", Color) = (0.72, 0.80, 0.89, 1)
        _HighlightColor ("Highlight", Color) = (1, 1, 1, 1)
        _InnerBevelColor ("Inner Bevel", Color) = (0.58, 0.69, 0.77, 1)
        _ShadowColor ("Drop Shadow", Color) = (0.35, 0.31, 0.54, 0.28)
        [HideInInspector] _ShadowOnly ("Shadow Only", Float) = 0
        [HideInInspector] _ClipRect ("Clip Rect", Vector) = (-32767, -32767, 32767, 32767)
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Stencil
            {
                Ref [_Stencil]
                Comp [_StencilComp]
                Pass [_StencilOp]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
            }

            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask [_ColorMask]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 canvasPosition : TEXCOORD1;
            };

            fixed4 _OuterShadowColor;
            fixed4 _OuterRimColor;
            fixed4 _HighlightColor;
            fixed4 _InnerBevelColor;
            fixed4 _ShadowColor;
            float _ShadowOnly;
            float4 _ClipRect;

            v2f vert(appdata input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.canvasPosition = input.vertex.xy;
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float across = saturate(input.uv.y);
                if (_ShadowOnly > 0.5)
                {
                    float soft = smoothstep(0.0, 0.22, across)
                               * (1.0 - smoothstep(0.78, 1.0, across));
                    fixed4 shadow = fixed4(_ShadowColor.rgb, _ShadowColor.a * soft);
                    #ifdef UNITY_UI_CLIP_RECT
                    shadow.a *= UnityGet2DClipping(input.canvasPosition, _ClipRect);
                    #endif
                    return shadow;
                }

                fixed4 color;
                if (across < 0.20)
                {
                    float t = smoothstep(0.0, 0.20, across);
                    color = lerp(_OuterShadowColor, _OuterRimColor, t);
                }
                else if (across < 0.62)
                {
                    float t = smoothstep(0.20, 0.62, across);
                    color = lerp(_OuterRimColor, _HighlightColor, t);
                }
                else
                {
                    float t = smoothstep(0.62, 1.0, across);
                    color = lerp(_HighlightColor, _InnerBevelColor, t);
                }

                float antialias = max(fwidth(across) * 1.25, 0.002);
                float edge = smoothstep(0.0, antialias, across)
                           * (1.0 - smoothstep(1.0 - antialias, 1.0, across));
                color.a *= edge;
                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(input.canvasPosition, _ClipRect);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
