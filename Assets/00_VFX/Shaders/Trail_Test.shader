Shader "New Amplify Shader"
{
    Properties
    {
        _MainTexture("MainTexture", 2D) = "white" {}

        [HDR]
        _Color1("Color 1", Color) = (1,0,0.4404335,1)

        _DissolveSpeed("DissolveSpeed", Vector) = (-0.5,0,0,0)

        [HDR]
        _Color2("Color 2", Color) = (0,0.7764707,1,1)

        _MainTexSpeed("MainTexSpeed", Vector) = (-1,0,0,0)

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
            // TEXTURES
            // =========================================================

            TEXTURE2D(_MainTexture);
            SAMPLER(sampler_MainTexture);


            // =========================================================
            // MATERIAL PROPERTIES
            // =========================================================

            CBUFFER_START(UnityPerMaterial)

                float4 _MainTexture_ST;

                float4 _Color1;
                float4 _Color2;

                float4 _DissolveSpeed;
                float4 _MainTexSpeed;

                float _Contrast;

            CBUFFER_END


            // =========================================================
            // VERTEX
            // =========================================================

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                OUT.positionHCS =
                    TransformObjectToHClip(IN.positionOS.xyz);

                OUT.uv = IN.uv;

                OUT.color = IN.color;

                return OUT;
            }


            // =========================================================
            // RANDOM
            // =========================================================

            float noise_randomValue(float2 uv)
            {
                return frac(
                    sin(
                        dot(
                            uv,
                            float2(12.9898, 78.233)
                        )
                    ) * 43758.5453
                );
            }


            // =========================================================
            // INTERPOLATE
            // =========================================================

            float noise_interpolate(
                float a,
                float b,
                float t
            )
            {
                return (1.0 - t) * a + (t * b);
            }


            // =========================================================
            // VALUE NOISE
            // =========================================================

            float valueNoise(float2 uv)
            {
                float2 i = floor(uv);
                float2 f = frac(uv);

                f = f * f * (3.0 - 2.0 * f);

                float2 c0 = i + float2(0.0, 0.0);
                float2 c1 = i + float2(1.0, 0.0);
                float2 c2 = i + float2(0.0, 1.0);
                float2 c3 = i + float2(1.0, 1.0);

                float r0 = noise_randomValue(c0);
                float r1 = noise_randomValue(c1);
                float r2 = noise_randomValue(c2);
                float r3 = noise_randomValue(c3);

                float bottomOfGrid =
                    noise_interpolate(
                        r0,
                        r1,
                        f.x
                    );

                float topOfGrid =
                    noise_interpolate(
                        r2,
                        r3,
                        f.x
                    );

                float t =
                    noise_interpolate(
                        bottomOfGrid,
                        topOfGrid,
                        f.y
                    );

                return t;
            }


            // =========================================================
            // SIMPLE NOISE
            // Same 3 octave setup as original ASE shader
            // =========================================================

            float SimpleNoise(float2 UV)
            {
                float t = 0.0;

                // Octave 0
                float freq = pow(2.0, 0.0);
                float amp = pow(0.5, 3.0);

                t += valueNoise(UV / freq) * amp;


                // Octave 1
                freq = pow(2.0, 1.0);
                amp = pow(0.5, 2.0);

                t += valueNoise(UV / freq) * amp;


                // Octave 2
                freq = pow(2.0, 2.0);
                amp = pow(0.5, 1.0);

                t += valueNoise(UV / freq) * amp;


                return t;
            }


            // =========================================================
            // FRAGMENT
            // =========================================================

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;


                // =====================================================
                // COLOR GRADIENT
                //
                // Lerp Color1 -> Color2
                // based on UV.x
                // =====================================================

                float3 gradientColor =
                    lerp(
                        _Color1.rgb,
                        _Color2.rgb,
                        uv.x
                    );


                // =====================================================
                // DISSOLVE UV
                //
                // Original:
                //
                // UV * 1
                // + Time * DissolveSpeed
                // then * 25
                // =====================================================

                float2 dissolveUV =
                    (
                        uv +
                        (_Time.y * _DissolveSpeed.xy)
                    ) * 25.0;


                // =====================================================
                // SIMPLE NOISE
                // =====================================================

                float simpleNoise =
                    SimpleNoise(dissolveUV);


                // =====================================================
                // VERTICAL DISSOLVE SHAPE
                //
                // Original:
                //
                // (1 - UV.y * 1.32)
                // *
                // (1 - UV.y * 4.19)
                // =====================================================

                float verticalShape =
                    (1.0 - (uv.y * 1.32)) *
                    (1.0 - (uv.y * 4.19));


                // =====================================================
                // DISSOLVE
                //
                // simpleNoise
                // -
                // verticalShape
                // =====================================================

                float dissolve =
                    simpleNoise -
                    verticalShape;


                // =====================================================
                // MAIN TEXTURE UV
                // =====================================================

                float2 mainTexUV =
                    uv +
                    (_Time.y * _MainTexSpeed.xy);


                // =====================================================
                // MAIN TEXTURE
                // =====================================================

                float4 mainTexture =
                    SAMPLE_TEXTURE2D(
                        _MainTexture,
                        sampler_MainTexture,
                        mainTexUV
                    );


                // =====================================================
                // CONTRAST
                //
                // Original:
                //
                // pow(MainTexture, Contrast)
                // =====================================================

                float4 contrastTexture =
                    pow(
                        max(mainTexture, 0.0001),
                        _Contrast
                    );


                // =====================================================
                // FINAL OUTPUT
                //
                // dissolve * texture
                // =====================================================

                float4 output =
                    dissolve *
                    contrastTexture;


                // =====================================================
                // EMISSION / RGB
                //
                // Gradient Color * Output
                // =====================================================

                float3 finalColor =
                    gradientColor *
                    output.rgb;


                // =====================================================
                // ALPHA
                //
                // clamp(output, 0, 1).r
                // =====================================================

                float alpha =
                    saturate(output.r);


                return half4(
                    finalColor,
                    alpha
                );
            }

            ENDHLSL
        }
    }
}