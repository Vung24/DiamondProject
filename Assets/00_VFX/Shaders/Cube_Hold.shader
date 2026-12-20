Shader "Phuoc_VFX/URP/Sprite_ColorPulse"
{
    Properties
    {
        [PerRendererData]
        _MainTex ("Sprite Texture", 2D) = "white" {}

        _Color ("Sprite Color", Color) = (1,1,1,1)

        _MinBrightness ("Min Brightness", Range(0,1)) = 0.15
        _MaxBrightness ("Max Brightness", Range(0,3)) = 1.0

        _BlinkSpeed ("Blink Speed", Range(0,10)) = 2.0

        _GlowStrength ("Glow Strength", Range(0,5)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Name "SpriteColorPulse"

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // =========================================================
            // STRUCT
            // =========================================================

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


            // =========================================================
            // TEXTURE
            // =========================================================

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);


            // =========================================================
            // MATERIAL
            // =========================================================

            CBUFFER_START(UnityPerMaterial)

                float4 _Color;

                float _MinBrightness;
                float _MaxBrightness;

                float _BlinkSpeed;
                float _GlowStrength;

            CBUFFER_END


            // =========================================================
            // VERTEX
            // =========================================================

            Varyings vert(Attributes input)
            {
                Varyings output;

                output.positionHCS =
                    TransformObjectToHClip(
                        input.positionOS.xyz
                    );

                output.uv = input.uv;

                output.color =
                    input.color * _Color;

                return output;
            }


            // =========================================================
            // FRAGMENT
            // =========================================================

            half4 frag(Varyings input) : SV_Target
            {
                // -----------------------------------------------------
                // ORIGINAL SPRITE COLOR
                // -----------------------------------------------------

                half4 tex =
                    SAMPLE_TEXTURE2D(
                        _MainTex,
                        sampler_MainTex,
                        input.uv
                    );

                half4 originalColor =
                    tex * input.color;


                // -----------------------------------------------------
                // LOOP
                // -----------------------------------------------------

                float pulse =
                    sin(_Time.y * _BlinkSpeed);

                // -1 ~ 1
                // ↓
                // 0 ~ 1

                pulse =
                    pulse * 0.5 + 0.5;


                // -----------------------------------------------------
                // BRIGHTNESS
                // -----------------------------------------------------

                float brightness =
                    lerp(
                        _MinBrightness,
                        _MaxBrightness,
                        pulse
                    );


                // -----------------------------------------------------
                // MULTIPLY COLOR
                // -----------------------------------------------------

                // Quan trọng:
                //
                // Color gốc × Brightness
                //
                // Đỏ  → đỏ đậm → đỏ sáng
                // Xanh → xanh đậm → xanh sáng
                // Vàng → vàng đậm → vàng sáng
                //
                // Không đổi Hue.

                half3 finalColor =
                    originalColor.rgb * brightness;


                // -----------------------------------------------------
                // OPTIONAL GLOW
                // -----------------------------------------------------

                // Glow cũng lấy chính màu của texture.
                // Không thêm màu trắng.

                half3 glow =
                    originalColor.rgb
                    * _GlowStrength
                    * pulse;

                finalColor += glow;


                // -----------------------------------------------------
                // OUTPUT
                // -----------------------------------------------------

                return half4(
                    finalColor,
                    originalColor.a
                );
            }

            ENDHLSL
        }
    }
}