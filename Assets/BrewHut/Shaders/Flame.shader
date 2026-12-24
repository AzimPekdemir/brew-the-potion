// Flamme: gelb unten, rot oben, Ränder und Spitze weich, bewegt sich leicht.
Shader "BrewThePotion/Flame"
{
    Properties
    {
        _Bottom ("Unten", Color) = (1, 0.76, 0.18, 1)
        _Mid ("Mitte", Color) = (1, 0.54, 0, 1)
        _Top ("Oben", Color) = (0.75, 0.1, 0, 1)
        _Intensity ("Helligkeit", Float) = 1.6
        _Wobble ("Flackern", Float) = 0.014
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
                float4 _Bottom;
                float4 _Mid;
                float4 _Top;
                float _Intensity;
                float _Wobble;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 viewWS : TEXCOORD2; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                float h = input.uv.y;
                float phase = ws.x * 37.0 + ws.z * 53.0;
                ws.x += sin(_Time.y * 9.0 + phase) * _Wobble * h;
                ws.z += cos(_Time.y * 7.3 + phase * 1.3) * _Wobble * h;
                ws.y += sin(_Time.y * 11.0 + phase * 0.7) * _Wobble * 1.5 * h * h;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewWS = GetWorldSpaceViewDir(ws);
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float h = saturate(i.uv.y);
                float3 col = h < 0.3 ? lerp(_Bottom.rgb, _Mid.rgb, h / 0.3) : lerp(_Mid.rgb, _Top.rgb, saturate((h - 0.3) / 0.7));
                float facing = abs(dot(normalize(i.normalWS), normalize(i.viewWS)));
                float alpha = pow(saturate(facing), 1.4) * (1.0 - h * h);
                return half4(col * _Intensity, alpha);
            }
            ENDHLSL
        }
    }
}
