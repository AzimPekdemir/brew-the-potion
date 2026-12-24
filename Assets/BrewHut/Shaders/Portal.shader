// Portalfläche: zwei gegeneinander drehende Lagen des Wirbelbilds, leuchtet von selbst.
Shader "BrewThePotion/Portal"
{
    Properties
    {
        _BaseMap ("Wirbel", 2D) = "black" {}
        _Intensity ("Helligkeit", Float) = 1.3
        _Speed ("Drehung", Float) = 0.6
    }
    SubShader
    {
        // In der Transparent-Warteschlange, damit kein Tiefen-Vorpass nötig ist; gezeichnet wird deckend
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Transparent-20" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Intensity;
                float _Speed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            float2 Turn(float2 p, float angle)
            {
                float s, c;
                sincos(angle, s, c);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float t = _Time.y * _Speed;
                half3 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, Turn(p, t) + 0.5).rgb;
                half3 b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, Turn(p * 1.4, t * 1.8 + 2.1) + 0.5).rgb;
                half pulse = 1.0 + 0.08 * sin(_Time.y * 2.3);
                return half4((a * 0.85 + b * b * 0.6) * (_Intensity * pulse), 1);
            }
            ENDHLSL
        }
    }
}
