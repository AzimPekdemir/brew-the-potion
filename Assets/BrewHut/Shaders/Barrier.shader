// Magische Barriere im Turm: aufsteigende Schlieren, unten dichter, sonst fast durchsichtig.
Shader "BrewThePotion/Barrier"
{
    Properties
    {
        _Color ("Farbe", Color) = (0.41, 0.72, 1, 1)
        _Intensity ("Helligkeit", Float) = 1.2
        _Height ("Höhe", Float) = 3.3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _Height;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.ws);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float along = i.ws.z, up = i.ws.y;
                float n = Noise(float2(along * 6.0, up * 0.9 - _Time.y * 0.9)) * 0.65
                        + Noise(float2(along * 15.0 + 3.1, up * 1.8 - _Time.y * 1.7)) * 0.35;
                float streak = pow(saturate((n - 0.52) * 2.4), 1.5);
                float fade = saturate(1.0 - up / _Height);
                float alpha = fade * (0.035 + 0.55 * streak);
                return half4(_Color.rgb * _Intensity, alpha);
            }
            ENDHLSL
        }
    }
}
