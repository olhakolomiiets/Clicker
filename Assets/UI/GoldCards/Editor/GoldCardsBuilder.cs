using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static GoldCards.UI.EditorTools.GoldCardsUIKit;
using Object = UnityEngine.Object;

namespace GoldCards.UI.EditorTools
{
    /// <summary>
    /// README steps 3, 4 and 6: Parts prefabs, the 9 window prefabs and the GoldCardsPreview scene.
    /// Menu: Tools/Gold Cards UI. Safe to run again: prefabs are overwritten (GUIDs kept).
    /// </summary>
    public static class GoldCardsBuilder
    {
        private static readonly string[] WindowOrder =
        {
            "ExchangeWindow", "SettingsWindow", "UpgradeWindow", "PlanetReadyWindow", "TimeAwayWindow",
            "LeaderboardWindow", "LeaderboardPodiumWindow", "LeaderboardMedalsWindow", "LeaderboardFramesWindow",
        };

        // ------------------------------------------------------------------ menu

        [MenuItem("Tools/Gold Cards UI/Build All (sprites, fonts, prefabs, scene)", priority = 0)]
        public static void BuildAll()
        {
            GoldCardsImporter.ReimportSprites();
            if (!GoldCardsImporter.CreateFonts(false)) return;
            GoldCardsImporter.CreateMaterials();
            AssetDatabase.SaveAssets();
            if (!BuildPrefabs()) return;
            BuildPreviewScene();
        }

        [MenuItem("Tools/Gold Cards UI/3. Build Prefabs", priority = 3)]
        public static void BuildPrefabsMenu() => BuildPrefabs();

        [MenuItem("Tools/Gold Cards UI/4. Build Preview Scene", priority = 4)]
        public static void BuildPreviewSceneMenu() => BuildPreviewScene();

