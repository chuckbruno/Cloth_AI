Shader "Custom/GoalNetProcedural"
{
    Properties
    {
        _CordColor ("Cord Color", Color) = (0.95, 0.96, 0.98, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.55, 0.60, 0.66, 1)
        _GridRepeatU ("Grid Repeat U", Float) = 3.0
        _GridRepeatV ("Grid Repeat V", Float) = 3.0
        _CordWidth ("Cord Half Width", Range(0.03, 0.25)) = 0.085
        _Cutoff ("Alpha Cutoff", Range(0.05, 0.95)) = 0.40
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CordColor;
                half4 _ShadowTint;
                float _GridRepeatU;
                float _GridRepeatV;
                float _CordWidth;
                float _Cutoff;
            CBUFFER_END

            void EvalNetCord(float2 uv, out float alpha, out float knotMask, out float braidShade)
            {
                float2 gridUV = uv * float2(_GridRepeatU, _GridRepeatV);
                float2 fw = max(fwidth(gridUV), 1e-4);
                float2 cell = abs(frac(gridUV) - 0.5);

                float halfW = _CordWidth;
                float covU = saturate((halfW * 2.0) / max(fw.x, halfW * 2.0));
                float covV = saturate((halfW * 2.0) / max(fw.y, halfW * 2.0));
                float wU = max(halfW, fw.x * 0.75);
                float wV = max(halfW, fw.y * 0.75);

                float lineU = (1.0 - smoothstep(wU - fw.x * 0.75, wU + fw.x * 0.75, cell.x)) * lerp(0.45, 1.0, covU);
                float lineV = (1.0 - smoothstep(wV - fw.y * 0.75, wV + fw.y * 0.75, cell.y)) * lerp(0.45, 1.0, covV);

                float knotR = max(halfW * 1.55, max(fw.x, fw.y) * 0.75);
                float knotDist = max(cell.x, cell.y);
                knotMask = (1.0 - smoothstep(knotR - max(fw.x, fw.y) * 0.5, knotR + max(fw.x, fw.y) * 0.5, knotDist)) * min(covU, covV);

                alpha = saturate(max(max(lineU, lineV), knotMask));
                float distToCord = min(cell.x, cell.y);
                float centerDist = saturate(distToCord / max(halfW, 1e-4));
                braidShade = lerp(1.0, 0.75, centerDist * centerDist);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float alpha, knotMask, braidShade;
                EvalNetCord(input.uv, alpha, knotMask, braidShade);
                if (alpha < 0.02) discard;

                float3 N = normalize(input.normalWS);
                if (!isFrontFace) N = -N;
                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));

                Light mainLight = GetMainLight();
                float ndl = dot(N, mainLight.direction);
                float wrapDiff = saturate((ndl + 0.45) / 1.45);
                float rim = pow(1.0 - saturate(abs(dot(N, V))), 2.0) * 0.25;

                half3 baseCol = _CordColor.rgb * braidShade;
                baseCol = lerp(baseCol, _CordColor.rgb * 1.05, knotMask * 0.35);

                half3 lit = baseCol * (
                    _ShadowTint.rgb * 0.55 +
                    mainLight.color * (wrapDiff * 0.75 + rim));

                lit = MixFog(lit, input.fogFactor);
                return half4(lit, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CordColor;
                half4 _ShadowTint;
                float _GridRepeatU;
                float _GridRepeatV;
                float _CordWidth;
                float _Cutoff;
            CBUFFER_END

            float3 _LightDirection;

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                output.uv = input.uv;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                float2 gridUV = input.uv * float2(_GridRepeatU, _GridRepeatV);
                float2 cell = abs(frac(gridUV) - 0.5);
                float distToCord = min(cell.x, cell.y);
                float alpha = 1.0 - smoothstep(_CordWidth - 0.01, _CordWidth + 0.01, distToCord);
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
