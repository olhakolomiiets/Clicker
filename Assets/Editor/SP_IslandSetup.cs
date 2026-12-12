// Unity editor helper: Tools > SteamPunk > Setup Island (URP)
// Put this file in any "Editor" folder. Expects the Final_Unity content copied to IslandRoot (see UNITY_IMPORT_RU.md).
// 1) texture import settings, 2) FBX import settings, 3) four materials with SteamPunk/IslandRock,
// 4) FBX material remap MAT_* -> created materials.
using System.IO;
using UnityEditor;
using UnityEngine;

public static class SP_IslandSetup
{
    const string IslandRoot = "Assets/SteamPunkIsland";
    const string Fbx = IslandRoot + "/PurpleCanyonPlateauIsland_Final.fbx";
    const string Tex = IslandRoot + "/Textures/";
    const string MatDir = IslandRoot + "/Materials/";

    [MenuItem("Tools/SteamPunk/Setup Island (URP)")]
    public static void Setup()
    {
        string[] srgb = { "T3_Top_BaseColor", "T3_Wall_BaseColor" };
        string[] normal = { "T3_Top_Normal", "T3_Wall_Normal" };
        string[] linear = { "T3_Top_Roughness", "T3_Wall_Roughness", "T3_Top_Height", "T3_Wall_Height" };
        foreach (var n in srgb) ConfigureTexture(n, TextureImporterType.Default, true);
        foreach (var n in normal) ConfigureTexture(n, TextureImporterType.NormalMap, false);
        foreach (var n in linear) ConfigureTexture(n, TextureImporterType.Default, false);

        var shader = Shader.Find("SteamPunk/IslandRock");
        if (shader == null) { Debug.LogError("Shader SteamPunk/IslandRock not found"); return; }
        if (!AssetDatabase.IsValidFolder(IslandRoot + "/Materials")) AssetDatabase.CreateFolder(IslandRoot, "Materials");

        //                     name          slopeMin slopeMax
        var ground   = MakeMat(shader, "MAT_Ground",   -2f, -1f);
        var rocks    = MakeMat(shader, "MAT_Rocks",     2f,  3f);
        var bottom   = MakeMat(shader, "MAT_Bottom",    2f,  3f);
        var mountain = MakeMat(shader, "MAT_Mountain", 0.55f, 0.8f);

        var mi = AssetImporter.GetAtPath(Fbx) as ModelImporter;
        if (mi == null) { Debug.LogError("FBX not found: " + Fbx); return; }
        mi.globalScale = 1f;
        mi.useFileUnits = true;
        mi.bakeAxisConversion = true;
        mi.importBlendShapes = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.CalculateMikk;
        mi.weldVertices = true;              // merges only identical vertices (same position/normal/UV/colour)
        mi.optimizeMeshVertices = true;
        mi.optimizeMeshPolygons = true;
        mi.meshCompression = ModelImporterMeshCompression.Off;
        mi.isReadable = false;
        mi.generateSecondaryUV = false;
        mi.addCollider = false;
        mi.animationType = ModelImporterAnimationType.None;
        mi.importAnimation = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        Remap(mi, "MAT_Ground", ground);
        Remap(mi, "MAT_Rocks", rocks);
        Remap(mi, "MAT_Bottom", bottom);
        Remap(mi, "MAT_Mountain", mountain);
        mi.SaveAndReimport();
        Debug.Log("SteamPunk island setup done");
    }

    static void ConfigureTexture(string name, TextureImporterType type, bool sRGB)
    {
        var ti = AssetImporter.GetAtPath(Tex + name + ".png") as TextureImporter;
        if (ti == null) { Debug.LogWarning("Texture not found: " + name); return; }
        ti.textureType = type;
        ti.sRGBTexture = sRGB;
        ti.alphaSource = TextureImporterAlphaSource.None;
        ti.mipmapEnabled = true;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = 4;
        ti.maxTextureSize = 1024;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.SaveAndReimport();
    }

    static Texture2D T(string n) { return AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + n + ".png"); }

    static Material MakeMat(Shader shader, string name, float slopeMin, float slopeMax)
    {
        string path = MatDir + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetTexture("_TopMap", T("T3_Top_BaseColor"));
        m.SetTexture("_TopNormal", T("T3_Top_Normal"));
        m.SetTexture("_TopRough", T("T3_Top_Roughness"));
        m.SetTexture("_WallMap", T("T3_Wall_BaseColor"));
        m.SetTexture("_WallNormal", T("T3_Wall_Normal"));
        m.SetTexture("_WallRough", T("T3_Wall_Roughness"));
        m.SetVector("_TopTint", new Vector4(1f, 0.52f, 0.8f, 1f));
        m.SetVector("_WallTint", new Vector4(0.58f, 0.32f, 0.46f, 1f));
        m.SetVector("_WallFlattenColor", new Vector4(0.575f, 0.266f, 0.567f, 1f));
        m.SetFloat("_WallFlatten", 0.35f);
        m.SetFloat("_SlopeMin", slopeMin);
        m.SetFloat("_SlopeMax", slopeMax);
        m.SetFloat("_BrightScale", 1.25f);
        m.SetFloat("_UseVertexColor", 1f);
        m.SetFloat("_NormalScale", 0.4f);
        m.SetFloat("_Specular", 0.02f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return m;
    }

    static void Remap(ModelImporter mi, string sourceName, Material m)
    {
        mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), sourceName), m);
    }
}