        public static bool BuildPrefabs()
        {
            if (!CheckFonts()) return false;
            EnsureFolder(GoldCardsPaths.Prefabs);
            EnsureFolder(GoldCardsPaths.Parts);

            // temporary scene, made active so that new GameObjects never land in the user's open scene
            Scene previousActive = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            if (!temp.IsValid())
            {
                EditorUtility.DisplayDialog("Gold Cards UI", "Could not create a temporary scene. Save the open scene and try again.", "OK");
                return false;
            }
            SceneManager.SetActiveScene(temp);
            try
            {
                Transform canvas = CreateCanvas(temp, "BuildCanvas").transform;

                // ---- Parts (README step 3)
                SavePart(canvas, "WindowShell", p => { Shell s = WindowShell("WindowShell", TitleText("Window", "Title"), p); CloseButton(s.Root); return s.Root; });
                SavePart(canvas, "GlossyButtonGold", p => { Btn b = GlossyButton(p, "GlossyButtonGold", "gold", 24, 78, -1, 26); ButtonLabel(b, "Button", 32, "gold"); return b.Root; });
                SavePart(canvas, "GlossyButtonBlue", p => { Btn b = GlossyButton(p, "GlossyButtonBlue", "blue", 24, 78, -1, 26); ButtonLabel(b, "Button", 32, "blue"); return b.Root; });
                SavePart(canvas, "IconButtonBlue", p => { Btn b = GlossyButton(p, "IconButtonBlue", "blue", 16, 58, 58, 0); ButtonGlyph(b, Glyph("plus"), 26); return b.Root; });
                SavePart(canvas, "CloseButton", p => { RectTransform w = NewUI("tmp", p); return CloseButton(w).Root; });
                SavePart(canvas, "Row", p => { RectTransform r = Row(p, "Row"); Width(r, 586); RowLabel(r, "Label"); Value(ValueGroup(r), "Value", "1000", 26); return r; });
                SavePart(canvas, "Plate", p => { RectTransform pl = Plate(p, "Plate", 16, 18, 12); Width(pl, 586); Txt(pl, "Label", "Label", ExtraBold, 22, Label); return pl; });
                SavePart(canvas, "Dropdown", p => { var d = Dropdown(p, "Dropdown", new[] { "Option A", "Option B" }); Width((RectTransform)d.transform, 586); return (RectTransform)d.transform; });
                SavePart(canvas, "Field", p => { RectTransform f = Field(p, "Field"); Width(f, 300); Value(f, "Value", "458 087", 30); return f; });
                SavePart(canvas, "InputCapsule", p => { var i = InputCapsule(p, "InputCapsule", "Enter Code"); Width((RectTransform)i.transform, 500); return (RectTransform)i.transform; });
                SavePart(canvas, "CapsuleDark", p => { RectTransform c = CapsuleDark(p, "CapsuleDark", 16, 6, 10); Value(c, "Value", "1000000", 24); return c; });
                SavePart(canvas, "MedalGold", p => Medal(p, "MedalGold", 44, 22, 0, "1").Root);
                SavePart(canvas, "MedalPlain", p => Medal(p, "MedalPlain", 44, 22, 3, "4").Root);
                SavePart(canvas, "AvatarCircle", p => AvatarBox(p, "AvatarCircle", 52, "ring_blue", false).Root);
                SavePart(canvas, "AvatarSquare", p => AvatarBox(p, "AvatarSquare", 66, "ring_sq_blue", true).Root);
                SavePart(canvas, "ScrollList", p => { Scroll s = ScrollList(p, "ScrollList", 400, 8); Width(s.Root, 586); return s.Root; });

                // ---- leaderboard row prefabs (used by LeaderboardView.Populate)
                var rowPlain = SaveRow(canvas, "LeaderboardRowPlain", p => RowPlain(p, 100));
                var rowSmall = SaveRow(canvas, "LeaderboardRowSmall", p => RowSmall(p, 4));
                var rowMedal = SaveRow(canvas, "LeaderboardRowMedal", p => RowMedal(p, 4));
                var rowFrame = SaveRow(canvas, "LeaderboardRowFrame", p => RowFrame(p, 4));
                SaveRow(canvas, "LeaderboardRowOwn", p => RowOwn(p, 100));

                // ---- windows (README step 4)
                SaveWindow(canvas, BuildExchange);
                SaveWindow(canvas, BuildSettings);
                SaveWindow(canvas, BuildUpgrade);
                SaveWindow(canvas, BuildPlanetReady);
                SaveWindow(canvas, BuildTimeAway);
                SaveWindow(canvas, p => BuildLeaderboard(p, rowPlain));
                SaveWindow(canvas, p => BuildLeaderboardPodium(p, rowSmall));
                SaveWindow(canvas, p => BuildLeaderboardMedals(p, rowMedal));
                SaveWindow(canvas, p => BuildLeaderboardFrames(p, rowFrame));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Gold Cards UI", "Build failed:\n" + e.Message, "OK");
                return false;
            }
            finally
            {
                if (previousActive.IsValid()) SceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(temp, true);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[GoldCards] Prefabs saved to " + GoldCardsPaths.Prefabs);
            return true;
        }

        private static bool CheckFonts()
        {
            foreach (string w in GoldCardsImporter.Weights)
            {
                if (GoldCardsImporter.Font(w) != null) continue;
                EditorUtility.DisplayDialog("Gold Cards UI",
                    "Nunito font assets are missing. Put the Nunito TTF files into " + GoldCardsPaths.Fonts +
                    " and run 'Tools/Gold Cards UI/2. Create Nunito Font Assets + Materials' first.", "OK");
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ 1. Exchange

        private static RectTransform BuildExchange(Transform parent)
        {
            Shell s = WindowShell("ExchangeWindow", TitleText("Interplanetary", "Exchange"), parent);
            RectTransform w = s.Root;
            Sprite battery = Icon("battery"), diamond = Icon("diamond");

            TMP_Dropdown dropdown = Dropdown(w, "PlanetDropdown", new[] { "Option A", "Option B", "Option C" });

            // cards: card | >> | card (big icons stick out above the cards -> 30 px top padding)
            RectTransform cards = NewUI("Cards", w);
            H(cards, 0, 0, 30, 0, 10, TextAnchor.MiddleCenter);
            var (balanceIcon, balanceText) = Card(cards, "BalanceCard", battery, "Planet Balance", "265 00");
            IconImg(cards, "Arrow", Glyph("double_chevron"), 44, 44, Accent);
            var (_, diamondsText) = Card(cards, "DiamondsCard", diamond, "Diamonds", "1");

            // total cost plate
            RectTransform plate = Plate(w, "CostPlate", 16, 18, 12);
            Txt(plate, "TotalCostLabel", "Total Cost", ExtraBold, 22, Label);

            RectTransform costRow = NewUI("CostRow", plate);
            H(costRow, 0, 0, 0, 0, 10, TextAnchor.MiddleCenter);
            Flex(costRow);
            Btn minus = GlossyButton(costRow, "MinusButton", "blue", 16, 58, 58, 0);
            ButtonGlyph(minus, Glyph("minus"), 26);
            RectTransform field = Field(costRow, "TotalCostField");
            Image costIcon = IconImg(field, "CurrencyIcon", battery, 36);
            TextMeshProUGUI totalCost = Value(field, "TotalCostText", "458 087", 30);
            Btn plus = GlossyButton(costRow, "PlusButton", "blue", 16, 58, 58, 0);
            ButtonGlyph(plus, Glyph("plus"), 26);
            Btn max = GlossyButton(costRow, "MaxButton", "gold", 16, 58, -1, 18);
            ButtonLabel(max, "Max", 22, "gold");

            RectTransform rate = CapsuleDark(plate, "RateCapsule", 20, 8, 10);
            IconImg(rate, "SwapIcon", Glyph("swap"), 24, 24, SwapIcon);
            Txt(rate, "RateLabel", "Exchange Rate:", Bold, 18, Label);
            TextMeshProUGUI rateCost = Value(rate, "RateCostText", "256 000", 22);
            Image rateIcon = IconImg(rate, "CurrencyIcon", battery, 28);
            Txt(rate, "Equals", "=", Black, 22, White);
            TextMeshProUGUI rateDiamonds = Value(rate, "RateDiamondsText", "1", 22);
            IconImg(rate, "DiamondIcon", diamond, 28);

            RectTransform wrap = NewUI("ExchangeButtonWrap", w);
            H(wrap, 30, 30, 2, 0, 0, TextAnchor.MiddleCenter, true);
            Btn exchange = GlossyButton(wrap, "ExchangeButton", "gold", 24, 82, 0, 24);
            ButtonGlyph(exchange, Glyph("swap"), 36);
            ButtonLabel(exchange, "Exchange", 34, "gold");

            RectTransform foot = NewUI("Footnote", w);
            H(foot, 0, 0, 0, 0, 10, TextAnchor.MiddleCenter);
            IconImg(foot, "InfoIcon", Glyph("info"), 22, 22, Foot);
            TextMeshProUGUI footText = Txt(foot, "FootnoteText",
                "Every planet has its own exchange rate. Economics is a strange science.", SemiBold, 19, Foot, null,
                TextAlignmentOptions.Center, true);
            Flex(footText);

            Btn close = CloseButton(w);
            var view = w.gameObject.AddComponent<ExchangeWindowView>();
            Bind(view,
                ("closeButton", close.Button),
                ("planetDropdown", dropdown),
                ("balanceText", balanceText),
                ("diamondsText", diamondsText),
                ("totalCostText", totalCost),
                ("rateCostText", rateCost),
                ("rateDiamondsText", rateDiamonds),
                ("footnoteText", footText),
                ("currencyIcons", new Object[] { balanceIcon, costIcon, rateIcon }),
                ("minusButton", minus.Button),
                ("plusButton", plus.Button),
                ("maxButton", max.Button),
                ("exchangeButton", exchange.Button));
            return w;
        }

        private static (Image smallIcon, TextMeshProUGUI value) Card(Transform parent, string name, Sprite icon, string label, string value)
        {
            Image card = Img(parent, name, Spr("card"), true);
            var rt = (RectTransform)card.transform;
            V(rt, 15, 15, 49, 19, 6, TextAnchor.UpperCenter, false);
            Flex(rt);

            Image big = Img(rt, "BigIcon", icon);
            IgnoreLayout(big);
            Place((RectTransform)big.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(72f, 72f));

            Txt(rt, "Label", label, ExtraBold, 21, Label);
            RectTransform row = NewUI("ValueRow", rt);
            H(row, 0, 0, 0, 0, 10, TextAnchor.MiddleCenter);
            Image small = IconImg(row, "CurrencyIcon", icon, 34);
            TextMeshProUGUI text = Value(row, "ValueText", value, 32);
            return (small, text);
        }

        // ------------------------------------------------------------------ 2. Settings

        private static RectTransform BuildSettings(Transform parent)
        {
            Shell s = WindowShell("SettingsWindow", TitleText(null, "Settings"), parent);
            RectTransform w = s.Root;

            RectTransform nameRow = Row(w, "DisplayNameRow");
            TextMeshProUGUI nameLabel = RowLabel(nameRow, "Display Name");
            Btn edit = GlossyButton(nameRow, "EditButton", "gold", 18, 54, -1, 26);
            ButtonLabel(edit, "Edit", 22, "gold");

            RectTransform toggles = NewUI("Toggles", w);
            H(toggles, 0, 0, 8, 6, 56, TextAnchor.MiddleCenter);
            SpriteToggle sound = IconToggle(toggles, "SoundToggle", Icon("sound"), true);
            SpriteToggle vibro = IconToggle(toggles, "VibrationToggle", Icon("vibro"), false);

            RectTransform langPlate = Plate(w, "LanguagePlate", 12, 14, 0);
            RectTransform flags = NewUI("Flags", langPlate);
            H(flags, 0, 0, 0, 0, 0, TextAnchor.MiddleCenter);
            Flex(flags);
            var group = flags.gameObject.AddComponent<ToggleGroup>();
            group.allowSwitchOff = false;
            string[] codes = { "uk", "es", "ru", "ua" };
            var langToggles = new Object[codes.Length];
            for (int i = 0; i < codes.Length; i++)
            {
                if (i > 0) Spacer(flags, -1, 0, 1);
                langToggles[i] = FlagToggle(flags, codes[i], group, i == 0);
            }

            RectTransform links = NewUI("Links", w);
            H(links, 0, 0, 0, 0, 16, TextAnchor.MiddleCenter);
            Btn privacy = GlossyButton(links, "PrivacyPolicyButton", "blue", 18, 54, -1, 20);
            ButtonLabel(privacy, "Privacy Policy", 18, "blue");
            Btn terms = GlossyButton(links, "TermsOfUseButton", "blue", 18, 54, -1, 20);
            ButtonLabel(terms, "Terms of Use", 18, "blue");

            RectTransform codeRow = NewUI("CodeRow", w);
            H(codeRow, 0, 0, 0, 0, 12, TextAnchor.MiddleCenter);
            TMP_InputField input = InputCapsule(codeRow, "CodeInput", "Enter Code");
            Btn submit = GlossyButton(codeRow, "SubmitCodeButton", "gold", 18, 60, 60, 0);
            ButtonGlyph(submit, Glyph("check"), 28);

            Btn close = CloseButton(w);
            var view = w.gameObject.AddComponent<SettingsWindowView>();
            Bind(view,
                ("closeButton", close.Button),
                ("displayNameLabel", nameLabel),
                ("editNameButton", edit.Button),
                ("soundToggle", sound),
                ("vibrationToggle", vibro),
                ("languageToggles", langToggles),
                ("privacyPolicyButton", privacy.Button),
                ("termsOfUseButton", terms.Button),
                ("codeInput", input),
                ("submitCodeButton", submit.Button));
            return w;
        }

        private static SpriteToggle IconToggle(Transform parent, string name, Sprite icon, bool on)
        {
            Btn b = GlossyButton(parent, name, on ? "blue" : "grey", 28, 110, 110, 0, true);
            IconImg(b.Content, "Icon", icon, 58, 54);
            var toggle = b.Root.gameObject.AddComponent<Toggle>();
            toggle.transition = Selectable.Transition.None;
            toggle.targetGraphic = b.Image;
            toggle.graphic = null;
            toggle.isOn = on;
            var nav = toggle.navigation;
            nav.mode = Navigation.Mode.None;
            toggle.navigation = nav;

            var st = b.Root.gameObject.AddComponent<SpriteToggle>();
            Bind(st, ("target", b.Image), ("onSprite", Spr("btn_blue_r28")), ("offSprite", Spr("btn_grey_r28")));
            return st;
        }

        private static Toggle FlagToggle(Transform parent, string code, ToggleGroup group, bool on)
        {
            Image hit = Img(parent, "Flag_" + code.ToUpperInvariant(), null, false, new Color(1f, 1f, 1f, 0f), true);
            var rt = (RectTransform)hit.transform;
            Size(rt, 100, 74);

            Image selected = Img(rt, "Selected", Spr("flag_select"), true);
            Stretch((RectTransform)selected.transform);
            selected.gameObject.SetActive(on);

            Image flag = Img(rt, "Flag", Icon("flag_" + code));
            Place((RectTransform)flag.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76f, 50f));

            var toggle = rt.gameObject.AddComponent<Toggle>();
            toggle.transition = Selectable.Transition.None;
            toggle.targetGraphic = hit;
            toggle.graphic = null;
            toggle.isOn = on;
            toggle.group = group;
            var nav = toggle.navigation;
            nav.mode = Navigation.Mode.None;
            toggle.navigation = nav;

            var st = rt.gameObject.AddComponent<SpriteToggle>();
            Bind(st, ("activeWhenOn", selected.gameObject));
            return toggle;
        }

        // ------------------------------------------------------------------ 3. Upgrade

        private static RectTransform BuildUpgrade(Transform parent)
        {
            Shell s = WindowShell("UpgradeWindow", null, parent);
            RectTransform w = s.Root;

            RectTransform top = NewUI("Top", w);
            V(top, 0, 0, 0, 0, 12, TextAnchor.UpperCenter, false);

            // 220x220 picture under mask_r29 + imgframe (230x237 with 7 px lip) on top
            RectTransform pic = NewUI("Picture", top);
            pic.sizeDelta = new Vector2(230f, 237f);
            Size(pic, 230, 237);
            Image mask = Img(pic, "Mask", Spr("mask_r29"));
            Place((RectTransform)mask.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3.5f), new Vector2(220f, 220f));
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Image picture = Img(mask.transform, "Image", Icon("forsale"));
            picture.preserveAspect = false;
            Stretch((RectTransform)picture.transform);
            Image frame = Img(pic, "Frame", Spr("imgframe"), true);
            Stretch((RectTransform)frame.transform);

            TextMeshProUGUI level = Txt(top, "LevelText", "Level 1/3", Black, 40, White, "Nunito_Title");

            RectTransform pipsRow = NewUI("Pips", top);
            H(pipsRow, 0, 0, 0, 0, 8, TextAnchor.MiddleCenter);
            var pips = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                Image pip = Img(pipsRow, "Pip" + (i + 1), Spr(i == 0 ? "pip_on" : "pip_off"), true);
                Size(pip, 60, 18);
                pips[i] = pip;
            }

            RectTransform rows = NewUI("Rows", w);
            V(rows, 0, 0, 0, 0, 10, TextAnchor.UpperCenter);

            RectTransform cur = Row(rows, "CurrentBonusRow");
            RowLabel(cur, "Current bonus");
            TextMeshProUGUI curText = Value(ValueGroup(cur), "ValueText", "New Text", 26, TextAlignmentOptions.Right);

            RectTransform next = Row(rows, "NextBonusRow");
            RowLabel(next, "Next bonus");
            TextMeshProUGUI nextText = Value(ValueGroup(next), "ValueText", "New Text", 26, TextAlignmentOptions.Right);

            RectTransform cost = Row(rows, "CostRow");
            Chip(cost, Icon("diamond"), 36);
            RowLabel(cost, "Cost");
            RectTransform costGroup = ValueGroup(cost);
            TextMeshProUGUI costText = Value(costGroup, "ValueText", "20", 30, TextAlignmentOptions.Right);
            IconImg(costGroup, "DiamondIcon", Icon("diamond"), 38);

            RectTransform wrap = NewUI("UpgradeButtonWrap", w);
            H(wrap, 30, 30, 0, 0, 0, TextAnchor.MiddleCenter, true);
            Btn upgrade = GlossyButton(wrap, "UpgradeButton", "gold", 24, 78, 0, 24);
            ButtonLabel(upgrade, "Upgrade", 32, "gold");

            Btn close = CloseButton(w);
            var view = w.gameObject.AddComponent<UpgradeWindowView>();
            Bind(view,
                ("closeButton", close.Button),
                ("picture", picture),
                ("levelText", level),
                ("pips", pips),
                ("pipOn", Spr("pip_on")),
                ("pipOff", Spr("pip_off")),
                ("currentBonusText", curText),
                ("nextBonusText", nextText),
                ("costText", costText),
                ("upgradeButton", upgrade.Button));
            return w;
        }

