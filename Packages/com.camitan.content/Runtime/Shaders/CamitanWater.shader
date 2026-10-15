// Stylized sea surrounding the board: shallow-to-deep gradient around the island plus drifting glints.
Shader "Camitan/StylizedWater"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.36, 0.78, 0.82, 1)
        _DeepColor ("Deep Color", Color) = (0.08, 0.30, 0.52, 1)
        _ShallowRadius ("Shallow Radius", Float) = 4.6
        _ShallowFalloff ("Shallow Falloff", Float) = 7.0
        _GlintColor ("Glint Color", Color) = (0.85, 0.95, 1, 1)
        _GlintStrength ("Glint Strength", Range(0, 1)) = 0.22
        _WaveScale ("Wave Scale", Float) = 2.4
        _WaveSpeed ("Wave Speed", Float) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _ShallowRadius;
                float _ShallowFalloff;
                half4 _GlintColor;
                half _GlintStrength;
                float _WaveScale;
                float _WaveSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fogFactor : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                float t = _Time.y * _WaveSpeed;
                half depth = saturate((length(p) - _ShallowRadius) / max(_ShallowFalloff, 0.001));
                half3 color = lerp(_ShallowColor.rgb, _DeepColor.rgb, depth);

                // Long, thin crests drifting across the sea, broken up by a slower cross wave.
                float crest = sin(p.y * _WaveScale + sin(p.x * _WaveScale * 0.37 + t * 0.5) * 1.6 + t);
                float breakup = sin(p.x * _WaveScale * 0.53 - t * 0.8) * sin(p.y * _WaveScale * 0.21 + t * 0.3);
                half glint = smoothstep(0.93, 1.0, crest) * smoothstep(0.1, 0.6, breakup) * _GlintStrength;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half shadow = lerp(0.65h, 1.0h, mainLight.shadowAttenuation);
                color = color * shadow * (0.55h + 0.45h * mainLight.color) + _GlintColor.rgb * glint;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
