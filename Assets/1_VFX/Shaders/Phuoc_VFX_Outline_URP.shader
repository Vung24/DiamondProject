Shader "Phuoc_VFX_Outline"
{
    Properties
    {
        [HDR]_Color("Color", Color) = (1,1,1,1)
        _MainText("MainText", 2D) = "white" {}
        _Mask("Mask", 2D) = "white" {}

        [Toggle(_KEYWORD0_ON)]
        _Keyword0("Keyword 0", Float) = 1

        _Rotation("Rotation", Float) = 0
        _Xspeed("Xspeed", Float) = 0
        _Yspeed("Yspeed", Float) = 0
        _Contrast("Contrast", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Cull Off
        ZWrite Off
        ZTest LEqual

        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "ForwardUnlit"

            Tags
            {
                "LightMode" = "UniversalForward"
            }

            HLSLPROGRAM

            #pragma target 4.5

            #pragma vertex vert
            #pragma fragment frag

            #pragma shader_feature_local _KEYWORD0_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // ============================================================
            // Properties
            // ============================================================

            TEXTURE2D(_MainText);
            SAMPLER(sampler_MainText);

            TEXTURE2D(_Mask);
            SAMPLER(sampler_Mask);

            CBUFFER_START(UnityPerMaterial)

                float4 _Color;

                float _Rotation;
                float _Xspeed;
                float _Yspeed;
                float _Contrast;

                float4 _Mask_ST;

            CBUFFER_END


            // ============================================================
            // Vertex
            // ============================================================

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };


            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float4 color       : COLOR;
            };


            Varyings vert(Attributes input)
            {
                Varyings output;

                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(input.positionOS.xyz);

                output.positionHCS = positionInputs.positionCS;

                output.uv = input.uv;

                output.color = input.color;

                return output;
            }


            // ============================================================
            // Fragment
            // ============================================================

            half4 frag(Varyings input) : SV_Target
            {
                // --------------------------------------------------------
                // Original ASE:
                //
                // float4 appendResult97 =
                //     float4(_Xspeed, _Yspeed, 0, 0);
                //
                // --------------------------------------------------------

                float2 speed = float2(_Xspeed, _Yspeed);


                // --------------------------------------------------------
                // Rotation
                //
                // Original:
                //
                // (_Rotation - 0) * (6.28 - 0) / (1 - 0)
                //
                // then / 360
                // --------------------------------------------------------

                float angle =
                    ((_Rotation - 0.0) * (6.28 - 0.0)
                    / (1.0 - 0.0)) / 360.0;

                float cosAngle = cos(angle);
                float sinAngle = sin(angle);


                // --------------------------------------------------------
                // Rotate UV
                // --------------------------------------------------------

                float2 uv = input.uv;

                float2x2 rotationMatrix = float2x2(
                    cosAngle, -sinAngle,
                    sinAngle,  cosAngle
                );

                float2 rotatedUV =
                    mul(uv, rotationMatrix);


                // --------------------------------------------------------
                // Panner
                //
                // Original:
                //
                // 1.0 * _Time.y * speed + rotatedUV
                // --------------------------------------------------------

                float2 pannedUV =
                    _Time.y * speed + rotatedUV;


                // --------------------------------------------------------
                // Main Texture
                // --------------------------------------------------------

                float4 mainTex =
                    SAMPLE_TEXTURE2D(
                        _MainText,
                        sampler_MainText,
                        pannedUV
                    );


                // --------------------------------------------------------
                // Contrast
                //
                // Original:
                //
                // pow(mainTex, _Contrast)
                //
                // The original ASE Power node works on the texture color.
                // --------------------------------------------------------

                float4 contrastedTex =
                    pow(
                        max(mainTex, 0.0001),
                        _Contrast
                    );


                // --------------------------------------------------------
                // Emission / RGB
                //
                // Original:
                //
                // vertexColor
                //     * pow(MainText, Contrast)
                //     * Color
                // --------------------------------------------------------

                float3 finalColor =
                    input.color.rgb
                    * contrastedTex.rgb
                    * _Color.rgb;


                // --------------------------------------------------------
                // Keyword 0
                //
                // Original:
                //
                // ON  -> MainText Alpha
                // OFF -> MainText Red
                // --------------------------------------------------------

                float alphaSource;

                #ifdef _KEYWORD0_ON

                    alphaSource = mainTex.a;

                #else

                    alphaSource = mainTex.r;

                #endif


                // --------------------------------------------------------
                // Mask UV
                //
                // Original:
                //
                // uv * _Mask_ST.xy + _Mask_ST.zw
                // --------------------------------------------------------

                float2 maskUV =
                    input.uv * _Mask_ST.xy
                    + _Mask_ST.zw;


                // --------------------------------------------------------
                // Mask
                // --------------------------------------------------------

                float mask =
                    SAMPLE_TEXTURE2D(
                        _Mask,
                        sampler_Mask,
                        maskUV
                    ).r;


                // --------------------------------------------------------
                // Final Alpha
                //
                // Original:
                //
                // vertexColor.a
                // * Color.a
                // * alphaSource
                // * mask
                // --------------------------------------------------------

                float finalAlpha =
                    input.color.a
                    * _Color.a
                    * alphaSource
                    * mask;


                return half4(
                    finalColor,
                    finalAlpha
                );
            }

            ENDHLSL
        }
    }
}