Shader "FC26StadiumAdBoardsPro/FC26AdBoardHardwarePBR"
{
    Properties
    {
        [Header(Cabinet Cushion Chassis and Steel Strut Colors)]
        _TopPadColor ("Top Safety Rubber Cushion Color (Vert R)", Color) = (0.11, 0.12, 0.14, 1)
        _CabinetFrameColor ("Anodized Aluminium Chassis Color (Vert G)", Color) = (0.065, 0.072, 0.085, 1)
        _SteelStrutColor ("Rear Galvanized Steel AFrame Color (Vert B)", Color) = (0.22, 0.24, 0.27, 1)
        _SafetyAccentColor ("Top Pad Accent Stripe Color (Vert A)", Color) = (0.88, 0.91, 0.95, 1)

        [Header(Surface Micro Grain and Roughness)]
        [Normal] _MicroNormalMap ("Hardware Brushed Micro Normal", 2D) = "bump" {}
        _MicroNormalScale ("Micro Normal Strength", Range(0.0, 1.5)) = 0.55
        _MicroTiling ("Micro Normal Tiling", Float) = 6.0
        _TopPadSmoothness ("Rubber Cushion Smoothness", Range(0.05, 0.7)) = 0.34
        _CabinetSmoothness ("Aluminium Chassis Smoothness", Range(0.1, 0.85)) = 0.52
        _SteelSmoothness ("Steel Strut Smoothness", Range(0.1, 0.9)) = 0.64
        _SteelMetallic ("Steel Strut Metallic", Range(0.0, 1.0)) = 0.72
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex HardwareVert
            #pragma fragment HardwareFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MicroNormalMap); SAMPLER(sampler_MicroNormalMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _TopPadColor;
                half4 _CabinetFrameColor;
                half4 _SteelStrutColor;
                half4 _SafetyAccentColor;

                float _MicroNormalScale;
                float _MicroTiling;
                float _TopPadSmoothness;
                float _CabinetSmoothness;
                float _SteelSmoothness;
                float _SteelMetallic;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR; // r=TopPad, g=Chassis, b=SteelStrut, a=AccentTrim
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                half4  matWeights : COLOR;
                float  fogFactor  : TEXCOORD4;
            };

            Varyings HardwareVert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.normalWS = normInputs.normalWS;
                o.tangentWS = float4(normInputs.tangentWS, input.tangentOS.w);
                o.uv = input.uv;
                o.matWeights = input.color;
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            half4 HardwareFrag(Varyings input) : SV_Target
            {
                half4 w = input.matWeights;
                float sumW = max(w.r + w.g + w.b, 1e-4);
                w.rgb /= sumW;

                half3 baseCol = _TopPadColor.rgb * w.r
                              + _CabinetFrameColor.rgb * w.g
                              + _SteelStrutColor.rgb * w.b;
                baseCol = lerp(baseCol, _SafetyAccentColor.rgb, saturate(w.a));

                float smoothness = _TopPadSmoothness * w.r
                                 + _CabinetSmoothness * w.g
                                 + _SteelSmoothness * w.b;
                float metallic = 0.05 * w.r + 0.45 * w.g + _SteelMetallic * w.b;
                metallic = lerp(metallic, 0.12, saturate(w.a));

                float3 N_up = normalize(input.normalWS);
                float3 T_ws = normalize(input.tangentWS.xyz);
                float3 B_ws = normalize(cross(N_up, T_ws) * input.tangentWS.w);

                float camDist = distance(_WorldSpaceCameraPos, input.positionWS);
                float normFade = 1.0 - smoothstep(6.0, 22.0, camDist);
                float3 tsN = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_MicroNormalMap, sampler_MicroNormalMap, input.uv * _MicroTiling),
                    _MicroNormalScale * normFade);
                float3 N = normalize(T_ws * tsN.x + B_ws * tsN.y + N_up * tsN.z);
                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));

                float ao = 1.0;

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));

                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float ndl = saturate(dot(N, L));
                float ndv = max(saturate(dot(N, V)), 1e-4);
                float ndh = max(saturate(dot(N, H)), 1e-4);

                half3 diffuseCol = baseCol * (1.0 - metallic * 0.82);
                half3 specTint = lerp(half3(0.04, 0.04, 0.04), baseCol, metallic);
                float fresnel = pow(max(1.0 - ndv, 1e-4), 4.0);
                half3 F = specTint + (1.0 - specTint) * (fresnel * smoothness * 0.65);

                float specExp = exp2(lerp(2.5, 9.5, smoothness));
                float specTerm = pow(ndh, specExp) * smoothness * (0.45 + metallic * 0.95);

                half3 sh = max(SampleSH(N), half3(0.20, 0.23, 0.27));
                half3 ambient = (diffuseCol * sh + F * sh * 0.65) * ao;
                half3 direct = (diffuseCol * ndl + specTint * specTerm) * mainLight.color * (mainLight.shadowAttenuation * mainLight.distanceAttenuation);

                half3 finalCol = max(MixFog(ambient + direct, input.fogFactor), half3(0.0, 0.0, 0.0));
                return half4(finalCol, 1.0);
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

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            CBUFFER_START(UnityPerMaterial)
                half4 _TopPadColor;
                half4 _CabinetFrameColor;
                half4 _SteelStrutColor;
                half4 _SafetyAccentColor;

                float _MicroNormalScale;
                float _MicroTiling;
                float _TopPadSmoothness;
                float _CabinetSmoothness;
                float _SteelSmoothness;
                float _SteelMetallic;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - posWS);
                #else
                float3 lightDir = _LightDirection;
                #endif

                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDir));
                #if UNITY_REVERSED_Z
                posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = posCS;
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopPadColor;
                half4 _CabinetFrameColor;
                half4 _SteelStrutColor;
                half4 _SafetyAccentColor;

                float _MicroNormalScale;
                float _MicroTiling;
                float _TopPadSmoothness;
                float _CabinetSmoothness;
                float _SteelSmoothness;
                float _SteelMetallic;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
