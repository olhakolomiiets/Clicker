// PlanetBuilder Desert Vegetation - holographic tree crown.
// Own shader (the Synty hologram shader used by Mat Examples is not part of this package).
// One unlit pass, premultiplied-alpha blending, no depth write, back faces culled, no shadows, no textures.
// Works in the Built-in render pipeline and, as an SRPDefaultUnlit pass, in URP (URP: NOT VERIFIED).
// Same maths as MAT_Tree_Hologram in the source .blend:
//   rim   = (1-|N.V|)^RimPower
//   facet = lerp(1-Facet, 1, N.FacetDir*0.5+0.5)
//   line  = 1 - smoothstep(0.55w, 1.45w, min(vertexColor.rgb))   (vertex colour = 'HoloEdge' edge distances)
//   band  = frac(objectY*ScanDensity - time*ScanSpeed) < ScanWidth
//   rgb   = Base*facet*Emission + rim*RimColor + line*LineColor
//   alpha = saturate(Opacity + RimOpacity*rim + LineOpacity*line + ScanStrength*band) * Fade
//   out   = rgb*(alpha + Additive*Fade), alpha            (Blend One OneMinusSrcAlpha)
Shader "PlanetBuilder/DesertVegetation/Hologram"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (0.2717, 0.7858, 1, 1)
        _RimColor ("Rim Colour", Color) = (0.5838, 0.964, 1, 1)
        _LineColor ("Line Colour", Color) = (0.7014, 0.9777, 1, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.38
        _RimOpacity ("Rim Opacity", Range(0, 1)) = 0.40
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.6
        _Emission ("Emission", Range(0, 3)) = 1
        _Facet ("Facet Shading", Range(0, 1)) = 0.55
        _FacetDir ("Facet Direction (world)", Vector) = (-0.3505, 0.8211, 0.4506, 0)
        _LineWidth ("Line Width", Range(0.005, 0.2)) = 0.04
        _LineOpacity ("Line Opacity", Range(0, 1)) = 0.40
        _ScanDensity ("Scan Bands per Metre", Float) = 2.2
        _ScanWidth ("Scan Band Width", Range(0, 1)) = 0.12
        _ScanStrength ("Scan Band Opacity", Range(0, 1)) = 0.07
        _ScanSpeed ("Scan Scroll Speed", Float) = 0.15
        _Additive ("Additive Glow", Range(0, 1)) = 0.18
        _Fade ("Fade (0 = invisible)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Sphere" }
        Pass
        {
            Name "Hologram"
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 2.0
            #include "UnityCG.cginc"

            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _RimColor, _LineColor;
            half _Opacity, _RimOpacity, _RimPower, _Emission, _Facet;
            float4 _FacetDir;
            half _LineWidth, _LineOpacity, _ScanDensity, _ScanWidth, _ScanStrength, _ScanSpeed, _Additive, _Fade;
            CBUFFER_END

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wn : TEXCOORD0;
                float3 wp : TEXCOORD1;
                float oy : TEXCOORD2;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.oy = v.vertex.y;
                o.color = v.color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.wn);
                float3 vdir = normalize(_WorldSpaceCameraPos - i.wp);
                half rim = pow(saturate(1.0 - abs(dot(n, vdir))), _RimPower);
                half facet = lerp(1.0 - _Facet, 1.0, dot(n, normalize(_FacetDir.xyz)) * 0.5 + 0.5);
                half e = min(min(i.color.r, i.color.g), i.color.b);
                half lineMask = 1.0 - smoothstep(_LineWidth * 0.55, _LineWidth * 1.45, e);
                half band = step(frac(i.oy * _ScanDensity - _Time.y * _ScanSpeed), _ScanWidth);
                half3 rgb = _BaseColor.rgb * facet * _Emission + rim * _RimColor.rgb + lineMask * _LineColor.rgb;
                half a = saturate(_Opacity + _RimOpacity * rim + _LineOpacity * lineMask + _ScanStrength * band) * _Fade;
                return half4(rgb * (a + _Additive * _Fade), a);
            }
            ENDCG
        }
    }
    Fallback Off
}