        // ------------------------------------------------------------------ 4. Planet ready

        private static RectTransform BuildPlanetReady(Transform parent)
        {
            Shell s = WindowShell("PlanetReadyWindow", TitleText("The planet is", "ready!"), parent);
            RectTransform w = s.Root;

            TextMeshProUGUI desc = Txt(w, "DescriptionText",
                "Оставьте резерв, чтобы цивилизация могла существовать самостоятельно после сдачи заказчику.",
                Bold, 23, White, null, TextAlignmentOptions.Center, true);

            RectTransform plate = Plate(w, "DepositPlate", 16, 22, 6);
            Txt(plate, "DepositLabel", "Security Deposit", Bold, 22, Label);
            RectTransform valueRow = NewUI("ValueRow", plate);
            H(valueRow, 0, 0, 0, 0, 16, TextAnchor.MiddleCenter);
            TextMeshProUGUI deposit = Value(valueRow, "DepositText", "40 000 000", 56);
            IconImg(valueRow, "GearIcon", Icon("gear"), 62);

            RectTransform wrap = NewUI("PayButtonWrap", w);
            H(wrap, 10, 10, 0, 0, 0, TextAnchor.MiddleCenter, true);
            Btn pay = GlossyButton(wrap, "PayButton", "gold", 24, 96, 0, 26);
            ButtonLabel(pay, "Pay deposit and hand over the planet", 24, "gold", true);

            TextMeshProUGUI foot = Txt(w, "FootnoteText", "Гарантийный депозит", SemiBold, 19, Foot);

            Btn close = CloseButton(w);
            var view = w.gameObject.AddComponent<PlanetReadyWindowView>();
            Bind(view,
                ("closeButton", close.Button),
                ("descriptionText", desc),
                ("depositText", deposit),
                ("footnoteText", foot),
                ("payButton", pay.Button));
            return w;
        }

