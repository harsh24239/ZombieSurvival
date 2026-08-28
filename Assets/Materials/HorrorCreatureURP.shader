Shader "ZombieSurvival/HorrorCreatureURP"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo / Base Map", 2D) = "white" {}
        [MainColor]   _BaseColor("Color Tint", Color) = (1, 1, 1, 1)

        [Toggle(_NORMALMAP)] _EnableNormalMap("Enable Normal Map", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Range(0.0, 3.0)) = 1.0

        [Toggle(_METALLICSPECGLOSSMAP)] _EnableMetallicMap("Enable Metallic/Roughness Map", Float) = 0.0
        _MetallicGlossMap("Metallic / Smoothness Map", 2D) = "white" {}
        _Metallic("Metallic Strength", Range(0.0, 1.0)) = 0.05
        _Smoothness("Smoothness / Glossiness", Range(0.0, 1.0)) = 0.35

        [Toggle(_OCCLUSIONMAP)] _EnableOcclusion("Enable Occlusion", Float) = 0.0
        _OcclusionMap("Occlusion Map (AO)", 2D) = "white" {}
        _OcclusionStrength("Occlusion Strength", Range(0.0, 1.0)) = 1.0

        [Toggle(_EMISSION)] _EnableEmission("Enable Emission / Glow", Float) = 0.0
        _EmissionMap("Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
        _PulseSpeed("Emission Pulse Speed", Range(0.0, 10.0)) = 0.0

        [Header(Horror Atmosphere Effects)]
        _RimColor("Horror Dread Rim Color", Color) = (0.2, 0.4, 0.6, 1.0)
        _RimPower("Rim Exponent Power", Range(0.5, 8.0)) = 3.5
        _RimIntensity("Rim Intensity", Range(0.0, 2.0)) = 0.35

        [HideInInspector] _Cull("__cull", Float) = 2.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
            "Queue" = "Geometry"
        }
        LOD 300

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment

            // Universal Pipeline keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            // Material keywords
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _METALLICSPECGLOSSMAP
            #pragma shader_feature_local _OCCLUSIONMAP
            #pragma shader_feature_local _EMISSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
                float4 tangentWS    : TEXCOORD2;
                float2 uv           : TEXCOORD3;
                float  fogFactor    : TEXCOORD4;
            };

            TEXTURE2D(_BaseMap);            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap);   SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_OcclusionMap);       SAMPLER(sampler_OcclusionMap);
            TEXTURE2D(_EmissionMap);        SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _EmissionColor;
                float4 _RimColor;
                float  _BumpScale;
                float  _Metallic;
                float  _Smoothness;
                float  _OcclusionStrength;
                float  _PulseSpeed;
                float  _RimPower;
                float  _RimIntensity;
                float  _Cull;
            CBUFFER_END

            Varyings LitPassVertex(Attributes input)
            {
                Varyings output = (Varyings)0;

                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput   = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.normalWS   = normalInput.normalWS;
                output.tangentWS  = float4(normalInput.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv         = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor  = ComputeFogFactor(vertexInput.positionCS.z);

                return output;
            }

            half4 LitPassFragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv;

                // Albedo
                half4 albedoAlpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
                half3 albedo = albedoAlpha.rgb;

                // Normal mapping
                #if defined(_NORMALMAP)
                    half4 normalSample = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv);
                    half3 normalTS     = UnpackNormalScale(normalSample, _BumpScale);

                    half3 bitangentWS = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
                    half3 normalWS    = normalize(TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangentWS, input.normalWS)));
                #else
                    half3 normalWS = normalize(input.normalWS);
                #endif

                // View Direction
                half3 viewDirWS = normalize(GetCameraPositionWS() - input.positionWS);

                // Metallic & Smoothness
                half metallic = _Metallic;
                half smoothness = _Smoothness;
                #if defined(_METALLICSPECGLOSSMAP)
                    half4 mgSample = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv);
                    metallic   *= mgSample.r;
                    smoothness *= mgSample.a;
                #endif

                // Occlusion (AO)
                half occlusion = 1.0;
                #if defined(_OCCLUSIONMAP)
                    half aoSample = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uv).g;
                    occlusion = lerp(1.0, aoSample, _OcclusionStrength);
                #endif

                // Emission
                half3 emission = half3(0, 0, 0);
                #if defined(_EMISSION)
                    half3 emissiveSample = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uv).rgb;
                    half pulse = 1.0;
                    if (_PulseSpeed > 0.01)
                    {
                        pulse = 0.6 + 0.4 * sin(_Time.y * _PulseSpeed);
                    }
                    emission = emissiveSample * _EmissionColor.rgb * pulse;
                #endif

                // Horror Rim Silhouette Effect
                half NdotV = saturate(dot(normalWS, viewDirWS));
                half rim = pow(1.0 - NdotV, _RimPower) * _RimIntensity;
                half3 rimLighting = rim * _RimColor.rgb;

                // URP Lighting Evaluation
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lightDirWS = normalize(mainLight.direction);
                half NdotL = saturate(dot(normalWS, lightDirWS));
                half3 directDiffuse = albedo * mainLight.color * (NdotL * mainLight.shadowAttenuation * mainLight.distanceAttenuation);

                // Specular reflection (Blinn-Phong approximation for monster wet skin/flesh)
                half3 halfVector = normalize(lightDirWS + viewDirWS);
                half NdotH = saturate(dot(normalWS, halfVector));
                half specularPower = exp2(10.0 * smoothness + 1.0);
                half3 directSpecular = pow(NdotH, specularPower) * smoothness * mainLight.color * (mainLight.shadowAttenuation * NdotL);

                // Ambient / Spherical Harmonics
                half3 ambient = SampleSH(normalWS) * albedo * occlusion;

                // Additional local lights (street lights, flashlight, muzzle flash)
                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, input.positionWS);
                    half3 addDirWS = normalize(addLight.direction);
                    half addNdotL = saturate(dot(normalWS, addDirWS));
                    half3 addAtten = addLight.color * (addNdotL * addLight.distanceAttenuation * addLight.shadowAttenuation);
                    directDiffuse += albedo * addAtten;

                    half3 addHalf = normalize(addDirWS + viewDirWS);
                    half addNdotH = saturate(dot(normalWS, addHalf));
                    directSpecular += pow(addNdotH, specularPower) * smoothness * addAtten;
                }
                #endif

                // Final Horror Composite
                half3 finalColor = directDiffuse + directSpecular + ambient + emission + rimLighting;

                // Apply Fog
                finalColor = MixFog(finalColor, input.fogFactor);

                return half4(finalColor, albedoAlpha.a);
            }
            ENDHLSL
        }

        // Shadow Caster Pass
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
            };

            float3 _LightDirection;

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS   = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    output.positionCS.z = min(output.positionCS.z, output.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    output.positionCS.z = max(output.positionCS.z, output.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
