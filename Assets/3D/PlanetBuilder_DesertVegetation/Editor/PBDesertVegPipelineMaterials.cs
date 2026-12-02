// PlanetBuilder Desert Vegetation: keeps the three opaque materials (MAT_Tree_Wood, MAT_Coral_Opaque, MAT_Tree_Magic)
// on the lit shader of the active render pipeline: Built-in RP -> "Standard", URP -> "Universal Render Pipeline/Lit".
// On every switch the matte Synty-style settings are re-applied (metallic 0, smoothness 0, specular highlights off,
// environment reflections off), the palette texture is carried over, and MAT_Tree_Magic keeps its emission map.
// MAT_Tree_Hologram uses PlanetBuilder/DesertVegetation/Hologram (one unlit pass) and is never changed.
// Only materials with the asset label "PB_DesertVeg" are touched.
// Runs once after import / script reload when a material is on the wrong shader, and from the menu
// Tools > PlanetBuilder > Desert Vegetation > Match Materials To Render Pipeline.
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetBuilder.DesertVegetation
{
    [InitializeOnLoad]
    public static class PBDesertVegPipelineMaterials
    {
        public const string Label = "PB_DesertVeg";
        public const string StandardShader = "Standard";
        public const string UrpLitShader = "Universal Render Pipeline/Lit";
        public static readonly string[] Opaque = { "MAT_Tree_Wood", "MAT_Coral_Opaque", "MAT_Tree_Magic" };

        static PBDesertVegPipelineMaterials()
        {
            EditorApplication.delayCall += () => Apply(false);
        }

        [MenuItem("Tools/PlanetBuilder/Desert Vegetation/Match Materials To Render Pipeline")]
        static void Menu() => Apply(true);

        // null = Built-in, true = URP, false = another SRP (not handled)
        static bool? ActiveIsUrp()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null) return null;
            return rp.GetType().Name.Contains("Universal");
        }

        public static int Apply(bool verbose)
        {
            var urp = ActiveIsUrp();
            if (urp == false)
            {
                if (verbose) Debug.LogWarning("PB DesertVeg: the active render pipeline is neither Built-in nor URP; materials left unchanged.");
                return 0;
            }
            var target = urp == true ? UrpLitShader : StandardShader;
            var shader = Shader.Find(target);
            if (shader == null)
            {
                Debug.LogWarning($"PB DesertVeg: shader '{target}' not found; materials left unchanged.");
                return 0;
            }
            int changed = 0;
            foreach (var guid in AssetDatabase.FindAssets($"l:{Label} t:Material"))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m == null || System.Array.IndexOf(Opaque, m.name) < 0 || m.shader == shader) continue;
                Configure(m, shader);
                EditorUtility.SetDirty(m);
                changed++;
                Debug.Log($"PB DesertVeg: {m.name} -> {target}");
            }
            if (changed > 0) AssetDatabase.SaveAssets();
            else if (verbose) Debug.Log($"PB DesertVeg: materials already use '{target}'.");
            return changed;
        }

        static Texture Get(Material m, params string[] props)
        {
            foreach (var p in props)
                if (m.HasProperty(p) && m.GetTexture(p) != null) return m.GetTexture(p);
            return null;
        }

        public static void Configure(Material m, Shader shader)
        {
            var tex = Get(m, "_BaseMap", "_MainTex");
            var emi = Get(m, "_EmissionMap");
            var ec = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            Configure(m, shader, tex, emi, ec);
        }

        // Matte palette material; emission only when an emission map and a non-black emission colour are given.
        public static void Configure(Material m, Shader shader, Texture tex, Texture emissionMap, Color emissionColor)
        {
            m.shader = shader;
            m.shaderKeywords = new string[0];
            bool urp = shader.name == UrpLitShader;
            foreach (var p in urp ? new[] { "_BaseMap", "_MainTex" } : new[] { "_MainTex" })
            {
                m.SetTexture(p, tex);
                m.SetTextureScale(p, Vector2.one);
                m.SetTextureOffset(p, Vector2.zero);
            }
            m.SetColor(urp ? "_BaseColor" : "_Color", Color.white);
            if (urp) m.SetColor("_Color", Color.white);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat(urp ? "_Smoothness" : "_Glossiness", 0f);
            m.SetFloat("_GlossMapScale", 0f);
            m.SetFloat("_SpecularHighlights", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            if (urp)
            {
                m.SetFloat("_WorkflowMode", 1f);
                m.SetFloat("_Surface", 0f);
                m.SetFloat("_EnvironmentReflections", 0f);
                m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                m.SetFloat("_ReceiveShadows", 1f);
            }
            else
            {
                m.SetFloat("_GlossyReflections", 0f);
                m.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            }
            bool emissive = emissionMap != null && emissionColor.maxColorComponent > 0f;
            m.SetTexture("_EmissionMap", emissive ? emissionMap : null);
            m.SetColor("_EmissionColor", emissive ? emissionColor : Color.black);
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            m.enableInstancing = true;
            m.renderQueue = -1;
        }
    }
}