        // ------------------------------------------------------------------ 5. Time away

        private static RectTransform BuildTimeAway(Transform parent)
        {
            Shell s = WindowShell("TimeAwayWindow", TitleText("Time", "Away"), parent);
            RectTransform w = s.Root;

            Txt(w, "SubtitleText", "Get Coins", ExtraBold, 26, Label);

            RectTransform limitRow = Row(w, "TimeLimitRow");
            Chip(limitRow, Glyph("clock"), 30, Accent);
            RowLabel(limitRow, "Offline Income Time Limit:");
            TextMeshProUGUI limit = Value(ValueGroup(limitRow), "ValueText", "60 minutes", 26, TextAlignmentOptions.Right);

            RectTransform plate = Plate(w, "IncomePlate", 18, 20, 10);
            Txt(plate, "IncomeLabel", "Your Passive Income", Black, 26, White, "Nunito_Title");
            RectTransform income = NewUI("IncomeRow", plate);
            H(income, 0, 0, 0, 0, 14, TextAnchor.MiddleCenter);
            TextMeshProUGUI coins = Value(income, "CoinsText", "1000", 54);
            IconImg(income, "GearIcon", Icon("gear"), 56);
            TextMeshProUGUI plusSign = Value(income, "Plus", "+", 44);
            plusSign.color = Accent;
            plusSign.margin = new Vector4(8, 0, 8, 0);
            TextMeshProUGUI diamonds = Value(income, "DiamondsText", "2", 54);
            IconImg(income, "DiamondIcon", Icon("diamond"), 56);

            RectTransform buttons = NewUI("Buttons", w);
            H(buttons, 0, 0, 16, 0, 22, TextAnchor.LowerCenter, true);
            var (x2, x2Text) = IncomeButton(buttons, "IncomeX2Button", "blue", "Income x2");
            RectTransform adTag = Tag(x2.Root, "AdTag");
            Txt(adTag, "Text", "AD", Black, 18, White, "Nunito_Tag");
            var (x3, x3Text) = IncomeButton(buttons, "IncomeX3Button", "gold", "Income x3");
            RectTransform priceTag = Tag(x3.Root, "PriceTag");
            TextMeshProUGUI price = Txt(priceTag, "PriceText", "10", Black, 18, White, "Nunito_Tag");
            IconImg(priceTag, "DiamondIcon", Icon("diamond"), 22);

            Btn close = CloseButton(w);
            var view = w.gameObject.AddComponent<TimeAwayWindowView>();
            Bind(view,
                ("closeButton", close.Button),
                ("timeLimitText", limit),
                ("coinsText", coins),
                ("diamondsText", diamonds),
                ("incomeX2Text", x2Text),
                ("incomeX3Text", x3Text),
                ("x3PriceText", price),
                ("incomeX2Button", x2.Button),
                ("incomeX3Button", x3.Button));
            return w;
        }

