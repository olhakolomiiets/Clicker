// SteamPunk Island - rock / ground surface for URP (Unity 2022.3 LTS / URP 14 and newer).
// Reproduces the Blender materials MAT_Ground, MAT_Rocks, MAT_Bottom, MAT_Mountain 1:1 in structure:
//   top  = TopBase * TopTint
//   wall = lerp(WallBase, WallFlattenColor, WallFlatten) * WallTint
//   t    = saturate((normalWS.y - SlopeMin) / (SlopeMax - SlopeMin))   (Blender: Map Range on Geometry Normal Z)
//   albedo = lerp(wall, top, t) * vertexColor(Col, linear) * BrightScale
//   roughness = lerp(WallRough, TopRough, t); normal = lerp(WallNormal, TopNormal, t)
// All colour parameters are LINEAR values (Vector properties, no sRGB conversion), taken from Blender nodes.
// Ground: SlopeMin -2 / SlopeMax -1 (always top).  Rocks/Bottom: SlopeMin 2 / SlopeMax 3 (always wall).
Shader "SteamPunk/IslandRock"
{
    Properties
    {
        [NoScaleOffset] _TopMap ("Top BaseColor (sRGB)", 2D) = "white" {}
        [NoScaleOffset][Normal] _TopNormal ("Top Normal (OpenGL)", 2D) = "bump" {}
        [NoScaleOffset] _TopRough ("Top Roughness (linear, R)", 2D) = "white" {}
        [NoScaleOffset] _WallMap ("Wall BaseColor (sRGB)", 2D) = "white" {}
        [NoScaleOffset][Normal] _WallNormal ("Wall Normal (OpenGL)", 2D) = "bump" {}
        [NoScaleOffset] _WallRough ("Wall Roughness (linear, R)", 2D) = "white" {}
        _TopTint ("Top Tint (linear)", Vector) = (1, 0.52, 0.8, 1)
        _WallTint ("Wall Tint (linear)", Vector) = (0.58, 0.32, 0.46, 1)
        _WallFlattenColor ("Wall Flatten Color (linear)", Vector) = (0.575, 0.266, 0.567, 1)
        _WallFlatten ("Wall Flatten", Range(0, 1)) = 0.35
        _SlopeMin ("Slope Min (normal Y)", Float) = 0.55
        _SlopeMax ("Slope Max (normal Y)", Float) = 0.8
        _BrightScale ("Bright Scale", Float) = 1.25
        _UseVertexColor ("Use Vertex Color", Range(0, 1)) = 1
        _NormalScale ("Normal Scale", Range(0, 2)) = 0.4
        _Specular ("Specular F0 (Blender Specular IOR Level 0.25)", Range(0, 0.08)) = 0.02
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _TopTint;
            float4 _WallTint;
            float4 _WallFlattenColor;
            float _WallFlatten;
            float _SlopeMin;
            float _SlopeMax;
            float _BrightScale;
            float _UseVertexColor;
            float _NormalScale;
            float _Specular;
        CBUFFER_END

        TEXTURE2D(_TopMap);     SAMPLER(sampler_TopMap);
        TEXTURE2D(_TopNormal);  SAMPLER(sampler_TopNormal);
        TEXTURE2D(_TopRough);   SAMPLER(sampler_TopRough);
        TEXTURE2D(_WallMap);    SAMPLER(sampler_WallMap);
        TEXTURE2D(_WallNormal); SAMPLER(sampler_WallNormal);
        TEXTURE2D(_WallRough);  SAMPLER(sampler_WallRough);

        float SlopeBlend(float normalY)
        {
            return saturate((normalY - _SlopeMin) / max(_SlopeMax - _SlopeMin, 1e-4));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #define _SPECULAR_SETUP 1
            #define _NORMALMAP 1

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                float2 lightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                float4 color      : TEXCOORD4;
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 5);
                float  fogFactor  : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = nrm.normalWS;
                o.tangentWS = float4(nrm.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                o.uv = input.uv;
                o.color = input.color;
                OUTPUT_LIGHTMAP_UV(input.lightmapUV, unity_LightmapST, o.lightmapUV);
                OUTPUT_SH(o.normalWS, o.vertexSH);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 geomN = normalize(input.normalWS);
                float t = SlopeBlend(geomN.y);

                float3 topC  = SAMPLE_TEXTURE2D(_TopMap,  sampler_TopMap,  input.uv).rgb * _TopTint.rgb;
                float3 wallC = SAMPLE_TEXTURE2D(_WallMap, sampler_WallMap, input.uv).rgb;
                wallC = lerp(wallC, _WallFlattenColor.rgb, _WallFlatten) * _WallTint.rgb;
                float3 vc = lerp(float3(1, 1, 1), input.color.rgb, _UseVertexColor);
                float3 albedo = lerp(wallC, topC, t) * vc * _BrightScale;

                float rough = lerp(SAMPLE_TEXTURE2D(_WallRough, sampler_WallRough, input.uv).r,
                                   SAMPLE_TEXTURE2D(_TopRough,  sampler_TopRough,  input.uv).r, t);

                float3 nTop  = UnpackNormalScale(SAMPLE_TEXTURE2D(_TopNormal,  sampler_TopNormal,  input.uv), _NormalScale);
                float3 nWall = UnpackNormalScale(SAMPLE_TEXTURE2D(_WallNormal, sampler_WallNormal, input.uv), _NormalScale);
                float3 nTS = normalize(lerp(nWall, nTop, t));
                float sgn = input.tangentWS.w;
                float3 bitangent = sgn * cross(geomN, input.tangentWS.xyz);
                float3 normalWS = normalize(TransformTangentToWorld(nTS, half3x3(input.tangentWS.xyz, bitangent, geomN)));

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SAMPLE_GI(input.lightmapUV, input.vertexSH, normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.lightmapUV);

                SurfaceData surf = (SurfaceData)0;
                surf.albedo = albedo;
                surf.metallic = 0;
                surf.specular = half3(_Specular, _Specular, _Specular);
                surf.smoothness = 1.0 - rough;
                surf.normalTS = nTS;
                surf.occlusion = 1;
                surf.alpha = 1;

                half4 color = UniversalFragmentPBR(inputData, surf);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1;
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };

            V ShadowVert(A input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                V o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = positionCS;
                return o;
            }
            half4 ShadowFrag(V input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };
            V DepthVert(A input) { UNITY_SETUP_INSTANCE_ID(input); V o; o.positionCS = TransformObjectToHClip(input.positionOS.xyz); return o; }
            half DepthFrag(V input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back

            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V DNVert(A input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                V o; o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }
            half4 DNFrag(V input) : SV_Target { return half4(NormalizeNormalPerPixel(input.normalWS), 0.0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
