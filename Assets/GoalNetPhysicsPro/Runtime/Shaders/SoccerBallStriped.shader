Shader "GoalNetPhysicsPro/SoccerBallStriped"
{
    Properties
    {
        _BaseWhite ("Base Leather Color", Color) = (0.97, 0.98, 0.99, 1)
        _StripePrimary ("Primary Stripe Color (Blue)", Color) = (0.05, 0.28, 0.72, 1)
        _StripeAccent ("Accent Stripe Color (Orange)", Color) = (0.98, 0.34, 0.08, 1)
        _SeamColor ("Seam Line Color", Color) = (0.14, 0.16, 0.20, 1)
        _StripeWidth ("Main Band Width", Range(0.05, 0.35)) = 0.17
        _Smoothness ("Smoothness", Range(0.05, 0.95)) = 0.62
    }

    // =========================================================================
    // SubShader 1: Universal Render Pipeline (URP, SRP Batcher Compatible)
    // =========================================================================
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
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 dirOS      : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseWhite;
                half4 _StripePrimary;
                half4 _StripeAccent;
                half4 _SeamColor;
                float _StripeWidth;
                float _Smoothness;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.dirOS = input.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dirOS);
                float aa = max(0.006, fwidth(d.x) + fwidth(d.y) + fwidth(d.z));

                float bandY = 1.0 - smoothstep(_StripeWidth - aa, _StripeWidth + aa, abs(d.y));
                float bandX = 1.0 - smoothstep(_StripeWidth * 0.85 - aa, _StripeWidth * 0.85 + aa, abs(d.x));
                float diagWave = abs(d.z + 0.38 * sin(d.x * 4.5));
                float bandDiag = 1.0 - smoothstep(_StripeWidth * 0.78 - aa, _StripeWidth * 0.78 + aa, diagWave);
                float polarCap = smoothstep(0.84 - aa, 0.84 + aa, abs(d.z));

                half3 albedo = _BaseWhite.rgb;
                albedo = lerp(albedo, _StripePrimary.rgb, saturate(max(bandY, bandX * 0.92)));
                albedo = lerp(albedo, _StripeAccent.rgb, saturate(max(bandDiag * (1.0 - 0.5 * bandY), polarCap)));

                float seam1 = 1.0 - smoothstep(0.0, aa * 1.4, abs(abs(d.y) - _StripeWidth));
                float seam2 = 1.0 - smoothstep(0.0, aa * 1.4, abs(abs(d.x) - _StripeWidth * 0.85));
                float seam3 = 1.0 - smoothstep(0.0, aa * 1.4, abs(diagWave - _StripeWidth * 0.78));
                float seam = saturate(max(seam1, max(seam2, seam3)));
                albedo = lerp(albedo, _SeamColor.rgb, seam * 0.75);

                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                float wrapDiff = saturate(dot(N, L) * 0.75 + 0.25);
                half3 ambient = lerp(half3(0.28, 0.32, 0.30), half3(0.55, 0.62, 0.72), N.y * 0.5 + 0.5);
                float specPow = exp2(4.0 + _Smoothness * 6.0);
                float spec = pow(saturate(dot(N, H)), specPow) * (_Smoothness * 0.65) * (1.0 - seam * 0.8);

                half3 color = albedo * (ambient + mainLight.color * wrapDiff * 0.92) + mainLight.color * spec;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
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
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseWhite;
                half4 _StripePrimary;
                half4 _StripeAccent;
                half4 _SeamColor;
                float _StripeWidth;
                float _Smoothness;
            CBUFFER_END

            float3 _LightDirection;

            Varyings ShadowVert(Attributes input)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                return o;
            }
            half4 ShadowFrag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }

    // =========================================================================
    // SubShader 2: Built-in Render Pipeline Fallback
    // =========================================================================
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            fixed4 _BaseWhite, _StripePrimary, _StripeAccent, _SeamColor;
            float _StripeWidth, _Smoothness;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 worldNrm : TEXCOORD1;
                float3 dirOS : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNrm = UnityObjectToWorldNormal(v.normal);
                o.dirOS = v.vertex.xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dirOS);
                float aa = max(0.006, fwidth(d.x) + fwidth(d.y) + fwidth(d.z));
                float bandY = 1.0 - smoothstep(_StripeWidth - aa, _StripeWidth + aa, abs(d.y));
                float bandX = 1.0 - smoothstep(_StripeWidth * 0.85 - aa, _StripeWidth * 0.85 + aa, abs(d.x));
                float diagWave = abs(d.z + 0.38 * sin(d.x * 4.5));
                float bandDiag = 1.0 - smoothstep(_StripeWidth * 0.78 - aa, _StripeWidth * 0.78 + aa, diagWave);
                float polarCap = smoothstep(0.84 - aa, 0.84 + aa, abs(d.z));

                float3 albedo = _BaseWhite.rgb;
                albedo = lerp(albedo, _StripePrimary.rgb, saturate(max(bandY, bandX * 0.92)));
                albedo = lerp(albedo, _StripeAccent.rgb, saturate(max(bandDiag * (1.0 - 0.5 * bandY), polarCap)));

                float3 N = normalize(i.worldNrm);
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 H = normalize(L + V);
                float wrapDiff = saturate(dot(N, L) * 0.75 + 0.25);
                float spec = pow(saturate(dot(N, H)), exp2(4.0 + _Smoothness * 6.0)) * (_Smoothness * 0.65);
                float3 col = albedo * (0.40 + _LightColor0.rgb * wrapDiff * 0.90) + _LightColor0.rgb * spec;
                UNITY_APPLY_FOG(i.fogCoord, col);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
