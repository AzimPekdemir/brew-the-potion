// Nebelschwaden über dem Moor: eine stehende Fläche, unten dicht, oben und an den Seiten auslaufend.
Shader "BrewThePotion/Mist"
{
    Properties
    {
        _Color ("Farbe", Color) = (0.53, 0.69, 0.6, 1)
        _Density ("Dichte", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Density;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.uv = input.uv;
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
                float along = (i.ws.x + i.ws.z) * 0.35, up = i.ws.y;
                float n = Noise(float2(along + _Time.y * 0.08, up * 1.1)) * 0.65
                        + Noise(float2(along * 2.4 - _Time.y * 0.13, up * 2.3 + 5.0)) * 0.35;
                float side = saturate(min(i.uv.x, 1.0 - i.uv.x) * 4.0);
                float low = saturate(1.0 - i.uv.y);
                float alpha = side * low * low * saturate(n * 1.6 - 0.2) * _Density;
                return half4(_Color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
