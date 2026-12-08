using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GoldCards.UI.EditorTools
{
    /// <summary>
    /// Builders for the shared Gold Cards parts (README step 3). All sizes are design pixels.
    /// Every layout group controls child width/height; fixed sizes come from LayoutElement.
    /// </summary>
    public static class GoldCardsUIKit
    {
        // ------------------------------------------------------------------ tokens

        public static readonly Color White = Color.white;
        public static readonly Color Label = GoldCardsImporter.Hex("D6E6FF");
        public static readonly Color Foot = GoldCardsImporter.Hex("9FB8E8");
        public static readonly Color Accent = GoldCardsImporter.Hex("FFD23A");
        public static readonly Color Rim = GoldCardsImporter.Hex("4CBCFF");
        public static readonly Color ChipBg = GoldCardsImporter.Hex("0F2466");
        public static readonly Color Track = GoldCardsImporter.Hex("081745");
        public static readonly Color SwapIcon = GoldCardsImporter.Hex("7CDCFF");
        public static readonly Color NavyOutline = GoldCardsImporter.Hex("06123A");
        public static readonly Color OwnName = GoldCardsImporter.Hex("FFE27A");
        public static readonly Color Background = GoldCardsImporter.Hex("080D26");

        public const string Black = "Black";
        public const string ExtraBold = "ExtraBold";
        public const string Bold = "Bold";
        public const string SemiBold = "SemiBold";

        public const float WindowWidth = 660f;
        /// <summary>Canvas reference 1080 wide: 660-wide window takes ~82% of the screen.</summary>
        public const float WindowScale = 1.34f;

        // ------------------------------------------------------------------ assets

        public static Sprite Spr(string name) => Load(GoldCardsPaths.Sprites, name);
        public static Sprite Glyph(string name) => Load(GoldCardsPaths.Glyphs, name);
        public static Sprite Icon(string name) => Load(GoldCardsPaths.Icons, name);

        private static Sprite Load(string dir, string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{dir}/{name}.png");
            if (s == null) throw new Exception($"[GoldCards] Sprite {dir}/{name}.png not found (run '1. Reimport Sprites').");
            return s;
        }

        // ------------------------------------------------------------------ primitives

        public static RectTransform NewUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            return rt;
        }

        public static T GetOrAdd<T>(Component c) where T : Component
        {
            var t = c.GetComponent<T>();
            return t != null ? t : c.gameObject.AddComponent<T>();
        }

        public static Image Img(Transform parent, string name, Sprite sprite, bool sliced = false, Color? color = null, bool raycast = false)
        {
            RectTransform rt = NewUI(name, parent);
            rt.gameObject.AddComponent<CanvasRenderer>();
            var img = rt.gameObject.AddComponent<Image>();
            SetSprite(img, sprite, sliced);
            img.color = color ?? Color.white;
            img.raycastTarget = raycast;
            return img;
        }

        public static void SetSprite(Image img, Sprite sprite, bool sliced)
        {
            img.sprite = sprite;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.fillCenter = true;
            img.preserveAspect = !sliced && sprite != null;
            img.pixelsPerUnitMultiplier = 1f;
        }

        /// <summary>Fixed size (w/h &gt;= 0), flexible (flexW/flexH &gt;= 0).</summary>
        public static LayoutElement Size(Component c, float w = -1, float h = -1, float flexW = -1, float flexH = -1)
        {
            var le = GetOrAdd<LayoutElement>(c);
            if (w >= 0) { le.minWidth = w; le.preferredWidth = w; }
            if (h >= 0) { le.minHeight = h; le.preferredHeight = h; }
            if (flexW >= 0) le.flexibleWidth = flexW;
            if (flexH >= 0) le.flexibleHeight = flexH;
            return le;
        }

        /// <summary>Takes the remaining width, can shrink to 0 (ellipsis / wrapping texts, fields).</summary>
        public static LayoutElement Flex(Component c)
        {
            var le = GetOrAdd<LayoutElement>(c);
            le.minWidth = 0f;
            le.preferredWidth = 0f;
            le.flexibleWidth = 1f;
            return le;
        }

        public static void IgnoreLayout(Component c) => GetOrAdd<LayoutElement>(c).ignoreLayout = true;

        public static HorizontalLayoutGroup H(Component c, int l, int r, int t, int b, float spacing, TextAnchor align, bool expandW = false)
        {
            var g = GetOrAdd<HorizontalLayoutGroup>(c);
            g.padding = new RectOffset(l, r, t, b);
            g.spacing = spacing;
            g.childAlignment = align;
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = expandW;
            g.childForceExpandHeight = false;
            return g;
        }

        public static VerticalLayoutGroup V(Component c, int l, int r, int t, int b, float spacing, TextAnchor align, bool expandW = true)
        {
            var g = GetOrAdd<VerticalLayoutGroup>(c);
            g.padding = new RectOffset(l, r, t, b);
            g.spacing = spacing;
            g.childAlignment = align;
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = expandW;
            g.childForceExpandHeight = false;
            return g;
        }

        public static void Stretch(RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        public static RectTransform Spacer(Transform parent, float h = -1, float w = -1, float flexW = -1)
        {
            RectTransform rt = NewUI("Spacer", parent);
            Size(rt, w, h, flexW);
            return rt;
        }

        // ------------------------------------------------------------------ text

        public static TextMeshProUGUI Txt(Transform parent, string name, string text, string weight, float size, Color color,
            string preset = null, TextAlignmentOptions align = TextAlignmentOptions.Center, bool wrap = false)
        {
            RectTransform rt = NewUI(name, parent);
            rt.gameObject.AddComponent<CanvasRenderer>();
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = GoldCardsImporter.Font(weight);
            if (preset != null)
            {
                Material m = GoldCardsImporter.Material(preset);
                if (m != null) t.fontSharedMaterial = m;
            }
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = true;
            t.raycastTarget = false;
            t.margin = Vector4.zero;
            // outlined text: stroke layer here, clean face drawn on top by a child (CSS paint-order: stroke fill)
            if (preset != null) rt.gameObject.AddComponent<TMPStrokeFill>();
            return t;
        }

        /// <summary>Numbers / scores: Black + Nunito_Value (white, navy outline + underlay).</summary>
        public static TextMeshProUGUI Value(Transform parent, string name, string text, float size,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
            => Txt(parent, name, text, Black, size, White, "Nunito_Value", align);

        /// <summary>Ellipsis text that takes the remaining width of a row.</summary>
        public static TextMeshProUGUI NameText(Transform parent, string text, float size, Color color)
        {
            TextMeshProUGUI t = Txt(parent, "NameText", text, ExtraBold, size, color, null, TextAlignmentOptions.Left);
            t.overflowMode = TextOverflowModes.Ellipsis;
            Flex(t);
            return t;
        }

        public static Image IconImg(Transform parent, string name, Sprite sprite, float w, float h = -1, Color? color = null)
        {
            Image img = Img(parent, name, sprite, false, color);
            img.preserveAspect = true;
            Size(img, w, h < 0 ? w : h);
            ((RectTransform)img.transform).sizeDelta = new Vector2(w, h < 0 ? w : h);
            return img;
        }

        public static string TitleText(string white, string accent)
            => string.IsNullOrEmpty(white) ? $"<color=#FFD23A>{accent}</color>" : $"{white} <color=#FFD23A>{accent}</color>";

        // ------------------------------------------------------------------ GlossyButton

        public class Btn
        {
            public RectTransform Root;
            public Image Image;
            public Button Button;
            public RectTransform Content;
        }

        /// <param name="color">gold | blue | red | grey</param>
        /// <param name="radius">16 | 18 | 24 | 28</param>
        /// <param name="faceH">height without the bottom lip</param>
        /// <param name="width">&gt;0 fixed, 0 flexible, &lt;0 auto (content + padX)</param>
        public static Btn GlossyButton(Transform parent, string name, string color, int radius, float faceH, float width, int padX,
            bool asToggle = false)
        {
            string sprite = $"btn_{color}_r{radius}";
            float lip = GoldCardsImporter.Lip(sprite);
            if (lip <= 0f) lip = 7f;

            var b = new Btn();
            b.Image = Img(parent, name, Spr(sprite), true, null, true);
            b.Root = (RectTransform)b.Image.transform;
            b.Root.sizeDelta = new Vector2(width > 0 ? width : 120f, faceH + lip);

            if (!asToggle)
            {
                b.Button = b.Root.gameObject.AddComponent<Button>();
                b.Button.transition = Selectable.Transition.None;
                b.Button.targetGraphic = b.Image;
                var nav = b.Button.navigation;
                nav.mode = Navigation.Mode.None;
                b.Button.navigation = nav;
            }
            b.Root.gameObject.AddComponent<ButtonPressEffect>();

            // content area = face (the lip is excluded by bottom padding -> content is lifted by lip/2)
            HorizontalLayoutGroup hlg = H(b.Root, padX, padX, 0, Mathf.RoundToInt(lip), 0, TextAnchor.MiddleCenter, true);
            hlg.childForceExpandHeight = true;

            LayoutElement le = Size(b.Root, -1, faceH + lip);
            // the root HLG has childForceExpandWidth, which would report flexibleWidth = 1: override it
            if (width > 0) { le.minWidth = le.preferredWidth = width; le.flexibleWidth = 0; }
            else if (width == 0) { le.minWidth = 0; le.flexibleWidth = 1; }
            else le.flexibleWidth = 0;

            Image gloss = Img(b.Root, "Gloss", Spr($"gloss_r{radius}"), true, new Color(1f, 1f, 1f, 0.30f));
            IgnoreLayout(gloss);
            var grt = (RectTransform)gloss.transform;
            grt.anchorMin = new Vector2(0f, 1f);
            grt.anchorMax = new Vector2(1f, 1f);
            grt.pivot = new Vector2(0.5f, 1f);
            grt.sizeDelta = new Vector2(-18f, Mathf.Round(faceH * 0.42f));
            grt.anchoredPosition = new Vector2(0f, -4f);

            b.Content = NewUI("Content", b.Root);
            H(b.Content, 0, 0, 0, 0, 12, TextAnchor.MiddleCenter);
            return b;
        }

        public static TextMeshProUGUI ButtonLabel(Btn b, string text, float size, string color, bool wrap = false)
        {
            string preset = color == "gold" ? "Nunito_BtnGold" : "Nunito_BtnBlue";
            TextMeshProUGUI t = Txt(b.Content, "Label", text.ToUpperInvariant(), Black, size, White, preset,
                TextAlignmentOptions.Center, wrap);
            t.fontStyle = FontStyles.UpperCase;
            t.characterSpacing = 2f;
            if (wrap) Flex(t);
            return t;
        }

        public static Image ButtonGlyph(Btn b, Sprite glyph, float size, Color? color = null)
            => IconImg(b.Content, "Glyph", glyph, size, size, color ?? White);

        public static Btn CloseButton(RectTransform window)
        {
            Btn b = GlossyButton(window, "CloseButton", "red", 18, 62, 62, 0);
            IgnoreLayout(b.Root);
            // face centre 12 px inside the top-right corner (measured on reference/), rect centre lower by lip/2
            Place(b.Root, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-12f, -15.5f), new Vector2(62f, 69f));
            ButtonGlyph(b, Glyph("close_x"), 26);
            b.Root.SetAsLastSibling();
            return b;
        }

        // ------------------------------------------------------------------ WindowShell

        public class Shell
        {
            public RectTransform Root;
            public TextMeshProUGUI Title;
        }

        /// <param name="title">null = no header (UpgradeWindow)</param>
        public static Shell WindowShell(string name, string title, Transform parent = null)
        {
            var s = new Shell();
            Image panel = Img(parent, name, Spr("panel"), true, null, true);
            s.Root = (RectTransform)panel.transform;
            Place(s.Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(WindowWidth, 800f));
            s.Root.localScale = Vector3.one * WindowScale;

            // README padding (32/30/36 + 12 lip) + the 5 px dark outline baked into panel.png
            int top = title == null ? 41 : 35;
            V(s.Root, 37, 37, top, 53, 18, TextAnchor.UpperCenter);
            var fitter = s.Root.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            if (title == null) return s;

            RectTransform header = NewUI("Header", s.Root);
            V(header, 0, 0, 0, 0, 0, TextAnchor.UpperLeft);

            RectTransform row = NewUI("HeaderRow", header);
            H(row, 4, 60, 0, 14, 16, TextAnchor.MiddleLeft);
            IconImg(row, "Icon", Icon("diamond"), 58);
            s.Title = Txt(row, "Title", title, Black, 36, White, "Nunito_Title", TextAlignmentOptions.Left, true);
            s.Title.lineSpacing = -8f;
            Flex(s.Title);

            Image divider = Img(header, "HeaderDivider", null, false, Rim);
            Size(divider, -1, 3);
            return s;
        }

        // ------------------------------------------------------------------ Row / Plate / Field / Capsule

        public static RectTransform Row(Transform parent, string name, float height = 80f, string sprite = "row")
        {
            Image img = Img(parent, name, Spr(sprite), true);
            var rt = (RectTransform)img.transform;
            H(rt, 10, 18, 6, 6, 14, TextAnchor.MiddleLeft);
            Size(rt, -1, height);
            return rt;
        }

        public static TextMeshProUGUI RowLabel(Transform row, string text)
        {
            TextMeshProUGUI t = Txt(row, "Label", text, ExtraBold, 23, Label, null, TextAlignmentOptions.Left);
            t.overflowMode = TextOverflowModes.Ellipsis;
            Flex(t);
            return t;
        }

        public static RectTransform Chip(Transform row, Sprite icon, float iconSize, Color? iconColor = null)
        {
            Image chip = Img(row, "Chip", Spr("circle_white"), false, ChipBg);
            Size(chip, 52, 52);
            Image i = Img(chip.transform, "Icon", icon, false, iconColor ?? White);
            Place((RectTransform)i.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(iconSize, iconSize));
            return (RectTransform)chip.transform;
        }

        public static RectTransform ValueGroup(Transform row)
        {
            RectTransform g = NewUI("ValueGroup", row);
            H(g, 0, 0, 0, 0, 10, TextAnchor.MiddleRight);
            return g;
        }

        /// <summary>Plate with 3 px border; VLG centred column.</summary>
        public static RectTransform Plate(Transform parent, string name, int padV, int padH, float spacing)
        {
            Image img = Img(parent, name, Spr("plate"), true);
            var rt = (RectTransform)img.transform;
            V(rt, padH + 3, padH + 3, padV + 3, padV + 3, spacing, TextAnchor.UpperCenter, false);
            return rt;
        }

        public static RectTransform Field(Transform parent, string name, float height = 58f)
        {
            Image img = Img(parent, name, Spr("field"), true);
            var rt = (RectTransform)img.transform;
            H(rt, 12, 12, 0, 0, 10, TextAnchor.MiddleCenter);
            Size(rt, -1, height);
            Flex(rt);
            return rt;
        }

        public static RectTransform CapsuleDark(Transform parent, string name, int padH, int padV, float spacing)
        {
            Image img = Img(parent, name, Spr("capsule_dark"), true);
            var rt = (RectTransform)img.transform;
            H(rt, padH, padH, padV, padV, spacing, TextAnchor.MiddleCenter);
            return rt;
        }

        // ------------------------------------------------------------------ Dropdown / InputCapsule

        public static TMP_Dropdown Dropdown(Transform parent, string name, string[] options)
        {
            Image bg = Img(parent, name, Spr("dropdown"), true, null, true);
            var rt = (RectTransform)bg.transform;
            Size(rt, -1, 64, 1);
            var dd = rt.gameObject.AddComponent<TMP_Dropdown>();
            dd.transition = Selectable.Transition.None;
            dd.targetGraphic = bg;

            TextMeshProUGUI caption = Txt(rt, "Label", options.Length > 0 ? options[0] : "", ExtraBold, 26, White, null, TextAlignmentOptions.Left);
            caption.overflowMode = TextOverflowModes.Ellipsis;
            Stretch(caption.rectTransform, 27, 0, 64, 0);

            Image arrow = Img(rt, "Arrow", Glyph("chevron_down"));
            Place((RectTransform)arrow.transform, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-41f, 0f), new Vector2(28f, 28f));

            // template (hidden list)
            Image tplImg = Img(rt, "Template", Spr("row"), true, null, true);
            var template = (RectTransform)tplImg.transform;
            template.anchorMin = new Vector2(0f, 0f);
            template.anchorMax = new Vector2(1f, 0f);
            template.pivot = new Vector2(0.5f, 1f);
            template.anchoredPosition = new Vector2(0f, -4f);
            template.sizeDelta = new Vector2(0f, 220f);
            var tplScroll = template.gameObject.AddComponent<ScrollRect>();
            tplScroll.horizontal = false;
            tplScroll.movementType = ScrollRect.MovementType.Clamped;
            tplScroll.scrollSensitivity = 30f;

            RectTransform viewport = NewUI("Viewport", template);
            Stretch(viewport, 6, 6, 6, 6);
            viewport.gameObject.AddComponent<RectMask2D>();

            RectTransform content = NewUI("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 52f);

            RectTransform item = NewUI("Item", content);
            item.anchorMin = new Vector2(0f, 0.5f);
            item.anchorMax = new Vector2(1f, 0.5f);
            item.sizeDelta = new Vector2(0f, 52f);
            var toggle = item.gameObject.AddComponent<Toggle>();

            Image itemBg = Img(item, "Item Background", null, false, Color.white, true);
            Stretch((RectTransform)itemBg.transform);
            Image check = Img(item, "Item Checkmark", Glyph("check"), false, Accent);
            Place((RectTransform)check.transform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, 0f), new Vector2(26f, 26f));
            TextMeshProUGUI itemLabel = Txt(item, "Item Label", "Option", ExtraBold, 24, White, null, TextAlignmentOptions.Left);
            itemLabel.overflowMode = TextOverflowModes.Ellipsis;
            Stretch(itemLabel.rectTransform, 56, 0, 16, 0);

            toggle.targetGraphic = itemBg;
            toggle.graphic = check;
            toggle.isOn = true;
            var colors = toggle.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = new Color32(0x4c, 0xbc, 0xff, 0x55);
            colors.pressedColor = new Color32(0x4c, 0xbc, 0xff, 0x88);
            colors.selectedColor = new Color32(0x4c, 0xbc, 0xff, 0x33);
            colors.colorMultiplier = 1f;
            toggle.colors = colors;

            tplScroll.viewport = viewport;
            tplScroll.content = content;
            template.gameObject.SetActive(false);

            dd.template = template;
            dd.captionText = caption;
            dd.itemText = itemLabel;
            dd.options.Clear();
            foreach (string o in options) dd.options.Add(new TMP_Dropdown.OptionData(o));
            dd.SetValueWithoutNotify(0);
            return dd;
        }

        public static TMP_InputField InputCapsule(Transform parent, string name, string placeholder)
        {
            Image bg = Img(parent, name, Spr("input_capsule"), true, null, true);
            var rt = (RectTransform)bg.transform;
            Size(rt, -1, 56);
            Flex(rt);

            RectTransform area = NewUI("Text Area", rt);
            Stretch(area, 26, 4, 26, 4);
            area.gameObject.AddComponent<RectMask2D>();

            TextMeshProUGUI ph = Txt(area, "Placeholder", placeholder, Bold, 20, new Color(1f, 1f, 1f, 0.5f), null, TextAlignmentOptions.Left);
            Stretch(ph.rectTransform);
            TextMeshProUGUI text = Txt(area, "Text", "", Bold, 20, White, null, TextAlignmentOptions.Left);
            Stretch(text.rectTransform);

            var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.transition = Selectable.Transition.None;
            input.targetGraphic = bg;
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = ph;
            input.fontAsset = GoldCardsImporter.Font(Bold);
            input.pointSize = 20;
            input.customCaretColor = true;
            input.caretColor = White;
            input.selectionColor = new Color32(0x4c, 0xbc, 0xff, 0x80);
            input.lineType = TMP_InputField.LineType.SingleLine;
            return input;
        }

        // ------------------------------------------------------------------ Medal / Avatar

        public static readonly string[] MedalSprites = { "medal_gold", "medal_silver", "medal_bronze", "circle_white" };
        public static readonly string[] MedalPresets = { "Nunito_MedalGold", "Nunito_MedalSilver", "Nunito_MedalBronze", null };
        public static readonly string[] Rings = { "ring_gold", "ring_silver", "ring_bronze", "ring_blue" };
        public static readonly string[] RingsSquare = { "ring_sq_gold", "ring_sq_silver", "ring_sq_bronze", "ring_sq_blue" };

        public static int Style(int rank) => rank >= 1 && rank <= 3 ? rank - 1 : 3;

        public class MedalParts
        {
            public RectTransform Root;
            public Image Image;
            public TextMeshProUGUI Text;
            public float Lift;
        }

        /// <param name="d">medal diameter (face)</param>
        /// <param name="style">0 gold, 1 silver, 2 bronze, 3 plain circle</param>
        public static MedalParts Medal(Transform parent, string name, float d, float fontSize, int style, string text)
        {
            var m = new MedalParts();
            float h = Mathf.Round(d * 67f / 64f);
            m.Lift = (h - d) * 0.5f;

            m.Image = Img(parent, name, Spr(MedalSprites[style]), false, style == 3 ? Track : White);
            m.Image.preserveAspect = true;
            m.Root = (RectTransform)m.Image.transform;
            m.Root.sizeDelta = new Vector2(d, h);
            Size(m.Root, d, h);

            string preset = MedalPresets[style];
            m.Text = Txt(m.Root, "Number", text, Black, fontSize, style == 3 ? Label : White, preset);
            Stretch(m.Text.rectTransform);
            m.Text.rectTransform.anchoredPosition = new Vector2(0f, style == 3 ? 0f : m.Lift);
            return m;
        }

        public class AvatarParts
        {
            public RectTransform Root;
            public Image Ring;
            public Image Avatar;
        }

        public static AvatarParts AvatarBox(Transform parent, string name, float size, string ringSprite, bool square)
        {
            var a = new AvatarParts();
            float outer = Mathf.Round(size * 138f / 128f);
            a.Root = NewUI(name, parent);
            a.Root.sizeDelta = new Vector2(outer, outer);
            Size(a.Root, outer, outer);

            Image mask = Img(a.Root, "Mask", Spr(square ? "mask_r18" : "circle_white"));
            Place((RectTransform)mask.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            a.Avatar = Img(mask.transform, "Avatar", Icon("prof_avatar"));
            a.Avatar.preserveAspect = false;
            Stretch((RectTransform)a.Avatar.transform);

            a.Ring = Img(a.Root, "Ring", Spr(ringSprite));
            Stretch((RectTransform)a.Ring.transform);
            return a;
        }

        // ------------------------------------------------------------------ ScrollList

        public class Scroll
        {
            public RectTransform Root;
            public ScrollRect ScrollRect;
            public RectTransform Content;
        }

        public static Scroll ScrollList(Transform parent, string name, float height, float spacing)
        {
            var s = new Scroll();
            s.Root = NewUI(name, parent);
            Size(s.Root, -1, height, 1);
            s.ScrollRect = s.Root.gameObject.AddComponent<ScrollRect>();
            s.ScrollRect.horizontal = false;
            s.ScrollRect.vertical = true;
            s.ScrollRect.movementType = ScrollRect.MovementType.Elastic;
            s.ScrollRect.scrollSensitivity = 30f;

            // viewport: list | 12 gap | 8 scrollbar
            Image vp = Img(s.Root, "Viewport", null, false, new Color(1f, 1f, 1f, 0f), true);
            var vpRt = (RectTransform)vp.transform;
            Stretch(vpRt, 0, 0, 20, 0);
            vp.gameObject.AddComponent<RectMask2D>();

            s.Content = NewUI("Content", vpRt);
            s.Content.anchorMin = new Vector2(0f, 1f);
            s.Content.anchorMax = new Vector2(1f, 1f);
            s.Content.pivot = new Vector2(0.5f, 1f);
            s.Content.sizeDelta = Vector2.zero;
            V(s.Content, 0, 0, 0, 0, spacing, TextAnchor.UpperCenter);
            var fitter = s.Content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Image track = Img(s.Root, "Scrollbar", Spr("capsule_dark"), true, null, true);
            track.pixelsPerUnitMultiplier = 5f; // 20 px caps -> 4 px for an 8 px bar
            var trackRt = (RectTransform)track.transform;
            trackRt.anchorMin = new Vector2(1f, 0f);
            trackRt.anchorMax = new Vector2(1f, 1f);
            trackRt.pivot = new Vector2(1f, 0.5f);
            trackRt.sizeDelta = new Vector2(8f, 0f);
            trackRt.anchoredPosition = Vector2.zero;

            RectTransform area = NewUI("Sliding Area", trackRt);
            Stretch(area);
            Image handle = Img(area, "Handle", Spr("capsule_white"), true, Rim, true);
            handle.pixelsPerUnitMultiplier = 5f;
            Stretch((RectTransform)handle.transform);

            var sb = track.gameObject.AddComponent<Scrollbar>();
            sb.handleRect = (RectTransform)handle.transform;
            sb.targetGraphic = handle;
            sb.transition = Selectable.Transition.None;
            sb.SetDirection(Scrollbar.Direction.BottomToTop, false);
            var nav = sb.navigation;
            nav.mode = Navigation.Mode.None;
            sb.navigation = nav;

            s.ScrollRect.viewport = vpRt;
            s.ScrollRect.content = s.Content;
            s.ScrollRect.verticalScrollbar = sb;
            s.ScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            return s;
        }

        // ------------------------------------------------------------------ misc

        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
        }

        /// <summary>Assigns [SerializeField] references by name.</summary>
        public static void Bind(Object target, params (string field, object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in refs)
            {
                SerializedProperty p = so.FindProperty(field);
                if (p == null)
                {
                    Debug.LogError($"[GoldCards] {target.GetType().Name}.{field} not found");
                    continue;
                }

                switch (value)
                {
                    case Object o:
                        p.objectReferenceValue = o;
                        break;
                    case Object[] arr:
                        p.arraySize = arr.Length;
                        for (int i = 0; i < arr.Length; i++)
                            p.GetArrayElementAtIndex(i).objectReferenceValue = arr[i];
                        break;
                    case float f:
                        p.floatValue = f;
                        break;
                    case bool b:
                        p.boolValue = b;
                        break;
                    case string s:
                        p.stringValue = s;
                        break;
                    case Color c:
                        p.colorValue = c;
                        break;
                    case null:
                        p.objectReferenceValue = null;
                        break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
