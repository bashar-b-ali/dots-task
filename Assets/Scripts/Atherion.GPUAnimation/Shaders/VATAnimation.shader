Shader "Atherion/VATAnimation"
{
    Properties
    {
        [Header(Base Textures)]
        _BaseMap ("Base Map (Albedo)", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)

        [Header(VAT Animation)]
        _PositionTex ("Position Texture (VAT)", 2D) = "black" {}
        _NormalTex ("Normal Texture (VAT)", 2D) = "bump" {}

        [Header(Animation Settings)]
        _FrameCount ("Frame Count", Float) = 30
        _AnimationLength ("Animation Length (seconds)", Float) = 1.0
        _AnimationSpeed ("Animation Speed", Float) = 1.0
        _TimeOffset ("Time Offset", Float) = 0.0

        [Header(Bounds for Position Reconstruction)]
        _BoundsMin ("Bounds Min", Vector) = (-1, -1, -1, 0)
        _BoundsMax ("Bounds Max", Vector) = (1, 1, 1, 0)

        [Header(Surface Settings)]
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        _Metallic ("Metallic", Range(0, 1)) = 0.0

        [Header(Debug)]
        [Toggle] _DebugVertexIndex ("Debug Vertex Index", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        // Textures
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_PositionTex);
        SAMPLER(sampler_PositionTex);
        TEXTURE2D(_NormalTex);
        SAMPLER(sampler_NormalTex);

        // Material properties in UnityPerMaterial CBUFFER
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _FrameCount;
            float _AnimationLength;
            float _AnimationSpeed;
            float _TimeOffset;
            float4 _BoundsMin;
            float4 _BoundsMax;
            half _Smoothness;
            half _Metallic;
            float _DebugVertexIndex;
        CBUFFER_END

        // DOTS Instancing support
        #ifdef DOTS_INSTANCING_ON
            UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
                UNITY_DOTS_INSTANCED_PROP(float4, _BaseColor)
                UNITY_DOTS_INSTANCED_PROP(float, _TimeOffset)
                UNITY_DOTS_INSTANCED_PROP(float, _AnimationSpeed)
            UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)

            #define _BaseColor          UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseColor)
            #define _TimeOffset         UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float, _TimeOffset)
            #define _AnimationSpeed     UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float, _AnimationSpeed)
        #endif

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            float2 uv2 : TEXCOORD1; // Vertex index encoded here
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float3 positionWS : TEXCOORD2;
            float3 viewDirWS : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // Sample VAT position texture
        float3 SampleVATPosition(float vertexIndex, float frame, float2 texSize)
        {
            // UV coordinates: x = frame (normalized), y = vertex index (normalized)
            float2 uv = float2(
                (frame + 0.5) / texSize.x,  // Frame as X
                vertexIndex                   // Vertex index as Y (already 0-1 from UV2)
            );

            float4 posData = SAMPLE_TEXTURE2D_LOD(_PositionTex, sampler_PositionTex, uv, 0);
            return posData.xyz;
        }

        // Sample VAT normal texture
        float3 SampleVATNormal(float vertexIndex, float frame, float2 texSize)
        {
            float2 uv = float2(
                (frame + 0.5) / texSize.x,
                vertexIndex
            );

            float4 normalData = SAMPLE_TEXTURE2D_LOD(_NormalTex, sampler_NormalTex, uv, 0);
            // Unpack normal from 0-1 to -1 to 1
            return normalData.xyz * 2.0 - 1.0;
        }

        Varyings vert(Attributes input)
        {
            Varyings output = (Varyings)0;

            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);

            // Get animation parameters (uses DOTS instanced values if available)
            float instanceTimeOffset = _TimeOffset;
            float instanceAnimSpeed = _AnimationSpeed;

            // Calculate current animation frame
            float time = _Time.y * instanceAnimSpeed + instanceTimeOffset;
            float normalizedTime = fmod(time / _AnimationLength, 1.0);
            float frame = normalizedTime * _FrameCount;

            // Get texture size
            float2 texSize = float2(_FrameCount, 1.0); // We use vertex index from UV2

            // Get vertex index from UV2 (x component stores normalized vertex index)
            float vertexIndex = input.uv2.x;

            // Sample animated position from VAT
            float3 animatedPos = SampleVATPosition(vertexIndex, frame, texSize);

            // Sample animated normal from VAT
            float3 animatedNormal = SampleVATNormal(vertexIndex, frame, texSize);

            // Use animated position if VAT data is valid, otherwise use original
            float3 finalPosOS = animatedPos;
            float3 finalNormalOS = normalize(animatedNormal);

            // Fallback to original if position seems invalid (all zeros)
            if (length(animatedPos) < 0.001)
            {
                finalPosOS = input.positionOS.xyz;
                finalNormalOS = input.normalOS;
            }

            // Transform to clip space
            float3 positionWS = TransformObjectToWorld(finalPosOS);
            output.positionCS = TransformWorldToHClip(positionWS);
            output.positionWS = positionWS;

            // Transform normal
            output.normalWS = TransformObjectToWorldNormal(finalNormalOS);

            // View direction
            output.viewDirWS = GetWorldSpaceViewDir(positionWS);

            // Pass through UVs
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);

            return output;
        }

        half4 frag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);

            // Sample base texture
            half4 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;

            // Debug: show vertex index as color
            if (_DebugVertexIndex > 0.5)
            {
                return half4(input.uv.x, input.uv.y, 0, 1);
            }

            // Prepare surface data
            float3 normalWS = normalize(input.normalWS);
            float3 viewDirWS = normalize(input.viewDirWS);

            // Simple lighting calculation
            Light mainLight = GetMainLight();

            // Diffuse
            half NdotL = saturate(dot(normalWS, mainLight.direction));
            half3 diffuse = baseColor.rgb * mainLight.color * NdotL;

            // Ambient
            half3 ambient = baseColor.rgb * 0.2;

            // Specular (simple Blinn-Phong)
            float3 halfDir = normalize(mainLight.direction + viewDirWS);
            half NdotH = saturate(dot(normalWS, halfDir));
            half3 specular = mainLight.color * pow(NdotH, _Smoothness * 128.0) * _Metallic;

            half3 finalColor = ambient + diffuse + specular;

            return half4(finalColor, baseColor.a);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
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
            #pragma vertex vert
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON

            half4 fragShadow(Varyings input) : SV_Target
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
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON

            half4 fragDepth(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Lit"
}
