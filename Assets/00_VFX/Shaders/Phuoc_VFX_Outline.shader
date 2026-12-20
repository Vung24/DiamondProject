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
        _Contrast("Contrast", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "UniversalForward"

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #pragma shader_feature_local _KEYWORD0_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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

            TEXTURE2D(_MainText);
            SAMPLER(sampler_MainText);

            TEXTURE2D(_Mask);
            SAMPLER(sampler_Mask);

            CBUFFER_START(UnityPerMaterial)

                float4 _Color;

                float4 _MainText_ST;
                float4 _Mask_ST;

                float _Rotation;
                float _Xspeed;
                float _Yspeed;
                float _Contrast;

            CBUFFER_END


            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);

                OUT.uv = IN.uv;

                OUT.color = IN.color;

                return OUT;
            }


            half4 frag(Varyings IN) : SV_Target
            {
                // --------------------------------------------------
                // UV
                // --------------------------------------------------

                float2 uv = IN.uv;


                // --------------------------------------------------
                // Rotation
                // Original ASE logic:
                //
                // Rotation -> remap 0..1 to 0..6.28
                // then divide by 360
                // --------------------------------------------------

                float angle = (_Rotation * 6.28) / 360.0;

                float s = sin(angle);
                float c = cos(angle);

                float2x2 rotationMatrix =
                    float2x2(
                        c, -s,
                        s,  c
                    );

                float2 rotatedUV =
                    mul(uv, rotationMatrix);


                // --------------------------------------------------
                // Panner
                // --------------------------------------------------

                float2 speed = float2(_Xspeed, _Yspeed);

                float2 pannedUV =
                    rotatedUV + (_Time.y * speed);


                // --------------------------------------------------
                // Main Texture
                // --------------------------------------------------

                float4 mainTex =
                    SAMPLE_TEXTURE2D(
                        _MainText,
                        sampler_MainText,
                        pannedUV
                    );


                // --------------------------------------------------
                // Contrast / Power
                // Original:
                //
                // pow(MainText, Contrast)
                // --------------------------------------------------

                float4 contrastValue =
                    pow(
                        max(mainTex, 0.0001),
                        _Contrast
                    );


                // --------------------------------------------------
                // Color
                // Original:
                //
                // VertexColor * pow(MainText, Contrast) * Color
                // --------------------------------------------------

                float3 emission =
                    IN.color.rgb *
                    contrastValue.rgb *
                    _Color.rgb;


                // --------------------------------------------------
                // Keyword 0
                //
                // ON  = MainText Alpha
                // OFF = MainText Red
                // --------------------------------------------------

                #ifdef _KEYWORD0_ON

                    float mainAlpha = mainTex.a;

                #else

                    float mainAlpha = mainTex.r;

                #endif


                // --------------------------------------------------
                // Mask
                // --------------------------------------------------

                float2 maskUV =
                    IN.uv * _Mask_ST.xy +
                    _Mask_ST.zw;

                float mask =
                    SAMPLE_TEXTURE2D(
                        _Mask,
                        sampler_Mask,
                        maskUV
                    ).r;


                // --------------------------------------------------
                // Final Alpha
                //
                // Vertex Alpha
                // × Color Alpha
                // × Main Alpha/Red
                // × Mask Red
                // --------------------------------------------------

                float alpha =
                    IN.color.a *
                    _Color.a *
                    mainAlpha *
                    mask;


                return half4(emission, alpha);
            }

            ENDHLSL
        }
    }
}