        private static (Btn, TextMeshProUGUI) IncomeButton(Transform parent, string name, string color, string label)
        {
            Btn b = GlossyButton(parent, name, color, 24, 112, 0, 12);
            string preset = color == "gold" ? "Nunito_BtnGold" : "Nunito_BtnBlue";
            RectTransform col = NewUI("Column", b.Content);
            V(col, 0, 0, 0, 0, 0, TextAnchor.MiddleCenter, false);
            TextMeshProUGUI l = Txt(col, "Label", label.ToUpperInvariant(), Black, 22, White, preset);
            l.fontStyle = FontStyles.UpperCase;
            RectTransform row = NewUI("ValueRow", col);
            H(row, 0, 0, 0, 0, 10, TextAnchor.MiddleCenter);
            TextMeshProUGUI v = Txt(row, "ValueText", "1000", Black, 34, White, preset);
            IconImg(row, "GearIcon", Icon("gear"), 40);
            return (b, v);
        }

        /// <summary>Orange tag in the top-right corner of a button (top -18, right -10).</summary>
        private static RectTransform Tag(RectTransform button, string name)
        {
            Image img = Img(button, name, Spr("tag_orange"), true);
            var rt = (RectTransform)img.transform;
            IgnoreLayout(rt);
            Place(rt, Vector2.one, Vector2.one, new Vector2(10f, 18f), new Vector2(60f, 40f));
            H(rt, 12, 12, 0, 4, 6, TextAnchor.MiddleCenter);
            var fitter = rt.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            rt.SetAsLastSibling();
            return rt;
        }

        // ------------------------------------------------------------------ leaderboard rows

        private static LeaderboardRowView NewRowView(GameObject go)
        {
            var view = go.AddComponent<LeaderboardRowView>();
            return view;
        }

        private static Object[] Sprites(string[] names)
        {
            var arr = new Object[names.Length];
            for (int i = 0; i < names.Length; i++) arr[i] = Spr(names[i]);
            return arr;
        }

