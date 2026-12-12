#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetBuilder.SteamPunkPlants.Editor
{
    // Editor-only helper. No dependency on a particular installed URP assembly version.
    public sealed class SteamPunkPlantsImport : AssetPostprocessor
    {
        static string RootFor(string path)
        {
            path = path.Replace('\\', '/');
            int at = path.LastIndexOf("/FBX/", StringComparison.Ordinal);
            if (at < 0) return null;
            string root = path.Substring(0, at);
            return File.Exists(root + "/Materials/Shared_Material_Config.json") ? root : null;
        }

        void OnPreprocessModel()
        {
            if (RootFor(assetPath) == null) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
            importer.addCollider = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.preserveHierarchy = true;
        }

        Material OnAssignMaterialModel(Material source, Renderer renderer)
        {
            string root = RootFor(assetPath);
            if (root == null) return null;
            string name = source.name.Contains("Glass") ? "MAT_SP_Plants_Glass" : "MAT_SP_Plants_Opaque";
            return AssetDatabase.LoadAssetAtPath<Material>(root + "/Materials/" + name + ".mat");
        }

        static void ConfigureTexture(string path, bool srgb)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing texture: " + path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = false; // Constant palette-cell UVs, no image detail to minify.
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Point;
            importer.anisoLevel = 1;
            importer.maxTextureSize = 256;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = false;
            importer.SaveAndReimport();
        }

        static void ConfigureMaterial(string root, bool glass)
        {
            string name = glass ? "MAT_SP_Plants_Glass" : "MAT_SP_Plants_Opaque";
            string path = root + "/Materials/" + name + ".mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("Install/enable URP before configuring these materials.");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            material.enableInstancing = true;
            material.SetFloat("_WorkflowMode", 1f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Textures/T_SP_Plants_BaseColor.png"));
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Textures/T_SP_Plants_MetallicSmoothness.png"));
            material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Textures/T_SP_Plants_Emission.png"));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.SetColor("_EmissionColor", new Color(3.5f, 3.5f, 3.5f, 1f));
            material.EnableKeyword("_EMISSION");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.DisableKeyword("_SPECULAR_SETUP");
            material.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetFloat("_AlphaClip", 0f);
            material.SetFloat("_Cull", (float)CullMode.Back);
            material.SetFloat("_Surface", glass ? 1f : 0f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            material.SetFloat("_ZWrite", glass ? 0f : 1f);
            material.SetFloat("_SrcBlend", (float)(glass ? BlendMode.SrcAlpha : BlendMode.One));
            material.SetFloat("_DstBlend", (float)(glass ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)(glass ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            if (glass) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            else material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", glass ? "Transparent" : "Opaque");
            material.renderQueue = glass ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
            material.SetShaderPassEnabled("ShadowCaster", !glass);
            material.SetFloat("_ReceiveShadows", glass ? 0f : 1f);
            if (glass) material.EnableKeyword("_RECEIVE_SHADOWS_OFF");
            else material.DisableKeyword("_RECEIVE_SHADOWS_OFF");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);
        }

        [MenuItem("Tools/Planet Builder/Configure SteamPunkPlants delivery")]
        public static void ConfigureDelivery()
        {
            string[] guids = AssetDatabase.FindAssets("Shared_Material_Config");
            int count = 0;
            foreach (string guid in guids)
            {
                string config = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (!config.EndsWith("/Materials/Shared_Material_Config.json", StringComparison.Ordinal)) continue;
                string root = config.Substring(0, config.Length - "/Materials/Shared_Material_Config.json".Length);
                ConfigureTexture(root + "/Textures/T_SP_Plants_BaseColor.png", true);
                ConfigureTexture(root + "/Textures/T_SP_Plants_MetallicSmoothness.png", false);
                ConfigureTexture(root + "/Textures/T_SP_Plants_Emission.png", true);
                ConfigureMaterial(root, false); ConfigureMaterial(root, true);
                AssetDatabase.SaveAssets();
                foreach (string file in Directory.GetFiles(root + "/FBX", "*.fbx"))
                { AssetDatabase.ImportAsset(file.Replace('\\', '/'), ImportAssetOptions.ForceUpdate); count++; }
            }
            Debug.Log("SteamPunkPlants: configured shared URP materials and reimported " + count + " FBX assets. Runtime performance is not tested by this helper.");
        }
    }
}
#endif
