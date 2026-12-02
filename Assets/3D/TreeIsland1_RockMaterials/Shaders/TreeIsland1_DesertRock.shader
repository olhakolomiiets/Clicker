// PlanetBuilder / TreeIsland1 / DesertRock  -  one shared, opaque, matte URP shader for the 10 TreeIsland1 rock materials.
// Lighting = URP Simple Lit path (UniversalFragmentBlinnPhong) WITHOUT specular: diffuse main light + shadows,
// additional lights, SH / lightmap ambient, fog.  No reflections, no normal map, no transparency.
// Base colour = the Stage-06 formula (identical in the Blender node group 'TI_DesertRock'):
//   vertex colour (mesh 'Col'):  R tone noise | G strata band*0.48 (+0.52 on horizontal 'cap' facets) | B warm/cool | A sand dust
//   tex   = Side(_BaseMap)            (or Cap(_CapMap) on cap facets when _CAPMAP_ON - M02 / M03 only: 2nd sample)
//   tone  = (_ToneBase + _ToneAmp*(2R-1)) * (1 - _Strata*band) * (1 - _BottomDarken*smoothstep(0.15,1,depth01)),  min 1
//   rgb   = tex * tone*(1+w, 1, 1-w) * _BaseColor,  w = _WarmCool*(2B-1)
//   final = lerp(rgb, _DustColor, A*_DustStrength)
// SRP Batcher compatible (all material properties in UnityPerMaterial).
Shader "PlanetBuilder/TreeIsland1/DesertRock"
{
    Properties
    {
        [MainTexture] _BaseMap("Side Base Color (tiling = rock pattern scale)", 2D) = "white" {}
        [NoScaleOffset] _CapMap("Cap Base Color (horizontal faces, uses Side tiling)", 2D) = "white" {}
        [Toggle(_CAPMAP_ON)] _UseCapMap("Use Cap Map (2nd texture sample)", Float) = 0
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _DustColor("Sand Dust Color", Color) = (0.77, 0.65, 0.49, 1)
        _DustStrength("Sand Dust Strength", Range(0, 1)) = 0.5
        _ToneBase("Tone Base", Range(0, 1.5)) = 0.9
        _ToneAmp("Tone Variation (vertex R)", Range(0, 0.5)) = 0.09
        _Strata("Strata Darkening (vertex G)", Range(0, 0.5)) = 0
        _WarmCool("Warm / Cool Shift (vertex B)", Range(0, 0.2)) = 0.03
        _BottomDarken("Depth Darkening", Range(0, 0.5)) = 0
        _HeightTop("Depth Range Top (object Y)", Float) = 0
        _HeightBottom("Depth Range Bottom (object Y)", Float) = -1
        [HideInInspector] _Cutoff("Alpha Cutoff", Float) = 0.5
        [HideInInspector] _Surface("__surface", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "IgnoreProjector" = "True" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"   // _BaseMap + sampler

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _DustColor;
            half _DustStrength;
            half _ToneBase;
            half _ToneAmp;
            half _Strata;
            half _WarmCool;
            half _BottomDarken;
            float _HeightTop;
            float _HeightBottom;
            half _Cutoff;
            half _Surface;
            half _UseCapMap;
        CBUFFER_END

        TEXTURE2D(_CapMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma shader_feature_local_fragment _CAPMAP_ON

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                float2 texcoord   : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half4  color      : TEXCOORD3;
                float  heightOS   : TEXCOORD4;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half4 fogFactorAndVertexLight : TEXCOORD5;
            #else
                half  fogFactor   : TEXCOORD5;
            #endif
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD6;
            #endif
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 7);
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half3 RockBaseColor(float2 uv, half4 vc, float heightOS)
            {
                half cap = vc.g >= 0.5h ? 1.0h : 0.0h;
                half band = saturate((vc.g - 0.52h * cap) / 0.48h);
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
            #if defined(_CAPMAP_ON)
                half3 capTex = SAMPLE_TEXTURE2D(_CapMap, sampler_BaseMap, uv).rgb;
                tex = lerp(tex, capTex, cap);
            #endif
                half tone = _ToneBase + _ToneAmp * (vc.r * 2.0h - 1.0h);
                tone *= 1.0h - _Strata * band;
                float depth01 = saturate((_HeightTop - heightOS) / max(_HeightTop - _HeightBottom, 1e-4));
                tone *= 1.0h - _BottomDarken * smoothstep(0.15, 1.0, depth01);
                tone = min(tone, 1.0h);
                half w = _WarmCool * (vc.b * 2.0h - 1.0h);
                half3 rgb = tex * (tone * half3(1.0h + w, 1.0h, 1.0h - w)) * _BaseColor.rgb;
                return lerp(rgb, _DustColor.rgb, saturate(vc.a * _DustStrength));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vni = GetVertexNormalInputs(input.normalOS);
                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                output.positionWS = vpi.positionWS;
                output.positionCS = vpi.positionCS;
                output.normalWS = NormalizeNormalPerVertex(vni.normalWS);
                output.color = input.color;
                output.heightOS = input.positionOS.y;
                half fogFactor = ComputeFogFactor(vpi.positionCS.z);
                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                OUTPUT_SH(output.normalWS.xyz, output.vertexSH);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight = half4(fogFactor, VertexLighting(vpi.positionWS, vni.normalWS));
            #else
                output.fogFactor = fogFactor;
            #endif
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vpi);
            #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = RockBaseColor(input.uv, input.color, input.heightOS);
                surfaceData.alpha = 1.0h;
                surfaceData.occlusion = 1.0h;
                surfaceData.smoothness = 0.0h;      // matte; no specular keyword -> diffuse only
                surfaceData.specular = half3(0, 0, 0);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = NormalizeNormalPerPixel(input.normalWS);
                inputData.viewDirectionWS = SafeNormalize(GetWorldSpaceNormalizeViewDir(input.positionWS));
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                inputData.shadowCoord = input.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
                inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
            #else
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.vertexLighting = half3(0, 0, 0);
            #endif
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);

                half4 color = UniversalFragmentBlinnPhong(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1.0h;
                return color;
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
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