        private static Object[] MedalMaterials()
        {
            var arr = new Object[4];
            for (int i = 0; i < 3; i++) arr[i] = GoldCardsImporter.Material(MedalPresets[i]);
            arr[3] = GoldCardsImporter.Font(Black).material;
            return arr;
        }

        private static void BindMedal(LeaderboardRowView view, MedalParts m)
        {
            Bind(view,
                ("medal", m.Image),
                ("medalSprites", Sprites(MedalSprites)),
                ("plainMedalColor", Track),
                ("medalText", m.Text),
                ("medalTextMaterials", MedalMaterials()),
                ("plainMedalTextColor", Label),
                ("medalTextLift", m.Lift));
        }

        private static void BindAvatar(LeaderboardRowView view, AvatarParts a, string[] rings)
        {
            Bind(view, ("ring", a.Ring), ("ringSprites", Sprites(rings)), ("avatar", a.Avatar));
        }

        /// <summary>LB1: "100." | Username | 1000000.</summary>
        private static RectTransform RowPlain(Transform parent, int rank)
        {
            RectTransform row = Row(parent, "LeaderboardRowPlain", 62);
            H(row, 15, 21, 0, 0, 14, TextAnchor.MiddleLeft);
            TextMeshProUGUI rankText = Txt(row, "RankText", rank + ".", Black, 24, Label, null, TextAlignmentOptions.Left);
            Size(rankText, 66);
            TextMeshProUGUI name = NameText(row, "Username", 24, White);
            TextMeshProUGUI score = Value(row, "ScoreText", "1000000", 26, TextAlignmentOptions.Right);

            LeaderboardRowView view = NewRowView(row.gameObject);
            Bind(view, ("rankText", rankText), ("rankFormat", "{0}."), ("nameText", name), ("scoreText", score));
            return row;
        }

        /// <summary>LB2 list (places 4+): medal 38 | avatar 44 | Username | score.</summary>
        private static RectTransform RowSmall(Transform parent, int rank)
        {
            RectTransform row = Row(parent, "LeaderboardRowSmall", 62);
            H(row, 15, 21, 0, 0, 14, TextAnchor.MiddleLeft);
            MedalParts medal = Medal(row, "Medal", 38, 19, Style(rank), rank.ToString());
            AvatarParts avatar = AvatarBox(row, "Avatar", 44, Rings[Style(rank)], false);
            TextMeshProUGUI name = NameText(row, "Username", 22, White);
            TextMeshProUGUI score = Value(row, "ScoreText", "1000000", 22, TextAlignmentOptions.Right);

            LeaderboardRowView view = NewRowView(row.gameObject);
            BindMedal(view, medal);
            BindAvatar(view, avatar, Rings);
            Bind(view, ("nameText", name), ("scoreText", score));
            return row;
        }

        /// <summary>LB3: row_gold/silver/bronze | medal 44 | avatar 52 | Username | capsule score.</summary>
        private static RectTransform RowMedal(Transform parent, int rank)
        {
            string[] bgs = { "row_gold", "row_silver", "row_bronze", "row" };
            RectTransform row = Row(parent, "LeaderboardRowMedal", 72, bgs[Style(rank)]);
            H(row, 15, 17, 0, 0, 14, TextAnchor.MiddleLeft);
            MedalParts medal = Medal(row, "Medal", 44, 22, Style(rank), rank.ToString());
            AvatarParts avatar = AvatarBox(row, "Avatar", 52, Rings[Style(rank)], false);
            TextMeshProUGUI name = NameText(row, "Username", 24, White);
            RectTransform capsule = CapsuleDark(row, "ScoreCapsule", 16, 6, 0);
            TextMeshProUGUI score = Value(capsule, "ScoreText", "1000000", 24);

            LeaderboardRowView view = NewRowView(row.gameObject);
            BindMedal(view, medal);
            BindAvatar(view, avatar, Rings);
            Bind(view, ("background", row.GetComponent<Image>()), ("backgroundSprites", Sprites(bgs)),
                ("nameText", name), ("scoreText", score));
            return row;
        }

        /// <summary>LB3 pinned player row: row_own (5 px lip), plain medal, gold ring, yellow name.</summary>
        private static RectTransform RowOwn(Transform parent, int rank)
        {
            RectTransform row = Row(parent, "LeaderboardRowOwn", 81, "row_own");
            H(row, 15, 17, 0, 5, 14, TextAnchor.MiddleLeft);
            MedalParts medal = Medal(row, "Medal", 44, 18, 3, rank.ToString());
            AvatarParts avatar = AvatarBox(row, "Avatar", 52, "ring_gold", false);
            TextMeshProUGUI name = NameText(row, "Username", 24, OwnName);
            RectTransform capsule = CapsuleDark(row, "ScoreCapsule", 16, 6, 0);
            TextMeshProUGUI score = Value(capsule, "ScoreText", "1000000", 24);

            LeaderboardRowView view = NewRowView(row.gameObject);
            BindMedal(view, medal);
            BindAvatar(view, avatar, new[] { "ring_gold", "ring_gold", "ring_gold", "ring_gold" });
            Bind(view, ("nameText", name), ("scoreText", score));
            return row;
        }

