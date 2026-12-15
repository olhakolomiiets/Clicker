using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Lean.Localization;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class AvatarProfileScenarioChecks
{
    private static int _checks;
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
    private const string GeneralKey = "SaveGeneralData";
    private const string JournalKey = "PendingGeneralProgressTransaction";

    [MenuItem("Tools/Planet Builder/Avatars/Run Catalog Scenario Checks")]
    public static void RunCatalogChecks()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before checks.");
        _checks = 0;
        var catalog = AssetDatabase.LoadAssetAtPath<AvatarCatalog>(AvatarProfileInstaller.CatalogPath);
        Assert(catalog != null && catalog.Validate(out _), "Installed catalog is valid");
        CheckCatalogContent(catalog);
        CheckMigration();
        foreach (var avatar in catalog.Avatars.Where(a => a.Id != catalog.DefaultAvatarId))
        {
            var data = NewProfile(1000);
            Assert(AvatarProfileChanges.Purchase(ref data, catalog, avatar.Id) == AvatarProfileResult.Success &&
                data.Diamonds == 1000 - avatar.Price && data.SelectedAvatarId == "default",
                "New ID purchase records its price and preserves selection: " + avatar.Id);
            Assert(AvatarProfileChanges.Select(ref data, catalog, avatar.Id) == AvatarProfileResult.Success,
                "New owned ID can be selected: " + avatar.Id);
            var general = new GeneralGameData(); general.SetData(JsonUtility.ToJson(data));
            var restored = JsonUtility.FromJson<GeneralGameDataSave>(general.GetSaveData());
            Assert(restored.SelectedAvatarId == avatar.Id && restored.OwnedAvatarIds.SequenceEqual(data.OwnedAvatarIds) &&
                restored.Diamonds == data.Diamonds && restored.AvatarRevision == data.AvatarRevision,
                "New ID ownership and selection survive serialization without renaming: " + avatar.Id);
        }
        string result = $"Avatar catalog scenario checks passed: {_checks} assertions. No scene changes, persistent save writes or network requests were made.\n";
        File.WriteAllText("Temp/AvatarCatalogChecks.result", result);
        Debug.Log("[Avatars] " + result);
    }

    [MenuItem("Tools/Planet Builder/Avatars/Run Profile Scenario Checks")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before checks.");
        _checks = 0;
        var catalog = ScriptableObject.CreateInstance<AvatarCatalog>();
        Sprite sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f);
        var previousScene = SceneManager.GetActiveScene();
        var testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            catalog.Avatars = new List<AvatarDefinition>
            {
                new() { Id = "default", Price = 0d, Sprite = sprite },
                new() { Id = "test_a", Price = 7d, Sprite = sprite },
                new() { Id = "test_b", Price = 3d, Sprite = sprite }
            };
            CheckCatalog(catalog, sprite);
            CheckMigration();
            CheckPurchaseAndSelection(catalog);
            CheckSynchronization();
            CheckJournal(catalog);
            CheckModalInput();
            CheckAssets(catalog);
            CheckUpdatedUI();
            string result = $"Avatar profile scenario checks passed: {_checks} assertions. No network requests were made.\n";
            File.WriteAllText("Temp/AvatarProfileChecks.result", result);
            Debug.Log("[Avatars] " + result);
        }
        finally
        {
            Object.DestroyImmediate(catalog); Object.DestroyImmediate(sprite);
            SceneManager.SetActiveScene(previousScene);
            EditorSceneManager.CloseScene(testScene, true);
        }
    }

    private static GeneralGameDataSave NewProfile(double diamonds = 10)
    {
        var data = new GeneralGameDataSave
        {
            Diamonds = diamonds, TotalScore = 1234567.875d, ActivePlanet = 2, UserName = "Existing player",
            UserId = "unchanged-device", PassiveIncomeTime = 1800, ExtraTimePurchasedCount = 4,
            IsGameSaved = true, PendingOfflineSeconds = 73, LastCalculatedExitTime = "1234"
        };
        AvatarProfileChanges.Migrate(ref data, null);
        return data;
    }

    private static void CheckCatalog(AvatarCatalog catalog, Sprite sprite)
    {
        Assert(catalog.Validate(out _), "Valid inspector catalog");
        foreach (string id in new[] { "", "A", "has space", "../x", "x\n", new string('x', 65) })
            Assert(!AvatarCatalog.IsValidId(id), "Reject invalid ID: " + id);
        Assert(AvatarCatalog.IsValidId("avatar_01-a"), "Stable string IDs");
        Assert(catalog.GetSprite(null) == sprite && catalog.GetSprite("future_avatar") == sprite, "Missing and unknown image fallback");
        catalog.Avatars.Add(new AvatarDefinition { Id = "default", Sprite = sprite });
        Assert(!catalog.Validate(out _), "Duplicate IDs rejected"); catalog.Avatars.RemoveAt(3);
        catalog.Avatars[0].Price = 1;
        Assert(!catalog.Validate(out _), "Default must be free"); catalog.Avatars[0].Price = 0;
        catalog.Avatars[1].Price = double.NaN;
        Assert(!catalog.Validate(out _), "NaN cost rejected"); catalog.Avatars[1].Price = 7;
        catalog.Avatars[1].Sprite = null;
        Assert(!catalog.Validate(out _) && catalog.GetSprite("test_a") == sprite, "Missing Sprite fallback");
        catalog.Avatars[1].Sprite = sprite;
        catalog.Avatars.Reverse();
        Assert(catalog.TryGet("test_a", out var a) && a.Price == 7, "Catalog ordering does not change IDs");
        catalog.Avatars.Reverse();
    }

    private static void CheckMigration()
    {
        var legacy = new GeneralGameDataSave { Diamonds = 88, TotalScore = 99, UserName = "Old", ActivePlanet = 3 };
        Assert(AvatarProfileChanges.Migrate(ref legacy, "Latest legacy name"), "Existing user migrates");
        Assert(legacy.UserName == "Latest legacy name" && legacy.Diamonds == 88 && legacy.TotalScore == 99 && legacy.ActivePlanet == 3,
            "Legacy name imported; progress preserved");
        Assert(legacy.SelectedAvatarId == "default" && legacy.OwnedAvatarIds.SequenceEqual(new[] { "default" }), "Default granted");
        Assert(!AvatarProfileChanges.Migrate(ref legacy, "Stale name"), "Repeated migration is a no-op");
        legacy.OwnedAvatarIds.Add("future_avatar"); legacy.OwnedAvatarIds.Add("future_avatar");
        legacy.SelectedAvatarId = "future_avatar";
        Assert(AvatarProfileChanges.Migrate(ref legacy, null), "Duplicate ownership normalized");
        Assert(legacy.SelectedAvatarId == "future_avatar" && legacy.OwnedAvatarIds.Count == 2, "Unknown IDs and selection retained");
        var fresh = new GeneralGameDataSave(); AvatarProfileChanges.Migrate(ref fresh, null);
        Assert(fresh.SelectedAvatarId == "default" && fresh.AvatarSyncPending, "New offline user has default and pending sync");
        var data = new GeneralGameData(); data.SetData(JsonUtility.ToJson(legacy));
        var restored = JsonUtility.FromJson<GeneralGameDataSave>(data.GetSaveData());
        Assert(restored.SelectedAvatarId == "future_avatar" && restored.OwnedAvatarIds.Contains("future_avatar"), "Unknown IDs survive a full roundtrip");
    }

    private static void CheckPurchaseAndSelection(AvatarCatalog catalog)
    {
        var data = NewProfile();
        string oldSelection = data.SelectedAvatarId;
        Assert(AvatarProfileChanges.Purchase(ref data, catalog, "test_a") == AvatarProfileResult.Success, "Purchase with enough funds");
        Assert(data.Diamonds == 3 && data.OwnedAvatarIds.Contains("test_a"), "Balance and entitlement together");
        Assert(data.SelectedAvatarId == oldSelection, "Purchase does not auto-select");
        for (int i = 0; i < 10; i++)
            Assert(AvatarProfileChanges.Purchase(ref data, catalog, "test_a") == AvatarProfileResult.AlreadyOwned, "Repeated click is idempotent");
        Assert(data.Diamonds == 3, "No repeated debit");
        var poor = NewProfile(1); string before = JsonUtility.ToJson(poor);
        Assert(AvatarProfileChanges.Purchase(ref poor, catalog, "test_a") == AvatarProfileResult.InsufficientDiamonds &&
            before == JsonUtility.ToJson(poor), "Insufficient funds do not mutate data");
        Assert(AvatarProfileChanges.Select(ref data, catalog, "test_b") == AvatarProfileResult.NotOwned, "Unowned selection rejected");
        Assert(AvatarProfileChanges.Select(ref data, catalog, "test_a") == AvatarProfileResult.Success && data.AvatarRevision == 1, "Select owned avatar");
        long revision = data.AvatarRevision;
        Assert(AvatarProfileChanges.Select(ref data, catalog, "test_a") == AvatarProfileResult.Unchanged && data.AvatarRevision == revision,
            "Repeat selection does not produce another revision");
        Assert(AvatarProfileChanges.Select(ref data, catalog, "default") == AvatarProfileResult.Success && data.Diamonds == 3, "Free return to default");
        Assert(AvatarProfileChanges.Purchase(ref data, catalog, "test_b") == AvatarProfileResult.Success, "Second purchase");
        AvatarProfileChanges.Select(ref data, catalog, "test_a"); AvatarProfileChanges.Select(ref data, catalog, "test_b");
        Assert(data.SelectedAvatarId == "test_b" && data.AvatarSyncPending, "Offline changes retain only current desired selection");
        var restored = new GeneralGameData(); restored.SetData(JsonUtility.ToJson(data));
        Assert(restored.SelectedAvatarId == "test_b" && restored.OwnedAvatarIds.Count == 3 && restored.Diamonds == 0, "Restart preserves purchase and selection");
        Assert(restored.UserName == "Existing player" && restored.UserId == "unchanged-device" && restored.TotalScore == 1234567.875d &&
            restored.PendingOfflineSeconds == 73 && restored.ExtraTimePurchasedCount == 4, "Other general progress preserved");
        data.AvatarRevision = long.MaxValue;
        Assert(AvatarProfileChanges.Select(ref data, catalog, "default") == AvatarProfileResult.InvalidData, "Revision overflow rejected");
    }

    private static void CheckSynchronization()
    {
        var current = NewProfile(); current.SelectedAvatarId = "test_b"; current.AvatarRevision = 3;
        Assert(!AvatarProfileChanges.Acknowledge(ref current, "test_a", 2) && current.AvatarSyncPending, "Old ID/revision acknowledgement ignored");
        current.Diamonds += 42;
        Assert(AvatarProfileChanges.Acknowledge(ref current, "test_b", 3) && current.Diamonds == 52, "Acknowledgement preserves current balance");
        Assert(!AvatarProfileChanges.Acknowledge(ref current, "test_b", 3), "Duplicate acknowledgement is a no-op");
        Assert(AvatarProfileChanges.Rebase(ref current, 9) && current.AvatarRevision == 10 && current.SelectedAvatarId == "test_b" && current.AvatarSyncPending,
            "Conflict rebases local choice without adopting server choice");
        Assert(!AvatarProfileChanges.Rebase(ref current, long.MaxValue), "Server revision overflow rejected");
        foreach (string invalid in new[] { "", " ", "[]", "null", "<html>error</html>", "{}", "{\"success\":\"true\"}" })
            Assert(!AvatarApiResponse.TryParse(invalid, out _), "Invalid API JSON rejected");
        Assert(AvatarApiResponse.TryParse("{\"success\":false}", out var failed) && !failed.success, "HTTP 200 success:false is not an acknowledgement");
        Assert(AvatarApiResponse.TryParse("{\"success\":true}", out var old) && !old.HasAvatar, "Old API response does not acknowledge avatars");
        Assert(AvatarApiResponse.TryParse("{\"success\":true,\"avatar_id\":\"test_b\",\"avatar_revision\":10}", out var ok) && ok.HasAvatar,
            "Valid acknowledgement parsed");
        Assert(AvatarApiResponse.TryParse("{\"success\":true,\"avatar_id\":\"test_b\",\"avatar_revision\":-1}", out var negative) && !negative.HasAvatar,
            "Negative revision is not accepted");
        Assert(AvatarApiResponse.TryParse("{\"success\":true,\"avatar_id\":\"test_b\",\"avatar_revision\":1.5}", out var fraction) && !fraction.HasAvatar,
            "Fractional revision is not accepted");
    }

    private static void CheckJournal(AvatarCatalog catalog)
    {
        string[] keys = { GeneralKey, JournalKey, "PendingPassiveIncomeTransaction_v1", "PendingCurrencyExchangeTransaction_v1",
            "PendingIapTransaction_v1", "__AvatarScenarioPlanet" };
        var saved = keys.ToDictionary(k => k, k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null);
        string[] flagNames = { "s_nonIapSaveFailed", "s_IapSaveFailed" };
        var flags = flagNames.ToDictionary(k => k, k => (bool)typeof(SaveSystem).GetField(k, PrivateStatic).GetValue(null));
        var backupRegistry = (IDictionary)typeof(SaveSystem).GetField("s_pendingBackupOriginals", PrivateStatic).GetValue(null);
        var backupCopy = new Dictionary<object, object>(); foreach (DictionaryEntry e in backupRegistry) backupCopy[e.Key] = e.Value;
        var checkpoint = typeof(SaveSystem).GetField("ProfileWriteCheckpoint", PrivateStatic);
        object previousCheckpoint = checkpoint.GetValue(null);
        var go = new GameObject("AvatarSaveScenario"); go.SetActive(false);
        GameManager context = go.AddComponent<GameManager>(); SaveSystem save = go.AddComponent<SaveSystem>();
        try
        {
            foreach (string key in keys) PlayerPrefs.DeleteKey(key);
            foreach (string flag in flagNames) typeof(SaveSystem).GetField(flag, PrivateStatic).SetValue(null, false);
            Set(context, "_isPlanetDataRestored", true); Set(save, "_saveKeyName", "__AvatarScenarioPlanet");
            Invoke(save, "BindGameContext", context);
            foreach (string failAt in new[] { "journal_flushed", "snapshot_set", "snapshot_flushed" })
            {
                var original = NewProfile(); string originalEnvelope = Envelope(original);
                PlayerPrefs.SetString(GeneralKey, originalEnvelope); PlayerPrefs.DeleteKey(JournalKey);
                Set(context, "_isPlanetDataRestored", true);
                Invoke(save, "ConfirmRestoredContext", null, originalEnvelope, false);
                object source = Invoke(save, "GetGeneralSource");
                var bought = original;
                AvatarProfileChanges.Purchase(ref bought, catalog, "test_a");
                checkpoint.SetValue(null, (Action<string>)(stage => { if (stage == failAt) throw new IOException("Injected test interruption"); }));
                bool failed = false;
                try { Invoke(save, "SaveGeneralProgress", new List<string> { JsonUtility.ToJson(bought) }, source, false, false, false, true); }
                catch (IOException) { failed = true; }
                Assert(failed && PlayerPrefs.HasKey(JournalKey), "Interrupted purchase leaves recoverable journal: " + failAt);
                Assert(!(bool)typeof(GameManager).GetProperty("IsPlanetDataRestored", PrivateInstance | BindingFlags.Public).GetValue(context),
                    "Uncertain write blocks current context");
                checkpoint.SetValue(null, null);
                foreach (string flag in flagNames) typeof(SaveSystem).GetField(flag, PrivateStatic).SetValue(null, false);
                InvokeStatic(typeof(SaveSystem), "RecoverGeneralProgressBeforeStartup");
                var restored = ReadEnvelope();
                Assert(restored.Diamonds == 3 && restored.OwnedAvatarIds.Contains("test_a") && restored.SelectedAvatarId == "default",
                    "Recovery grants ownership and debit together: " + failAt);
                Assert(!PlayerPrefs.HasKey(JournalKey), "Recovered journal completed");
                string recovered = PlayerPrefs.GetString(GeneralKey);
                InvokeStatic(typeof(SaveSystem), "RecoverGeneralProgressBeforeStartup");
                Assert(PlayerPrefs.GetString(GeneralKey) == recovered, "Recovery replay is idempotent");
                Assert(original.Diamonds == 10 && !original.OwnedAvatarIds.Contains("test_a"), "Prepared snapshot did not mutate live state");
            }
            Set(context, "_isPlanetDataRestored", true);
            string raw = PlayerPrefs.GetString(GeneralKey); Invoke(save, "ConfirmRestoredContext", null, raw, false);
            object stale = Invoke(save, "GetGeneralSource");
            var state = ReadEnvelope(); AvatarProfileChanges.Select(ref state, catalog, "test_a");
            Invoke(save, "SaveGeneralProgress", new List<string> { JsonUtility.ToJson(state) }, stale, false, false, false, true);
            bool staleRejected = false;
            try { Invoke(save, "SaveGeneralProgress", new List<string> { JsonUtility.ToJson(state) }, stale, false, false, false, true); }
            catch (InvalidOperationException) { staleRejected = true; }
            Assert(staleRejected && !PlayerPrefs.HasKey(JournalKey), "Expired source rejected before journal creation");
            var transactionType = typeof(SaveSystem).GetNestedType("GeneralProgressTransaction", BindingFlags.NonPublic);
            foreach (string flag in new[] { "CompleteTransition", "GrantStartingDiamonds" })
            {
                var legacy = new JObject { ["GeneralJson"] = Envelope(NewProfile()), [flag] = true };
                var transaction = JsonUtility.FromJson(legacy.ToString(), transactionType);
                Call(typeof(SaveSystem).GetMethod("ValidateGeneralProgressTransaction", PrivateStatic), null, new[] { transaction });
                Assert(true, "Legacy journal without ProfileUpdate remains valid: " + flag);
            }
        }
        finally
        {
            checkpoint.SetValue(null, previousCheckpoint);
            foreach (var pair in saved) { if (pair.Value == null) PlayerPrefs.DeleteKey(pair.Key); else PlayerPrefs.SetString(pair.Key, pair.Value); }
            foreach (var pair in flags) typeof(SaveSystem).GetField(pair.Key, PrivateStatic).SetValue(null, pair.Value);
            backupRegistry.Clear(); foreach (var pair in backupCopy) backupRegistry[pair.Key] = pair.Value;
            PlayerPrefs.Save(); Object.DestroyImmediate(go);
        }
    }

    private static void CheckAssets(AvatarCatalog testCatalog)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<AvatarCatalog>(AvatarProfileInstaller.CatalogPath);
        Assert(catalog != null && catalog.Validate(out _), "Installed catalog is valid");
        CheckCatalogContent(catalog);
        var panel = AssetDatabase.LoadAssetAtPath<GameObject>(AvatarProfileInstaller.PanelPath);
        Assert(panel != null && !panel.activeSelf && panel.GetComponent<UserProfilePanel>() != null, "One inactive shared profile prefab");
        Assert(panel.GetComponentInChildren<ScrollRect>(true)?.content != null, "Scrollable catalog connected");
        Assert(panel.GetComponent<PlanetInputBlocker>() != null && panel.GetComponent<PlanetBuilder.Messages.MessageDisplayModalBlocker>() != null,
            "Input and message modal blockers installed");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/GoldCards/Prefabs/Parts/LeaderboardRowMedal.prefab");
        var row = Object.Instantiate(prefab);
        try
        {
            var view = row.GetComponent<LeaderboardUser>();
            var data = new LeaderboardUser.LeaderboardEntry { name = "Keep name", device_id = "mine", rank = 7, total_score = 42, avatar_id = "future" };
            view.BindGlobal(data, "mine", testCatalog, "Keep name", "test_a");
            var visual = new SerializedObject(row.GetComponent<GoldCards.UI.LeaderboardRowView>());
            var avatarImage = (Image)visual.FindProperty("avatar").objectReferenceValue;
            Assert(avatarImage.sprite == testCatalog.GetSprite("test_a"), "Own avatar uses local selection");
            Assert(((TMP_Text)visual.FindProperty("medalText").objectReferenceValue).text == "7" &&
                ((TMP_Text)visual.FindProperty("nameText").objectReferenceValue).text == "Keep name", "Ranking and name unchanged");
            data.device_id = "other";
            foreach (string id in new[] { null, "", "future_avatar" })
            {
                data.avatar_id = id; view.BindGlobal(data, "mine", testCatalog, "Keep name", "test_b");
                Assert(avatarImage.sprite == testCatalog.GetSprite("default"), "Other player fallback");
            }
        }
        finally { Object.DestroyImmediate(row); }
        foreach (string name in AvatarProfileInstaller.Scenes)
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Scenes/" + name + ".unity");
            try
            {
                var context = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameManager>(true)).Single();
                Assert(context.Avatars != null && AssetDatabase.GetAssetPath(context.Avatars) == AvatarProfileInstaller.CatalogPath,
                    "Shared catalog assigned in " + name);
                var manager = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UserManager>(true)).Single();
                var so = new SerializedObject(manager);
                Assert(so.FindProperty("_profilePanel").objectReferenceValue != null && so.FindProperty("_profileContext").objectReferenceValue == context,
                    "Profile references assigned in " + name);
                var scenePanel = (UserProfilePanel)so.FindProperty("_profilePanel").objectReferenceValue;
                Assert(!scenePanel.gameObject.activeSelf && Field<Button>(scenePanel, "_changeName") != null &&
                    Field<TMP_Text>(scenePanel, "_status").name == "FootnoteText", "Updated profile bindings in " + name);
                Assert(new[] { "NicknameLabel", "UserNamePanel", "EditNamePanel", "EditInput" }.All(f => so.FindProperty(f) == null),
                    "No obsolete UserManager fields in " + name);
                Assert((PrefabUtility.GetPropertyModifications(scenePanel.gameObject) ?? Array.Empty<PropertyModification>())
                    .All(p => p.target != null), "No dangling profile overrides in " + name);
                Assert(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)).Any(b =>
                    Enumerable.Range(0, b.onClick.GetPersistentEventCount()).Any(i => b.onClick.GetPersistentMethodName(i) == "OpenProfile" &&
                        b.onClick.GetPersistentTarget(i) == manager)), "Settings opens profile in " + name);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }

    private static void CheckUpdatedUI()
    {
        const string greenPath = "Assets/UI/GoldCards/Sprites/btn_green_r28.png";
        AssetDatabase.ImportAsset(greenPath, ImportAssetOptions.ForceUpdate);
        var blueImporter = (TextureImporter)AssetImporter.GetAtPath("Assets/UI/GoldCards/Sprites/btn_blue_r28.png");
        var greenImporter = (TextureImporter)AssetImporter.GetAtPath(greenPath);
        Assert(greenImporter.spritePixelsPerUnit == blueImporter.spritePixelsPerUnit &&
            greenImporter.spriteBorder == blueImporter.spriteBorder && greenImporter.spriteBorder != Vector4.zero &&
            greenImporter.spriteImportMode == blueImporter.spriteImportMode && greenImporter.alphaIsTransparency,
            "Automatic green sprite reimport retains matching PPU, alpha and 9-slice borders");
        string[] keys = { GeneralKey, JournalKey, "PendingPassiveIncomeTransaction_v1", "PendingCurrencyExchangeTransaction_v1",
            "PendingIapTransaction_v1", "__AvatarScenarioPlanet" };
        var saved = keys.ToDictionary(k => k, k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null);
        string[] flags = { "s_nonIapSaveFailed", "s_IapSaveFailed" };
        var savedFlags = flags.ToDictionary(k => k, k => typeof(SaveSystem).GetField(k, PrivateStatic).GetValue(null));
        var backupRegistry = (IDictionary)typeof(SaveSystem).GetField("s_pendingBackupOriginals", PrivateStatic).GetValue(null);
        var backupCopy = new Dictionary<object, object>(); foreach (DictionaryEntry e in backupRegistry) backupCopy[e.Key] = e.Value;
        var previousTranslations = LeanLocalization.CurrentTranslations;
        var localizationEvent = typeof(LeanLocalization).GetField("OnLocalizationChanged", PrivateStatic);
        var scene = SceneManager.GetActiveScene();
        UserProfilePanel panel = null;
        try
        {
            foreach (string key in keys) PlayerPrefs.DeleteKey(key);
            foreach (string flag in flags) typeof(SaveSystem).GetField(flag, PrivateStatic).SetValue(null, false);
            var catalog = AssetDatabase.LoadAssetAtPath<AvatarCatalog>(AvatarProfileInstaller.CatalogPath);
            var phrases = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Prefabs/UI/LeanLocalization.prefab")
                .GetComponentsInChildren<LeanPhrase>(true);
            void Language(string language)
            {
                LeanLocalization.CurrentTranslations = new Dictionary<string, LeanTranslation>();
                foreach (var phrase in phrases) phrase.Register(language, language);
                (localizationEvent.GetValue(null) as Action)?.Invoke();
            }
            Language("English");
            var go = new GameObject("AvatarUIRegressionContext"); go.SetActive(false);
            var context = go.AddComponent<GameManager>(); var manager = go.AddComponent<UserManager>();
            var save = go.AddComponent<SaveSystem>();
            var state = NewProfile(0);
            var general = new GeneralGameData(); general.SetData(JsonUtility.ToJson(state));
            Set(context, "_avatarCatalog", catalog); Set(context, "_generalGameData", general); Set(context, "_saveSystem", save);
            Set(manager, "_profileContext", context);
            Set(save, "_saveKeyName", "__AvatarScenarioPlanet");
            Invoke(save, "BindGameContext", context);
            go.SetActive(true);
            Set(context, "_isPlanetDataRestored", true); Set(context, "_avatarDataReady", true); Set(context, "_iapGameContextReady", true);
            Assert(context.IsProfileReady, "Isolated UI context is ready without login");
            void StoreState()
            {
                general.SetData(JsonUtility.ToJson(state));
                string raw = Envelope(state); PlayerPrefs.SetString(GeneralKey, raw);
                Invoke(save, "ConfirmRestoredContext", null, raw, false);
            }
            StoreState();
            context.OnProfileChanged += () => Invoke(manager, "HandleProfileChanged");
            panel = ((GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(AvatarProfileInstaller.PanelPath), scene)).GetComponent<UserProfilePanel>();
            Assert(Field<Transform>(panel, "_content").childCount == 0, "No demonstration avatar items in prefab");
            Invoke(panel, "Awake");
            panel.Open(manager);
            // Edit Mode doesn't run the MonoBehaviour enable lifecycle used in a player.
            if (!((localizationEvent.GetValue(null) as Action)?.GetInvocationList() ?? Array.Empty<Delegate>()).Any(d => ReferenceEquals(d.Target, panel)))
                Invoke(panel, "OnEnable");
            var items = Field<List<AvatarItemUI>>(panel, "_items");
            Assert(items.Count == 16, "One dynamic item per catalog entry");
            var builder = items[1]; var action = Field<Button>(builder, "_action");
            var priceGroup = Field<GameObject>(builder, "_priceGroup");
            var label = Field<TMP_Text>(builder, "_actionLabel");
            var selected = Field<GameObject>(builder, "_selectedIndicator");
            var status = Field<TMP_Text>(panel, "_status");
            var input = Field<TMP_InputField>(panel, "_nameInput");
            var change = Field<Button>(panel, "_changeName");
            var saveName = Field<Button>(panel, "_saveName");
            Assert(priceGroup.activeSelf && !label.gameObject.activeSelf && !selected.activeSelf &&
                action.image.sprite == Field<Sprite>(builder, "_purchaseSprite") && action.interactable,
                "Unowned item is blue, shows price and permits an insufficient-funds attempt");
            action.onClick.Invoke();
            Assert(status.text == LeanLocalization.GetTranslationText("profile_not_enough_diamonds", "") && context.Diamonds == 0,
                "Insufficient funds use the existing error without debit");
            var content = (RectTransform)Field<Transform>(panel, "_content");
            content.anchoredPosition = new Vector2(0, 137);
            Vector2 scrollPosition = content.anchoredPosition;
            var originalItems = items.ToArray();
            state.Diamonds = 20;
            Assert(AvatarProfileChanges.Purchase(ref state, catalog, "builder") == AvatarProfileResult.Success,
                "Prepare an owned avatar using the existing purchase operation");
            StoreState(); Invoke(panel, "ShowAvatarResult", AvatarProfileResult.Success, true);
            Assert(!priceGroup.activeSelf && label.gameObject.activeSelf && label.text == "Select" && !selected.activeSelf &&
                action.image.sprite == Field<Sprite>(builder, "_selectSprite") && action.interactable,
                "Purchased item is green and requires a separate selection");
            Assert(status.text == LeanLocalization.GetTranslationText("profile_avatar_purchased", "") &&
                Field<Image>(panel, "_currentAvatar").sprite == catalog.GetSprite("default"), "Purchase message and previous current avatar");
            action.onClick.Invoke();
            Assert(context.SelectedAvatarId == "builder" && selected.activeSelf && !priceGroup.activeSelf &&
                label.gameObject.activeSelf && label.text == "Selected" && !action.interactable &&
                action.image.sprite == Field<Sprite>(builder, "_selectedSprite") &&
                Field<Image>(panel, "_currentAvatar").sprite == catalog.GetSprite("builder"), "Selection immediately updates the grey item and current avatar");
            long revision = context.AvatarRevision;
            action.onClick.Invoke();
            Assert(context.AvatarRevision == revision, "Selected item cannot select or save again");
            foreach (string language in new[] { "English", "Ukrainian", "Russian", "Spanish" })
            {
                Language(language);
                Assert(label.text == LeanLocalization.GetTranslationText("Selected", "") &&
                    Field<TMP_Text>(items[0], "_actionLabel").text == LeanLocalization.GetTranslationText("Select", ""),
                    "Button states update after language change: " + language);
                foreach (string key in new[] { "profile_avatar_purchased", "profile_not_enough_diamonds", "profile_invalid_data", "profile_sync_error" })
                    Assert(!string.IsNullOrEmpty(LeanLocalization.GetTranslationText(key, "")), "Service message translation: " + key + "/" + language);
            }
            Language("English");
            Assert(items.SequenceEqual(originalItems) && content.anchoredPosition == scrollPosition,
                "State and language refresh preserve item instances and scroll position");
            Assert(change.gameObject.activeSelf && Field<TMP_Text>(panel, "_name").gameObject.activeSelf &&
                !input.gameObject.activeSelf && !saveName.gameObject.activeSelf, "Profile opens in display mode");
            change.onClick.Invoke();
            Assert(input.gameObject.activeSelf && saveName.gameObject.activeSelf && !change.gameObject.activeSelf &&
                !Field<TMP_Text>(panel, "_name").gameObject.activeSelf && input.text == context.UserName, "Edit mode contains the current name");
            input.text = " "; saveName.onClick.Invoke();
            Assert(input.gameObject.activeSelf && status.text == LeanLocalization.GetTranslationText("profile_invalid_data", ""),
                "Invalid name keeps edit mode and displays the existing validation error");
            input.text = "Updated name"; saveName.onClick.Invoke();
            Assert(!input.gameObject.activeSelf && change.gameObject.activeSelf && Field<TMP_Text>(panel, "_name").text == "Updated name" &&
                ReadEnvelope().UserName == "Updated name" && Field<bool>(manager, "_nameNeedsSync"),
                "Successful local name save returns to display mode and schedules sync");
            change.onClick.Invoke(); panel.Hide(); panel.Open(manager);
            Assert(!input.gameObject.activeSelf && change.gameObject.activeSelf && items.SequenceEqual(originalItems),
                "Close/reopen resets editing without duplicating cards");
            Set(manager, "_nameAttempts", 6);
            Invoke(panel, "Update");
            Assert(manager.SyncStatusKey == "profile_sync_error" && status.text.Contains(LeanLocalization.GetTranslationText("profile_sync_error", "")),
                "Name sync exhaustion is visible in FootnoteText");
            Invoke(panel, "ShowAvatarResult", AvatarProfileResult.Success, true);
            Assert(status.text.Contains(LeanLocalization.GetTranslationText("profile_avatar_purchased", "")) &&
                status.text.Contains(LeanLocalization.GetTranslationText("profile_sync_error", "")), "Sync errors remain visible alongside local success");
            panel.Open(manager);
            Assert(Field<int>(manager, "_nameAttempts") == 0 && manager.SyncStatusKey == "profile_sync_waiting",
                "Reopen offers retry through the existing retry method without a separate button");
            Assert(panel.GetComponent<PlanetInputBlocker>() != null &&
                panel.GetComponent<PlanetBuilder.Messages.MessageDisplayModalBlocker>() != null, "Profile retains planet and message modal blockers");
        }
        finally
        {
            if (panel != null) { Invoke(panel, "OnDisable"); Object.DestroyImmediate(panel.gameObject); }
            LeanLocalization.CurrentTranslations = previousTranslations;
            (localizationEvent.GetValue(null) as Action)?.Invoke();
            foreach (var pair in saved) { if (pair.Value == null) PlayerPrefs.DeleteKey(pair.Key); else PlayerPrefs.SetString(pair.Key, pair.Value); }
            foreach (var pair in savedFlags) typeof(SaveSystem).GetField(pair.Key, PrivateStatic).SetValue(null, pair.Value);
            backupRegistry.Clear(); foreach (var pair in backupCopy) backupRegistry[pair.Key] = pair.Value;
            PlayerPrefs.Save();
        }
    }

    private static T Field<T>(object target, string field) => (T)target.GetType().GetField(field, PrivateInstance).GetValue(target);

    private static void CheckCatalogContent(AvatarCatalog catalog)
    {
        string[] ids = { "default", "builder", "seafarer", "forest_wizard", "confectioner", "burger_king", "ice_explorer",
            "neon_traveler", "planet_creator", "disco_king", "lava_lord", "carnival_king", "tropical_traveler",
            "keeper_of_knowledge", "mars_explorer", "botanist" };
        double[] prices = { 0, 20, 50, 60, 30, 80, 100, 150, 120, 200, 200, 150, 40, 80, 50, 60 };
        var localization = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Prefabs/UI/LeanLocalization.prefab");
        Assert(localization != null, "Existing shared localization prefab is present");
        var phrases = localization.GetComponentsInChildren<LeanPhrase>(true);
        Assert(catalog.DefaultAvatarId == "default" && catalog.Avatars.Count == ids.Length &&
            catalog.Avatars.Count(a => a.Price == 0) == 1, "Exactly sixteen avatars and one free default");
        Assert(phrases.Count(p => p.name.StartsWith("avatar_name_", StringComparison.Ordinal)) == ids.Length,
            "Exactly sixteen avatar name keys in shared Lean Localization");
        for (int i = 0; i < ids.Length; i++)
        {
            var avatar = catalog.Avatars[i];
            Assert(avatar.Id == ids[i] && avatar.Price == prices[i] && AvatarCatalog.IsValidId(avatar.Id),
                "Stable avatar ID, price and order: " + ids[i]);
            Assert(AssetDatabase.GetAssetPath(avatar.Sprite) == "Assets/_Textures/planet-builder-avatars.png" &&
                avatar.Sprite.rect.width > 0 && avatar.Sprite.rect.height > 0 &&
                catalog.Avatars.Count(a => a.Sprite == avatar.Sprite) == 1,
                "Distinct assigned sprite from the existing atlas: " + ids[i]);
            string key = "avatar_name_" + avatar.Id;
            var matches = phrases.Where(p => p.name == key).ToArray();
            Assert(matches.Length == 1 && matches[0].Data == LeanPhrase.DataType.Text,
                "Unique text localization derived directly from ID: " + key);
            foreach (string language in new[] { "English", "Ukrainian", "Russian", "Spanish" })
            {
                LeanPhrase.Entry entry = null;
                Assert(matches[0].Entries.Count(e => e.Language == language) == 1 &&
                    matches[0].TryFindTranslation(language, ref entry) && !string.IsNullOrWhiteSpace(entry.Text),
                    key + " has a single nonempty " + language + " translation");
            }
        }
    }

    private static void CheckModalInput()
    {
        var go = new GameObject("AvatarModalInputScenario"); go.SetActive(false);
        var blocker = go.AddComponent<PlanetInputBlocker>();
        var rotation = go.AddComponent<DragRotateGPT>();
        try
        {
            Invoke(blocker, "OnEnable");
            Assert(PlanetInputBlocker.HasActiveBlockers, "Profile modal registers an input blocker");
            Invoke(rotation, "Update");
            Assert((bool)typeof(DragRotateGPT).GetField("_waitForTutorialRelease", PrivateInstance).GetValue(rotation),
                "Planet drag/pinch input waits for release after modal interaction");
        }
        finally { Invoke(blocker, "OnDisable"); Object.DestroyImmediate(go); }
    }

    private static string Envelope(GeneralGameDataSave data) => JsonUtility.ToJson(new SaveEnvelope { savedGeneralData = new List<string> { JsonUtility.ToJson(data) } });
    private static GeneralGameDataSave ReadEnvelope() => JsonUtility.FromJson<GeneralGameDataSave>(JsonUtility.FromJson<SaveEnvelope>(PlayerPrefs.GetString(GeneralKey)).savedGeneralData[0]);
    [Serializable] private sealed class SaveEnvelope { public List<string> savedGeneralData; }
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, PrivateInstance).SetValue(target, value);
    private static object Invoke(object target, string method, params object[] args) => Call(target.GetType().GetMethod(method, PrivateInstance), target, args);
    private static object InvokeStatic(Type type, string method) => Call(type.GetMethod(method, PrivateStatic), null, null);
    private static object Call(MethodInfo method, object target, object[] args)
    {
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException e) { throw e.InnerException ?? e; }
    }
    private static void Assert(bool condition, string message)
    {
        _checks++; if (!condition) throw new InvalidOperationException("Avatar scenario failed: " + message);
    }
}
