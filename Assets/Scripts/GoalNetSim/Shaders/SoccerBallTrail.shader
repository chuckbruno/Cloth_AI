Shader "Custom/SoccerBallTrail"
{
    Properties
    {
        _CoreBoost ("Core Brightness Boost", Range(1.0, 3.0)) = 1.65
        _EdgeSoftness ("Edge Feather", Range(0.1, 1.0)) = 0.75
        _FlowSpeed ("Slipstream Flow Speed", Float) = 12.0
        _IsVortex ("Vortex Filament Mode", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "IgnoreProjector" = "True"
        }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "ForwardTrail"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                float  fogFactor  : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float _CoreBoost;
                float _EdgeSoftness;
                float _FlowSpeed;
                float _IsVortex;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.color = input.color;
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Cross-ribbon coordinate: 0 at center spine, 1 at outer edges
                float crossDist = abs(input.uv.y * 2.0 - 1.0);
                float along = input.uv.x;

                // Smooth aerodynamic body envelope + incandescent white-hot center core
                float body = pow(saturate(1.0 - crossDist), _EdgeSoftness * 1.35 + 0.35);
                float core = pow(saturate(1.0 - crossDist), 4.8);

                // Subtle rim vortex highlights near 72% ribbon width (gives broadcast Hawk-Eye 3D tube feel)
                float rimLine = exp(-pow((crossDist - 0.70) / 0.11, 2.0)) * 0.42 * (1.0 - _IsVortex);

                // Animated slipstream energy shimmer along trajectory
                float stream1 = 0.88 + 0.12 * sin(along * 26.0 - _Time.y * _FlowSpeed);
                float stream2 = 0.92 + 0.08 * cos(along * 43.0 - _Time.y * (_FlowSpeed * 1.45) + crossDist * 3.0);
                float shimmer = stream1 * stream2;

                // Blend saturated speed color on body with luminous hot-white core
                half3 baseCol = input.color.rgb;
                half3 hotCoreCol = lerp(baseCol * _CoreBoost, half3(1.0, 0.99, 0.96), 0.72);
                half3 finalRgb = lerp(baseCol, hotCoreCol, saturate(core * 1.15 + rimLine * 0.45)) * shimmer;

                float alpha = saturate((body * 0.78 + core * 0.42 + rimLine) * input.color.a);
                if (alpha < 0.004) discard;

                finalRgb = MixFog(finalRgb, input.fogFactor);
                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
}