        /// <summary>LB4: square avatar 66 with medal 32 in its top-left corner | Username | score.</summary>
        private static RectTransform RowFrame(Transform parent, int rank)
        {
            RectTransform row = Row(parent, "LeaderboardRowFrame", 90);
            H(row, 15, 17, 0, 0, 14, TextAnchor.MiddleLeft);
            AvatarParts avatar = AvatarBox(row, "Avatar", 66, RingsSquare[Style(rank)], true);
            MedalParts medal = Medal(avatar.Root, "Medal", 32, 17, Style(rank), rank.ToString());
            IgnoreLayout(medal.Root);
            // (-10, -10) from the avatar box; the ring rect is 2.5 px larger on each side
            float inset = (avatar.Root.sizeDelta.x - 66f) * 0.5f;
            Place(medal.Root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(inset - 10f, 10f - inset), medal.Root.sizeDelta);
            TextMeshProUGUI name = NameText(row, "Username", 26, White);
            TextMeshProUGUI score = Value(row, "ScoreText", "1000000", 28, TextAlignmentOptions.Right);

            LeaderboardRowView view = NewRowView(row.gameObject);
            BindMedal(view, medal);
            BindAvatar(view, avatar, RingsSquare);
            Bind(view, ("nameText", name), ("scoreText", score));
            return row;
        }

        // ------------------------------------------------------------------ 6-9. Leaderboards

        private static RectTransform BuildLeaderboard(Transform parent, LeaderboardRowView rowPrefab)
        {
            Shell s = WindowShell("LeaderboardWindow", TitleText(null, "Leaderboard"), parent);
            Scroll list = ScrollList(s.Root, "ScrollList", 692, 8);
            for (int i = 0; i < 10; i++) RowPlain(list.Content, 100);
            return FinishLeaderboard(s, list, rowPrefab, null, null);
        }

        private static RectTransform BuildLeaderboardPodium(Transform parent, LeaderboardRowView rowPrefab)
        {
            Shell s = WindowShell("LeaderboardPodiumWindow", TitleText(null, "Leaderboard"), parent);

            RectTransform podium = NewUI("Podium", s.Root);
            V(podium, 0, 0, 0, 0, 0, TextAnchor.UpperCenter);
            RectTransform columns = NewUI("Columns", podium);
            H(columns, 6, 6, 8, 0, 10, TextAnchor.LowerCenter);
            LeaderboardRowView second = PodiumColumn(columns, 2, 84, 66, "podium_silver");
            LeaderboardRowView first = PodiumColumn(columns, 1, 110, 96, "podium_gold");
            LeaderboardRowView third = PodiumColumn(columns, 3, 84, 48, "podium_bronze");
            Image line = Img(podium, "BaseLine", null, false, NavyOutline);
            Size(line, -1, 4);

            Scroll list = ScrollList(s.Root, "ScrollList", 482, 8);
            for (int rank = 4; rank <= 10; rank++) RowSmall(list.Content, rank);
            return FinishLeaderboard(s, list, rowPrefab, new Object[] { first, second, third }, null);
        }

        private static LeaderboardRowView PodiumColumn(Transform parent, int rank, float avatarSize, float pedestalH, string pedestal)
        {
            RectTransform col = NewUI("Place" + rank, parent);
            V(col, 0, 0, 0, 0, 6, TextAnchor.LowerCenter, false);
            Flex(col);

            AvatarParts avatar = AvatarBox(col, "Avatar", avatarSize, Rings[Style(rank)], false);
            MedalParts medal = Medal(avatar.Root, "Medal", 38, 19, Style(rank), rank.ToString());
            IgnoreLayout(medal.Root);
            float inset = (avatar.Root.sizeDelta.x - avatarSize) * 0.5f;
            Place(medal.Root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, inset - 16f), medal.Root.sizeDelta);

            Spacer(col, 2);
            TextMeshProUGUI name = Txt(col, "Username", "Username", ExtraBold, 21, White);
            name.overflowMode = TextOverflowModes.Ellipsis;
            Size(name, -1, -1, 1);
            TextMeshProUGUI score = Value(col, "ScoreText", "1000000", 22);
            Spacer(col, 0);
            Image ped = Img(col, "Pedestal", Spr(pedestal), true);
            Size(ped, -1, pedestalH, 1);

            LeaderboardRowView view = NewRowView(col.gameObject);
            BindMedal(view, medal);
            BindAvatar(view, avatar, Rings);
            Bind(view, ("nameText", name), ("scoreText", score));
            return view;
        }

        private static RectTransform BuildLeaderboardMedals(Transform parent, LeaderboardRowView rowPrefab)
        {
            Shell s = WindowShell("LeaderboardMedalsWindow", TitleText(null, "Leaderboard"), parent);
            Scroll list = ScrollList(s.Root, "ScrollList", 700, 8);
            for (int rank = 1; rank <= 9; rank++) RowMedal(list.Content, rank);

            Txt(s.Root, "Ellipsis", "•••", Black, 28, Rim);
            RectTransform own = RowOwn(s.Root, 100);
            own.name = "PlayerRow";
            return FinishLeaderboard(s, list, rowPrefab, null, own.GetComponent<LeaderboardRowView>());
        }

        private static RectTransform BuildLeaderboardFrames(Transform parent, LeaderboardRowView rowPrefab)
        {
            Shell s = WindowShell("LeaderboardFramesWindow", TitleText(null, "Leaderboard"), parent);
            Scroll list = ScrollList(s.Root, "ScrollList", 790, 10);
            for (int rank = 1; rank <= 8; rank++) RowFrame(list.Content, rank);
            return FinishLeaderboard(s, list, rowPrefab, null, null);
        }

        private static RectTransform FinishLeaderboard(Shell s, Scroll list, LeaderboardRowView rowPrefab, Object[] podium,
            LeaderboardRowView player)
        {
            Btn close = CloseButton(s.Root);
            var view = s.Root.gameObject.AddComponent<LeaderboardView>();
            Bind(view,
                ("closeButton", close.Button),
                ("scrollRect", list.ScrollRect),
                ("content", list.Content),
                ("rowPrefab", rowPrefab),
                ("podium", podium ?? new Object[0]),
                ("playerRow", player));
            return s.Root;
        }

