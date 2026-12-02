// TreeIsland1 rock materials - MANUAL editor helpers (nothing runs automatically).
// Both commands work only on the GameObjects selected in the Hierarchy and are fully undoable (Ctrl+Z).
//   Tools > Planet Builder > TreeIsland1 > Rock Set > M01 ... M05
//       assigns MAT_TreeIsland1_M0x_Rocks / _Bottom to the children 'TreeIsland1_Rocks' / 'TreeIsland1_Bottom'.
//   Tools > Planet Builder > TreeIsland1 > Use RockUV Meshes (Rocks + Bottom)
//       replaces MeshFilter.sharedMesh of those two children with the meshes of TreeIsland1_RockUV.fbx
//       (same vertices / triangles / pivot as before, new UV0 + vertex colours).  Sand is never touched.
// Assets are found by name inside this package folder, so the tools keep working if the folder is moved.
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PlanetBuilder.TreeIsland1Rock
{
    public static class TreeIsland1RockMaterialsTools
    {
        const string MENU = "Tools/Planet Builder/TreeIsland1/";
        public static readonly string[] SETS = { "M01", "M02", "M03", "M04", "M05" };

        static string PackageRoot()
        {
            var guid = AssetDatabase.FindAssets("TreeIsland1RockMaterialsTools t:MonoScript").FirstOrDefault();
            var p = guid == null ? null : AssetDatabase.GUIDToAssetPath(guid);   // <root>/Editor/TreeIsland1RockMaterialsTools.cs
            return p == null ? "Assets" : System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(p)).Replace('\\', '/');
        }

        public static Material FindMaterial(string name)
        {
            return AssetDatabase.FindAssets(name + " t:Material", new[] { PackageRoot() })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>)
                .FirstOrDefault(m => m != null && m.name == name);
        }

        static Transform Child(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>Assign one rock set to the given island roots (Undo-able). Returns the number of renderers changed.</summary>
        public static int ApplySet(string key, params GameObject[] roots)
        {
            int n = 0;
            foreach (var part in new[] { "Rocks", "Bottom" })
            {
                var mat = FindMaterial($"MAT_TreeIsland1_{key}_{part}");
                if (mat == null) { Debug.LogError($"TreeIsland1: material MAT_TreeIsland1_{key}_{part} not found"); continue; }
                foreach (var r in roots)
                {
                    var t = Child(r, "TreeIsland1_" + part);
                    var mr = t ? t.GetComponent<MeshRenderer>() : null;
                    if (mr == null) continue;
                    Undo.RecordObject(mr, "TreeIsland1 Rock Set " + key);
                    mr.sharedMaterial = mat;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(mr);
                    n++;
                }
            }
            return n;
        }

        /// <summary>Replace the Rocks / Bottom meshes of the given island roots by the RockUV FBX meshes (Undo-able).</summary>
        public static int UseRockUVMeshes(params GameObject[] roots)
        {
            var fbx = AssetDatabase.FindAssets("TreeIsland1_RockUV t:Model", new[] { PackageRoot() }).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
            if (fbx == null) { Debug.LogError("TreeIsland1: TreeIsland1_RockUV.fbx not found"); return 0; }
            var meshes = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Mesh>().ToArray();
            int n = 0;
            foreach (var part in new[] { "Rocks", "Bottom" })
            {
                var mesh = meshes.FirstOrDefault(m => m.name == "TreeIsland1_" + part);
                if (mesh == null) { Debug.LogError("TreeIsland1: mesh TreeIsland1_" + part + " missing in " + fbx); continue; }
                foreach (var r in roots)
                {
                    var t = Child(r, "TreeIsland1_" + part);
                    var mf = t ? t.GetComponent<MeshFilter>() : null;
                    if (mf == null) continue;
                    Undo.RecordObject(mf, "TreeIsland1 Use RockUV Meshes");
                    mf.sharedMesh = mesh;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(mf);
                    n++;
                }
            }
            return n;
        }

        static GameObject[] Selected() => Selection.gameObjects;
        static bool HasSelection() => Selection.gameObjects.Length > 0;

        [MenuItem(MENU + "Rock Set/M01 Desert Sandstone")] static void S1() => Log("M01", ApplySet("M01", Selected()));
        [MenuItem(MENU + "Rock Set/M02 Weathered Rock")] static void S2() => Log("M02", ApplySet("M02", Selected()));
        [MenuItem(MENU + "Rock Set/M03 Layered Sandstone")] static void S3() => Log("M03", ApplySet("M03", Selected()));
        [MenuItem(MENU + "Rock Set/M04 Dusty Canyon")] static void S4() => Log("M04", ApplySet("M04", Selected()));
        [MenuItem(MENU + "Rock Set/M05 Ancient Limestone")] static void S5() => Log("M05", ApplySet("M05", Selected()));
        [MenuItem(MENU + "Rock Set/M01 Desert Sandstone", true)]
        [MenuItem(MENU + "Rock Set/M02 Weathered Rock", true)]
        [MenuItem(MENU + "Rock Set/M03 Layered Sandstone", true)]
        [MenuItem(MENU + "Rock Set/M04 Dusty Canyon", true)]
        [MenuItem(MENU + "Rock Set/M05 Ancient Limestone", true)]
        [MenuItem(MENU + "Use RockUV Meshes (Rocks + Bottom)", true)]
        static bool Validate() => HasSelection();

        [MenuItem(MENU + "Use RockUV Meshes (Rocks + Bottom)")]
        static void Swap() => Debug.Log($"TreeIsland1: RockUV meshes assigned to {UseRockUVMeshes(Selected())} MeshFilter(s). Ctrl+Z to undo.");

        static void Log(string key, int n) => Debug.Log($"TreeIsland1: rock set {key} assigned to {n} renderer(s). Ctrl+Z to undo.");
    }
}
