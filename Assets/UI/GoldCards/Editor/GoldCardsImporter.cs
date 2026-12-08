using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace GoldCards.UI.EditorTools
{
    /// <summary>
    /// Step 1: sprite import settings (PPU 200, Full Rect, no mips, 9-slice borders from Sprites/sprites.json).
    /// Applied automatically to every texture in Sprites/, Glyphs/, Icons/.
    /// </summary>
    public class GoldCardsSpritePostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!GoldCardsPaths.IsUiTexture(assetPath)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 200f;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = false;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);

            string name = Path.GetFileNameWithoutExtension(assetPath);
            importer.spriteBorder = assetPath.StartsWith(GoldCardsPaths.Sprites + "/") &&
                                    GoldCardsImporter.Borders.TryGetValue(name, out Vector4 b)
                ? b
                : Vector4.zero;
        }
    }

    public static class GoldCardsImporter
    {
        // ------------------------------------------------------------------ sprites

        private static Dictionary<string, Vector4> _borders;
        private static Dictionary<string, float> _lips;

        /// <summary>9-slice borders (L, B, R, T) in texture pixels, from sprites.json.</summary>
        public static Dictionary<string, Vector4> Borders
        {
            get { LoadSpriteJson(); return _borders; }
        }

        /// <summary>Bottom lip in design pixels, from sprites.json.</summary>
        public static float Lip(string sprite)
        {
            LoadSpriteJson();
            return _lips.TryGetValue(sprite, out float lip) ? lip : 0f;
        }

        private static void LoadSpriteJson()
        {
            if (_borders != null) return;
            _borders = new Dictionary<string, Vector4>();
            _lips = new Dictionary<string, float>();

            string path = GoldCardsPaths.Sprites + "/sprites.json";
            if (!File.Exists(path))
            {
                Debug.LogError("[GoldCards] " + path + " not found: 9-slice borders are not set.");
                return;
            }

            string json = File.ReadAllText(path);
            // "name": { ... "border_LBRT_texture_px": [l, b, r, t], "bottom_lip_px": n, ... }
            var entry = new Regex("\"(\\w+)\"\\s*:\\s*\\{(.*?)\\}", RegexOptions.Singleline);
            var border = new Regex("\"border_LBRT_texture_px\"\\s*:\\s*\\[\\s*(\\d+)\\s*,\\s*(\\d+)\\s*,\\s*(\\d+)\\s*,\\s*(\\d+)\\s*\\]");
            var lip = new Regex("\"bottom_lip_px\"\\s*:\\s*(\\d+)");

            foreach (Match m in entry.Matches(json))
            {
                string body = m.Groups[2].Value;
                Match b = border.Match(body);
                if (b.Success)
                    _borders[m.Groups[1].Value] = new Vector4(
                        float.Parse(b.Groups[1].Value), float.Parse(b.Groups[2].Value),
                        float.Parse(b.Groups[3].Value), float.Parse(b.Groups[4].Value));
                Match l = lip.Match(body);
                if (l.Success)
                    _lips[m.Groups[1].Value] = float.Parse(l.Groups[1].Value);
            }
        }

        [MenuItem("Tools/Gold Cards UI/1. Reimport Sprites (9-slice)", priority = 1)]
        public static void ReimportSprites()
        {
            _borders = null;
            int count = 0;
            foreach (string dir in new[] { GoldCardsPaths.Sprites, GoldCardsPaths.Glyphs, GoldCardsPaths.Icons })
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
                {
                    AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
                    count++;
                }
            }
            Debug.Log($"[GoldCards] Reimported {count} textures (PPU 200, 9-slice from sprites.json).");
        }

        // ------------------------------------------------------------------ fonts

        public static readonly string[] Weights = { "Black", "ExtraBold", "Bold", "SemiBold" };

        private const string Cyrillic =
            "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяЄІЇҐєіїґ";
        private const string Symbols = "₽€$…·»«—–№“”„’‘×•";

        public static string CharacterSet
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                for (char c = (char)32; c < 127; c++) sb.Append(c);
                sb.Append(Cyrillic).Append(Symbols).Append(' ');
                return sb.ToString();
            }
        }

        private const int AtlasPadding = 24;

        public static string TtfPath(string weight) => $"{GoldCardsPaths.Fonts}/Nunito-{weight}.ttf";
        public static string FontAssetPath(string weight) => $"{GoldCardsPaths.Fonts}/Nunito-{weight} SDF.asset";

        public static List<string> MissingTtf()
        {
            var missing = new List<string>();
            foreach (string w in Weights)
                if (AssetDatabase.LoadAssetAtPath<Font>(TtfPath(w)) == null)
                    missing.Add(Path.GetFileName(TtfPath(w)));
            return missing;
        }

        [MenuItem("Tools/Gold Cards UI/2. Create Nunito Font Assets + Materials", priority = 2)]
        public static void CreateFontsMenu()
        {
            if (!CreateFonts(false)) return; // existing font assets are kept so prefab references stay valid
            CreateMaterials();
            AssetDatabase.SaveAssets();
            Debug.Log("[GoldCards] Nunito font assets and material presets are ready in " + GoldCardsPaths.Fonts + " / " + GoldCardsPaths.Materials);
        }

        /// <returns>false if TTF files are missing (nothing is substituted).</returns>
        public static bool CreateFonts(bool rebuild)
        {
            List<string> missing = MissingTtf();
            if (missing.Count > 0)
            {
                EditorUtility.DisplayDialog("Gold Cards UI",
                    "Nunito TTF files not found in " + GoldCardsPaths.Fonts + ":\n\n" + string.Join("\n", missing) +
                    "\n\nDownload Nunito (OFL) from fonts.google.com/specimen/Nunito and copy the static files " +
                    "Nunito-Black/ExtraBold/Bold/SemiBold.ttf there. No replacement font is used.", "OK");
                return false;
            }

            foreach (string w in Weights)
            {
                string path = FontAssetPath(w);
                var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (!rebuild && existing != null && existing.atlasPadding == AtlasPadding) continue;
                if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path) != null) AssetDatabase.DeleteAsset(path);

                var font = AssetDatabase.LoadAssetAtPath<Font>(TtfPath(w));
                // Sampling 72, padding 24: room for the thick outline + underlay (README asks padding 10+)
                TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 72, AtlasPadding, GlyphRenderMode.SDFAA, 2048, 2048,
                    AtlasPopulationMode.Dynamic, true);
                asset.name = $"Nunito-{w} SDF";

                AssetDatabase.CreateAsset(asset, path);
                asset.atlasTextures[0].name = asset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
                asset.material.name = asset.name + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);

                if (!asset.TryAddCharacters(CharacterSet, out string missingChars) && !string.IsNullOrEmpty(missingChars))
                    Debug.LogWarning($"[GoldCards] Nunito-{w} has no glyphs for: {missingChars}");

                foreach (Texture2D tex in asset.atlasTextures)
                    if (tex != null) EditorUtility.SetDirty(tex);
                EditorUtility.SetDirty(asset.material);
                EditorUtility.SetDirty(asset);
            }

            AssetDatabase.SaveAssets();
            return true;
        }

        public static TMP_FontAsset Font(string weight) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath(weight));

        // ------------------------------------------------------------------ material presets

        private struct Preset
        {
            public string Name;
            public Color Color;
            public float Outline;   // _OutlineWidth (fraction of the SDF spread)
            public float OffsetY;   // _UnderlayOffsetY (negative = down)
        }

        // TMP SDF math (sampling 72, padding P = 24): face edge moves out by Dilate*P texels, the outline spans
        // +-Outline*P around it. FaceDilate == Outline puts the whole stroke outside the glyph:
        // stroke = 2*Outline*P texels = 2*Outline*P * size/72 px; underlay dilate 2*Outline matches the stroke,
        // its offset is OffsetY*25 texels. The face itself is drawn on top by TMPStrokeFill (paint-order stroke fill).
        // Targets measured on the browser render of html/ (design px): title stroke ~2.5 + shadow ~3 at 36 px,
        // values ~2 + 2 at ~30 px, buttons ~2 + 2 at ~22-34 px, tags / medals ~2 + 2 at ~18-20 px.
        private static readonly Preset[] Presets =
        {
            new Preset { Name = "Nunito_Title", Color = Hex("06123A"), Outline = 0.105f, OffsetY = -0.24f },
            new Preset { Name = "Nunito_Value", Color = Hex("06123A"), Outline = 0.1f, OffsetY = -0.19f },
            new Preset { Name = "Nunito_BtnGold", Color = Hex("9C5A0B"), Outline = 0.11f, OffsetY = -0.2f },
            new Preset { Name = "Nunito_BtnBlue", Color = Hex("0C3A80"), Outline = 0.11f, OffsetY = -0.2f },
            new Preset { Name = "Nunito_Tag", Color = Hex("5A2206"), Outline = 0.13f, OffsetY = -0.22f },
            new Preset { Name = "Nunito_MedalGold", Color = Hex("5C340A"), Outline = 0.12f, OffsetY = -0.2f },
            new Preset { Name = "Nunito_MedalSilver", Color = Hex("2A3550"), Outline = 0.12f, OffsetY = -0.2f },
            new Preset { Name = "Nunito_MedalBronze", Color = Hex("4A2008"), Outline = 0.12f, OffsetY = -0.2f },
        };

        public static string MaterialPath(string preset) => $"{GoldCardsPaths.Materials}/{preset}.mat";

        public static void CreateMaterials()
        {
            TMP_FontAsset black = Font("Black");
            if (black == null) return;

            foreach (Preset p in Presets)
            {
                string path = MaterialPath(p.Name);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool create = mat == null;
                if (create) mat = new Material(black.material);
                else mat.shader = black.material.shader;

                mat.name = p.Name;
                mat.SetTexture(ShaderUtilities.ID_MainTex, black.atlasTexture);
                mat.SetFloat(ShaderUtilities.ID_GradientScale, black.atlasPadding + 1);
                mat.SetFloat(ShaderUtilities.ID_TextureWidth, black.atlasWidth);
                mat.SetFloat(ShaderUtilities.ID_TextureHeight, black.atlasHeight);
                mat.SetColor(ShaderUtilities.ID_FaceColor, Color.white);

                mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
                mat.SetColor(ShaderUtilities.ID_OutlineColor, p.Color);
                mat.SetFloat(ShaderUtilities.ID_OutlineWidth, p.Outline);
                mat.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0f);
                mat.SetFloat(ShaderUtilities.ID_FaceDilate, p.Outline);

                // "stroke + shifted copy without blur" = Underlay, softness 0, dilated to cover the outline
                mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                mat.SetColor(ShaderUtilities.ID_UnderlayColor, p.Color);
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, p.OffsetY);
                mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 2f * p.Outline);
                mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);

                ShaderUtilities.UpdateShaderRatios(mat);

                if (create) AssetDatabase.CreateAsset(mat, path);
                else EditorUtility.SetDirty(mat);
            }
        }

        public static Material Material(string preset) => AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(preset));

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }
    }

    public static class GoldCardsPaths
    {
        public const string Root = "Assets/UI/GoldCards";
        public const string Sprites = Root + "/Sprites";
        public const string Glyphs = Root + "/Glyphs";
        public const string Icons = Root + "/Icons";
        public const string Fonts = Root + "/Fonts";
        public const string Materials = Root + "/Materials";
        public const string Prefabs = Root + "/Prefabs";
        public const string Parts = Prefabs + "/Parts";
        public const string Scenes = Root + "/Scenes";

        public static bool IsUiTexture(string path) =>
            path.StartsWith(Sprites + "/") || path.StartsWith(Glyphs + "/") || path.StartsWith(Icons + "/");
    }
}