        // ------------------------------------------------------------------ saving

        private static void SavePart(Transform canvas, string name, Func<Transform, RectTransform> build)
        {
            RectTransform rt = build(canvas);
            if (rt.parent != canvas) rt.SetParent(canvas, false); // CloseButton is built inside a temp window
            Save(rt, $"{GoldCardsPaths.Parts}/{name}.prefab");
        }

        private static LeaderboardRowView SaveRow(Transform canvas, string name, Func<Transform, RectTransform> build)
        {
            // rows are built inside a 586-wide column so their layout is computed like in the window
            RectTransform column = NewUI("Column", canvas);
            column.sizeDelta = new Vector2(566f, 400f);
            V(column, 0, 0, 0, 0, 0, TextAnchor.UpperCenter);
            RectTransform row = build(column);
            row.name = name;
            LayoutRebuilder.ForceRebuildLayoutImmediate(column);
            row.SetParent(canvas, true);
            Object.DestroyImmediate(column.gameObject);
            Width(row, 566);
            GameObject asset = Save(row, $"{GoldCardsPaths.Parts}/{name}.prefab");
            return asset.GetComponent<LeaderboardRowView>();
        }

        private static void SaveWindow(Transform canvas, Func<Transform, RectTransform> build)
        {
            RectTransform w = build(canvas);
            Save(w, $"{GoldCardsPaths.Prefabs}/{w.name}.prefab");
        }

        private static GameObject Save(RectTransform rt, string path)
        {
            foreach (TMPStrokeFill f in rt.GetComponentsInChildren<TMPStrokeFill>(true))
                f.SyncNow();
            for (int i = 0; i < 3; i++)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(rt.gameObject, path, out bool ok);
            if (!ok) throw new Exception("Could not save " + path);
            Object.DestroyImmediate(rt.gameObject);
            return asset;
        }

        private static GameObject CreateCanvas(Scene scene, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = 5;
            if (scene.IsValid()) SceneManager.MoveGameObjectToScene(go, scene);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            scaler.referencePixelsPerUnit = 100f;
            return go;
        }

        private static void Width(RectTransform rt, float w) => rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ------------------------------------------------------------------ preview scene (README step 6)

        public static void BuildPreviewScene()
        {
            var windows = new List<GameObject>();
            foreach (string name in WindowOrder)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{GoldCardsPaths.Prefabs}/{name}.prefab");
                if (prefab == null)
                {
                    EditorUtility.DisplayDialog("Gold Cards UI", $"{name}.prefab not found. Run '3. Build Prefabs' first.", "OK");
                    return;
                }
                windows.Add(prefab);
            }

            EnsureFolder(GoldCardsPaths.Scenes);
            string scenePath = $"{GoldCardsPaths.Scenes}/GoldCardsPreview.unity";

            Scene previousActive = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            if (!scene.IsValid())
            {
                EditorUtility.DisplayDialog("Gold Cards UI", "Could not create a new scene. Save the open scene and try again.", "OK");
                return;
            }
            SceneManager.SetActiveScene(scene);
            try
            {
                var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                var cam = camGo.GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Background;
                cam.orthographic = true;
                SceneManager.MoveGameObjectToScene(camGo, scene);

                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                SceneManager.MoveGameObjectToScene(es, scene);

                GameObject canvas = CreateCanvas(scene, "Canvas");
                Image bg = Img(canvas.transform, "Background", null, false, Background);
                Stretch((RectTransform)bg.transform);

                RectTransform holder = NewUI("Windows", canvas.transform);
                Stretch(holder, 0, 170, 0, 40);

                var views = new Object[windows.Count];
                for (int i = 0; i < windows.Count; i++)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(windows[i], scene);
                    inst.transform.SetParent(holder, false);
                    var rt = (RectTransform)inst.transform;
                    rt.anchoredPosition = Vector2.zero;
                    inst.SetActive(i == 0);
                    views[i] = inst.GetComponent<WindowView>();
                }

                // navigation bar: < caption >
                RectTransform bar = NewUI("PreviewBar", canvas.transform);
                Place(bar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1000f, 110f));
                H(bar, 0, 0, 0, 0, 24, TextAnchor.MiddleCenter);
                Btn prev = GlossyButton(bar, "PrevButton", "blue", 24, 90, 140, 0);
                ButtonLabel(prev, "<", 48, "blue");
                TextMeshProUGUI caption = Txt(bar, "Caption", "1/9  ExchangeWindow", Black, 36, White, "Nunito_Value");
                Size(caption, 600);
                Btn next = GlossyButton(bar, "NextButton", "blue", 24, 90, 140, 0);
                ButtonLabel(next, ">", 48, "blue");

                var controller = canvas.AddComponent<GoldCardsPreview>();
                Bind(controller,
                    ("windows", views),
                    ("prevButton", prev.Button),
                    ("nextButton", next.Button),
                    ("caption", caption),
                    ("avatar", Icon("prof_avatar")));

                EditorSceneManager.SaveScene(scene, scenePath);
            }
            finally
            {
                if (previousActive.IsValid()) SceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(scene, true);
            }

            AssetDatabase.Refresh();
            Debug.Log("[GoldCards] Preview scene saved: " + scenePath);
            if (EditorUtility.DisplayDialog("Gold Cards UI", "GoldCardsPreview scene is ready. Open it now?", "Open", "Later") &&
                EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }
    }
}
