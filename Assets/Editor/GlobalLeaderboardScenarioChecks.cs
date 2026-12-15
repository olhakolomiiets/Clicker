using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Networking;
using System.IO;
using System.Linq;
using System.Reflection;
using GoldCards.UI;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Entry = LeaderboardUser.LeaderboardEntry;

public static class GlobalLeaderboardScenarioChecks
{
    private static int _checks;
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Parts = "Assets/UI/GoldCards/Prefabs/Parts/";
    private static readonly string Snapshot = new('a', 32);

    [MenuItem("Tools/Planet Builder/Leaderboard/Run Global Scenario Checks")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before checks.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes before checks.");
        _checks = 0;
        CheckCache(); CheckParsing(); CheckScoreAcknowledgement(); CheckRowsAndPooling(); CheckSceneBindings();
        string result = $"Global leaderboard checks passed: {_checks} assertions. Synthetic 5803-player ranking, bounded pooled view, prepared styles, snapshot validation and five scene bindings. No HTTP or database requests.\n";
        File.WriteAllText("Temp/GlobalLeaderboardChecks.result", result);
        Debug.Log("[Leaderboard] " + result);
    }
    [MenuItem("Tools/Planet Builder/Leaderboard/Render Global Preview")]
    public static void RenderPreview()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before preview.");
        var source = Object.FindObjectsByType<LeaderboardView>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(v => v.gameObject.scene.path == "Assets/_Scenes/PlanetLevel1.unity");
        if (source == null) throw new InvalidOperationException("Open PlanetLevel1 before preview.");
        var original = SceneManager.GetActiveScene();
        var preview = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(preview);
        var texture = RenderTexture.GetTemporary(1080, 1920, 24); var previous = RenderTexture.active;
        Texture2D output = null;
        try
        {
            var canvasObject = new GameObject("Isolated preview", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(canvasObject, preview);
            var window = Object.Instantiate(source, canvasObject.transform); window.gameObject.SetActive(true);
            var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera;
            var cameraObject = new GameObject("Preview camera"); SceneManager.MoveGameObjectToScene(cameraObject, preview);
            var camera = cameraObject.AddComponent<Camera>(); camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.02f, .03f, .09f); camera.cullingMask = 1 << 31;
            camera.targetTexture = texture; camera.nearClipPlane = .1f;
            canvas.worldCamera = camera; canvas.planeDistance = 1;
            var view = canvasObject.AddComponent<LeaderboardVirtualList>();
            Set(view, "_scrollRect", window.ScrollRect); Set(view, "_content", window.ScrollRect.content);
            foreach (string field in new[] { "_rowPrefab", "_ownRowPrefab" })
                Set(view, field, AssetDatabase.LoadAssetAtPath<GameObject>(Parts + (field == "_rowPrefab" ? "LeaderboardRowMedal" : "LeaderboardRowOwn") + ".prefab").GetComponent<LeaderboardUser>());
            var cache = new LeaderboardPageCache(); cache.Replace(Page(5803), 100);
            var catalog = AssetDatabase.LoadAssetAtPath<AvatarCatalog>(AvatarProfileInstaller.CatalogPath);
            var status = window.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Ellipsis");
            status.gameObject.AddComponent<LayoutElement>().preferredHeight = status.GetPreferredValues("•••").y; status.text = "";
            view.Initialize(cache, 100, "player_2", catalog); view.SetOwnProfile("Current player", "default");
            window.GetComponentsInChildren<LeaderboardUser>(true).Single(r => r.name == "PlayerRow")
                .BindGlobal(EntryAt(2), "player_2", catalog, "Current player", "default");
            foreach (var child in canvasObject.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 31;
            Canvas.ForceUpdateCanvases(); view.Present(2); Canvas.ForceUpdateCanvases();
            foreach (var child in canvasObject.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 31;
            foreach (var text in canvasObject.GetComponentsInChildren<TMP_Text>(true)) text.ForceMeshUpdate(true);
            camera.Render(); RenderTexture.active = texture;
            output = new Texture2D(1080, 1920, TextureFormat.RGB24, false); output.ReadPixels(new Rect(0, 0, 1080, 1920), 0, 0); output.Apply();
            string path = Path.Combine(Path.GetTempPath(), "clicker-global-leaderboard-preview.png");
            File.WriteAllBytes(path, output.EncodeToPNG()); Debug.Log("[Leaderboard] Preview saved: " + path + ". Synthetic data; no HTTP requests.");
        }
        finally
        {
            RenderTexture.active = previous; if (output != null) Object.DestroyImmediate(output);
            RenderTexture.ReleaseTemporary(texture); SceneManager.SetActiveScene(original); EditorSceneManager.CloseScene(preview, true);
        }
    }
    private static Entry EntryAt(int rank) => new() { rank = rank, device_id = "player_" + rank, name = "Player " + rank,
        total_score = 100000.5 - rank / 2, avatar_id = rank % 2 == 0 ? null : "unknown_avatar" };
    private static LeaderboardPage Page(int total, int after = 0, int size = 100, string snapshot = null) => new()
    {
        success = true, snapshot_id = snapshot ?? Snapshot, total_count = total, as_of = 100, expires_at = 700,
        entries = Enumerable.Range(after + 1, Math.Min(size, total - after)).Select(EntryAt).ToArray(),
        next_cursor = Math.Min(after + size, total), has_more = after + size < total
    };
    private static void CheckCache()
    {
        var cache = new LeaderboardPageCache(); cache.Replace(Page(5803), 100);
        Assert(cache.Count == 100 && cache.Extent == 100 && cache.TotalCount == 5803, "First request contains only 100 players");
        for (int after = 100; after < 5803; after += 100) cache.Add(Page(5803, after), after, 100);
        Assert(cache.Count == 5803 && cache.Extent == 5803, "All pages including last three players");
        for (int rank = 1; rank <= 5803; rank++)
            Assert(cache.TryGet(rank, out var entry) && entry.device_id == "player_" + rank && cache.KnownRank(entry.device_id) == rank,
                "Every player appears exactly once at global rank " + rank);
        Assert(!cache.Add(Page(5803, 100), 100, 100) && cache.Count == 5803, "Repeated page is idempotent");
        var malformed = Page(5803, 100); malformed.entries[0].rank = 1;
        Reject(() => cache.Add(malformed, 100, 100), "Reject per-page ranks instead of global ranks");
        malformed = Page(5803, 100); malformed.entries[0].device_id = "player_1";
        Reject(() => cache.Add(malformed, 100, 100), "Reject cross-page duplicates before mutating cache");
        malformed = Page(5803, 100); malformed.entries[0].total_score++;
        Reject(() => cache.Add(malformed, 100, 100), "Reject a changed page inside an immutable snapshot");
        Reject(() => cache.Add(Page(5803, 200, 100, new string('b', 32)), 200, 100), "Reject stale or mixed snapshots");
        cache.Replace(Page(5803, snapshot: new string('b', 32)), 100, 5803);
        Assert(cache.Count == 100 && cache.Extent == 5803 && !cache.TryGet(2458, out _), "Refresh keeps scroll extent without downloading old pages");
        cache.Add(Page(5803, 2400, 100, new string('b', 32)), 2400, 100);
        Assert(cache.TryGet(2458, out _) && !cache.HasPage(100), "Sparse refreshed viewport loads directly by rank");
        cache.Replace(Page(42), 100, 5803); Assert(cache.Count == 42 && cache.Extent == 42, "Ranking shorter than 100 clamps prior extent");
        cache.Replace(Page(0), 100); Assert(cache.Count == 0 && cache.Extent == 0, "Empty ranking");
        cache.Replace(Page(201, size: 75), 75); cache.Add(Page(201, 75, 75), 75, 75); cache.Add(Page(201, 150, 75), 150, 75);
        Assert(cache.Count == 201 && cache.Extent == 201, "Configurable page size and incomplete final page");
    }
    private static void CheckParsing()
    {
        var page = Page(5803);
        var parsed = LeaderboardPageCache.ParsePage(JsonUtility.ToJson(page));
        Assert(parsed.entries.Length == 100 && parsed.entries[0].total_score == page.entries[0].total_score, "Double score preserved by JSON");
        foreach (string bad in new[] { "{}", "[]", "null", "<html>error</html>", "{\"success\":false}",
            "{\"success\":true,\"snapshot_id\":\"x\",\"entries\":[],\"total_count\":9223372036854775807,\"next_cursor\":0,\"has_more\":false}" })
            Reject(() => LeaderboardPageCache.ParsePage(bad), "Reject invalid/overflow JSON");
        foreach (int rank in new[] { 1, 75, 2458, 5803 })
        {
            var player = new LeaderboardPlayerRank { success = true, snapshot_id = Snapshot, total_count = 5803,
                rank = rank, device_id = "own", name = "Own", total_score = 1.875 };
            Assert(LeaderboardPageCache.ParsePlayer(JsonUtility.ToJson(player), Snapshot, "own", 5803).rank == rank,
                "Personal rank independent of loaded page: " + rank);
            Reject(() => LeaderboardPageCache.ParsePlayer(JsonUtility.ToJson(player), new string('b', 32), "own", 5803), "Reject old personal rank");
        }
        var invalid = Page(1); invalid.entries[0].total_score = double.PositiveInfinity;
        Reject(() => new LeaderboardPageCache().Replace(invalid, 100), "Reject nonfinite score");
        invalid = Page(100); invalid.has_more = true;
        Reject(() => new LeaderboardPageCache().Replace(invalid, 100), "Reject inconsistent end-of-ranking flag");
    }

    private static void CheckScoreAcknowledgement()
    {
        bool Accepted(string json) => (bool)typeof(Leaderboard).GetMethod("ScoreWriteAccepted", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { json });
        Assert(Accepted("{\"success\":true}") && Accepted("{\"status\":\"success\",\"message\":\"updated\"}"), "Score writes accept existing response formats");
        foreach (string json in new[] { "{\"success\":false}", "{\"status\":\"error\"}", "{\"error\":\"unknown_player\"}", "<html>error</html>", "", "[]" })
            Assert(!Accepted(json), "Malformed or refused score update is retriable");
    }
    private static void CheckRowsAndPooling()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        GameObject root = null;
        try
        {
            root = new GameObject("Isolated leaderboard check", typeof(RectTransform)); SceneManager.MoveGameObjectToScene(root, scene);
            var viewport = new GameObject("Viewport", typeof(RectTransform)).GetComponent<RectTransform>(); viewport.SetParent(root.transform, false);
            viewport.sizeDelta = new Vector2(566, 500);
            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>(); content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(.5f, 1);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>(); layout.spacing = 8;
            content.gameObject.AddComponent<ContentSizeFitter>();
            var scroll = root.AddComponent<ScrollRect>(); scroll.viewport = viewport; scroll.content = content;
            var common = AssetDatabase.LoadAssetAtPath<GameObject>(Parts + "LeaderboardRowMedal.prefab").GetComponent<LeaderboardUser>();
            var own = AssetDatabase.LoadAssetAtPath<GameObject>(Parts + "LeaderboardRowOwn.prefab").GetComponent<LeaderboardUser>();
            var view = root.AddComponent<LeaderboardVirtualList>();
            Set(view, "_scrollRect", scroll); Set(view, "_content", content); Set(view, "_rowPrefab", common); Set(view, "_ownRowPrefab", own);
            var catalog = AssetDatabase.LoadAssetAtPath<AvatarCatalog>(AvatarProfileInstaller.CatalogPath);
            var cache = new LeaderboardPageCache(); cache.Replace(Page(5803), 100);
            for (int i = 0; i < 9; i++) Object.Instantiate(common, content).name = "Design sample";
            view.Initialize(cache, 100, "player_2458", catalog);
            Assert(content.GetComponentsInChildren<LeaderboardRowView>(true).Length == 0, "Design samples removed before real rows are displayed"); view.SetOwnProfile("New name", "unknown_avatar");
            int request = -1; view.PageNeeded += after => request = after;
            view.Present(2458);
            Assert(view.ActiveRowCount > 0 && view.ActiveRowCount < 30, "Visible rows bounded by viewport");
            Assert(!layout.enabled && !content.GetComponent<ContentSizeFitter>().enabled, "Runtime virtualization owns Content extent");
            for (int after = 100; after < 5803; after += 100)
            {
                content.anchoredPosition = new Vector2(0, (cache.Extent - 7) * 80);
                Invoke(view, "OnScroll", Vector2.zero);
                Assert(view.NeededPage() == after && request == after, "Near-end scroll requests next cursor");
                float offset = view.ScrollOffset;
                cache.Add(Page(5803, after), after, 100); view.Present(2458);
                Assert(Mathf.Abs(view.ScrollOffset - offset) < .01f, "Appending preserves scroll position");
                Assert(view.ActiveRowCount < 30 && view.CreatedRowCount < 60, "Pool stays bounded while visiting all 5803 players");
            }
            content.anchoredPosition = new Vector2(0, 2454 * 80); Invoke(view, "OnScroll", Vector2.zero);
            var ownInstance = content.GetComponentsInChildren<LeaderboardUser>().Single(r => r.GetComponent<LeaderboardRowView>().Rank == 2458);
            Assert(ownInstance.name.StartsWith("LeaderboardRowOwn"), "Loaded own entry uses prepared own template");
            view.SetOwnProfile("Renamed locally", "default");
            Assert(Text(ownInstance, "nameText").text == "Renamed locally", "Own visible name updates immediately");
            Assert(Image(ownInstance, "avatar").sprite == catalog.GetSprite("default"), "Own local avatar and fallback are used");
            int count = view.CreatedRowCount;
            for (int i = 0; i < 50; i++) { content.anchoredPosition = new Vector2(0, i % 2 == 0 ? 0 : 200000); Invoke(view, "OnScroll", Vector2.zero); }
            Assert(view.CreatedRowCount <= count + 20 && view.ActiveRowCount < 30, "Rapid scrolling reuses pooled objects");
            content.anchoredPosition = new Vector2(0, content.rect.height - viewport.rect.height); Invoke(view, "OnScroll", Vector2.zero);
            Assert(view.NeededPage() == -1, "End of ranking stops requests");
            float preserved = view.ScrollOffset;
            cache.Replace(Page(5803, snapshot: new string('b', 32)), 100, 5803); view.Present(2458, true);
            Assert(Mathf.Abs(view.ScrollOffset - preserved) < .01f && view.NeededPage() == 5700, "Refresh retains bottom viewport and requests its sparse page");
            foreach (var prefab in new[] { common, own }) CheckStyles(prefab, catalog, content);
            // Fixed row lives outside Content and never joins its pool.
            var pinned = Object.Instantiate(own, root.transform); pinned.BindGlobal(new Entry { device_id = "own", rank = 2458,
                name = "Before", total_score = 123.875 }, "own", catalog, "After", "default");
            Assert(!pinned.transform.IsChildOf(content) && pinned.GetComponent<LeaderboardRowView>().Rank == 2458, "Pinned rank works before loading its page");
            pinned.DisplayUnknownRank("—"); Assert(Text(pinned, "medalText").text == "—", "Unknown rank has no fictional number");
            CheckControllerStates(root, view, pinned, catalog);
            // Generation prevents responses from a previous open/scene from applying.
            var controllerRoot = new GameObject("Inactive controller"); controllerRoot.SetActive(false); SceneManager.MoveGameObjectToScene(controllerRoot, scene);
            var controller = controllerRoot.AddComponent<Leaderboard>(); Set(controller, "_generation", 7);
            Assert(!(bool)Invoke(controller, "IsCurrent", 6) && !(bool)Invoke(controller, "IsCurrent", 7), "Disabled controller rejects all network responses");
            Invoke(controller, "DisablePaging"); Assert((int)Get(controller, "_generation") == 8, "Closing/scene unload invalidates in-flight generation");
        }
        finally
        {
            foreach (var r in scene.GetRootGameObjects())
                foreach (var controller in r.GetComponentsInChildren<Leaderboard>(true)) Invoke(controller, "OnDisable");
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
    // Run the actual controller iterators with supplied transport results. SendWebRequest is never called.
    private static void CheckControllerStates(GameObject parent, LeaderboardVirtualList view, LeaderboardUser pinned, AvatarCatalog catalog)
    {
        var contextObject = new GameObject("Offline test profile"); contextObject.SetActive(false); contextObject.transform.SetParent(parent.transform);
        var context = contextObject.AddComponent<GameManager>();
        var data = new GeneralGameData { UserName = "Local name", TotalScore = 123.875 };
        Set(context, "_generalGameData", data); Set(context, "_avatarCatalog", catalog);
        string saved = data.GetSaveData();
        var go = new GameObject("Controller fixture"); go.SetActive(false); go.transform.SetParent(parent.transform);
        var controller = go.AddComponent<Leaderboard>(); var window = go.AddComponent<LeaderboardView>(); Set(window, "scrollRect", view.ScrollRect);
        var status = new GameObject("Status", typeof(RectTransform)).AddComponent<TextMeshProUGUI>(); status.transform.SetParent(go.transform);
        var retry = status.gameObject.AddComponent<Button>(); retry.transition = Selectable.Transition.None;
        Set(controller, "_profileContext", context); Set(controller, "_virtualList", view); Set(controller, "_playerRow", pinned);
        Set(controller, "_window", window); Set(controller, "_statusLabel", status); Set(controller, "_retryButton", retry);
        view.Content.anchoredPosition = Vector2.zero;
        data.UserName = string.Empty;
        go.SetActive(true); Invoke(controller, "OnEnable"); controller.StopAllCoroutines();
        data.UserName = "Local name";
        int generation = (int)Get(controller, "_generation"); string id = (string)Get(controller, "deviceID");
        Assert((bool)Invoke(controller, "IsCurrent", generation) && !(bool)Invoke(controller, "IsCurrent", generation - 1), "Only current enabled generation can apply responses");
        var cache = (LeaderboardPageCache)Get(controller, "_pages");
        Set(controller, "_pagingBusy", true); Set(controller, "_needsSnapshot", false);
        Drive(controller, (IEnumerator)Invoke(controller, "RefreshSnapshot", generation), (0L, "", false));
        Assert((bool)Get(controller, "_pagingBlocked") && (bool)Get(controller, "_needsSnapshot") && cache.Count == 0, "Offline score failure preserves data and offers retry");
        Assert((string)Get(view, "_localName") == "Local name", "Refresh picks up saved identity that became ready after enable");
        Invoke(controller, "Update"); Assert(cache.Count == 0, "Blocked state does not automatically flood requests");
        Set(controller, "_pagingBlocked", false); Set(controller, "_needsSnapshot", false); Set(controller, "_pagingBusy", true);
        string rankJson = JsonUtility.ToJson(new LeaderboardPlayerRank { success = true, snapshot_id = Snapshot, total_count = 5803,
            device_id = id, rank = 2458, total_score = 123.875, name = "Server name" });
        Drive(controller, (IEnumerator)Invoke(controller, "RefreshSnapshot", generation), (200L, "{\"success\":true}", true),
            (200L, JsonUtility.ToJson(Page(5803)), true), (200L, rankJson, true));
        Assert(cache.Count == 100 && (int)Get(controller, "_personalRank") == 2458 && !cache.TryGet(2458, out _), "Personal rank arrives while only first 100 are cached");
        Assert(Text(pinned, "nameText").text == "Local name", "Pinned card uses local name over frozen server name");
        Assert((double)Get(controller, "_sentScore") == 123.875 && !(bool)Get(controller, "_pagingBusy"), "Successful score is acknowledged and pipeline unlocks");
        var contextChanged = Get(context, "OnProfileChanged") as Action;
        Assert(contextChanged != null, "Global UI subscribes directly to the existing profile context");
        data.UserName = "Context event name"; contextChanged.Invoke();
        Assert(Text(pinned, "nameText").text == "Context event name", "Context event refreshes pinned local identity");
        data.UserName = "Local name"; contextChanged.Invoke();
        int before = cache.Count;
        Set(controller, "_pagingBusy", true); Invoke(controller, "RequestPage", 100);
        Assert(cache.Count == before, "Concurrent page request is ignored");
        controller.RetryLeaderboard(); Assert((bool)Get(controller, "_pagingBusy"), "Retry cannot start another active request");
        Drive(controller, (IEnumerator)Invoke(controller, "LoadPage", 100, generation), (503L, "{}", false));
        Assert(cache.Count == 100 && (bool)Get(controller, "_pagingBlocked") && retry.interactable, "Temporary page error keeps rows and enables retry");
        Set(controller, "_pagingBlocked", false); Set(controller, "_pagingBusy", true);
        Drive(controller, (IEnumerator)Invoke(controller, "LoadPage", 100, generation), (200L, JsonUtility.ToJson(Page(5803, 100)), true));
        Assert(cache.Count == 200 && cache.HasPage(100), "Retry of failed page appends once");
        Set(controller, "_pagingBusy", true);
        Drive(controller, (IEnumerator)Invoke(controller, "RefreshSnapshot", generation),
            (200L, JsonUtility.ToJson(Page(5803)), true), (200L, rankJson, true));
        Assert(cache.Count == 200 && cache.HasPage(100), "Reused immutable snapshot retains already loaded pages without refetching");
        Invoke(controller, "RequestPage", 100); Assert(!(bool)Get(controller, "_pagingBusy"), "Already cached page never starts another request");
        Set(controller, "_pagingBusy", true);
        Drive(controller, (IEnumerator)Invoke(controller, "FetchPersonalRank", generation), (404L, "<html>not found</html>", false));
        Set(controller, "_pagingBusy", false); Invoke(controller, "FinishPagingStatus");
        Assert((bool)Get(controller, "_rankNeedsRetry") && cache.Count == 200 && retry.interactable, "Missing rank endpoint does not break paginated list");
        Set(controller, "_pagingBusy", true);
        Drive(controller, (IEnumerator)Invoke(controller, "RetryPersonalRank", generation), (200L, rankJson, true));
        Assert(!(bool)Get(controller, "_rankNeedsRetry") && (int)Get(controller, "_personalRank") == 2458, "Personal rank retries independently");
        Drive(controller, (IEnumerator)Invoke(controller, "FetchPersonalRank", generation), (404L, "{\"error\":\"player_not_found\"}", false));
        Invoke(controller, "FinishPagingStatus");
        Assert((string)Get(controller, "_statusKey") == "leaderboard_unregistered" && Text(pinned, "medalText").text == "—", "Unregistered player has explicit state and unknown rank");
        Set(controller, "_pagingBusy", true);
        Drive(controller, (IEnumerator)Invoke(controller, "LoadPage", 200, generation), (410L, "{}", false));
        Assert((bool)Get(controller, "_needsSnapshot") && cache.Count == 200, "Expired snapshot schedules coherent refresh without mixing data");
        Set(controller, "_needsSnapshot", false); Set(controller, "_pagingBusy", true);
        var delayed = (IEnumerator)Invoke(controller, "LoadPage", 200, generation);
        Assert(delayed.MoveNext(), "Delayed request starts"); DiscardTransport(delayed.Current);
        Invoke(controller, "OnDisable"); go.SetActive(false); Response(controller, 200, JsonUtility.ToJson(Page(5803, 200)), true);
        Assert(!delayed.MoveNext() && cache.Count == 200, "Late response after close or scene change is ignored");
        go.SetActive(true); Invoke(controller, "OnEnable"); controller.StopAllCoroutines();
        generation = (int)Get(controller, "_generation");
        Assert(generation > 1 && (bool)Get(controller, "_needsSnapshot"), "Reopening requires a fresh snapshot and renews generation");
        Set(controller, "_needsSnapshot", false); Set(controller, "_pagingBusy", true);
        Drive(controller, (IEnumerator)Invoke(controller, "RefreshSnapshot", generation), (200L, "[" + string.Join(",", Enumerable.Range(1, 100).Select(r => JsonUtility.ToJson(EntryAt(r)))) + "]", true));
        Assert(cache.SnapshotId == Snapshot && cache.Count == 200 && (bool)Get(controller, "_pagingBlocked") &&
            Text(pinned, "medalText").text == "—", "Old API response retains cached data, reports error and never creates top-100 mode");
        cache.Replace(Page(5803), 100); Set(controller, "deviceID", "player_2458"); Set(controller, "_personalRank", 0);
        view.Initialize(cache, 100, "player_2458", catalog); Set(controller, "_needsSnapshot", false); Set(controller, "_pagingBlocked", false); Set(controller, "_pagingBusy", true);
        Drive(controller, (IEnumerator)Invoke(controller, "LoadPage", 2400, generation), (200L, JsonUtility.ToJson(Page(5803, 2400)), true));
        Assert((int)Get(controller, "_personalRank") == 2458 && Text(pinned, "medalText").text == "2458",
            "Loading own page restores a genuine rank even if personal endpoint was unavailable");
        Assert(data.GetSaveData() == saved, "Leaderboard never mutates owned avatars or saved profile");
        Invoke(controller, "OnDisable"); go.SetActive(false);
        Assert(Get(context, "OnProfileChanged") == null, "Closing detaches the profile listener");
    }
    private static void Drive(Leaderboard controller, IEnumerator routine, params (long status, string body, bool ok)[] responses)
    {
        var queue = new Queue<(long status, string body, bool ok)>(responses);
        void Step(IEnumerator iterator)
        {
            while (iterator.MoveNext())
            {
                if (iterator.Current is not IEnumerator nested) throw new InvalidOperationException("Unexpected yield in controller scenario");
                if (nested.GetType().Name.Contains("SendPaged"))
                {
                    DiscardTransport(nested); var response = queue.Dequeue(); Response(controller, response.status, response.body, response.ok);
                }
                else Step(nested);
            }
        }
        Step(routine); Assert(queue.Count == 0, "Pipeline consumed expected serial requests");
    }
    private static void Response(Leaderboard controller, long status, string body, bool ok)
    { Set(controller, "_httpStatus", status); Set(controller, "_httpBody", body); Set(controller, "_httpOk", ok); }
    private static void DiscardTransport(object transport)
    {
        var request = transport.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(f => f.FieldType == typeof(UnityWebRequest)).Select(f => f.GetValue(transport) as UnityWebRequest).First(r => r != null);
        Assert(request.url.StartsWith(LeaderboardApiConfiguration.Current.ApiUrl, StringComparison.Ordinal), "Every new request resolves shared environment");
        Assert(!request.isDone, "Transport not sent during simulation"); request.Dispose();
        (transport as IDisposable)?.Dispose();
    }
    private static void CheckStyles(LeaderboardUser prefab, AvatarCatalog catalog, Transform parent)
    {
        var row = Object.Instantiate(prefab, parent); var visual = row.GetComponent<LeaderboardRowView>();
        var props = new SerializedObject(visual);
        for (int rank = 1; rank <= 5; rank++)
        {
            row.BindGlobal(new Entry { rank = rank, device_id = "own", name = "Old", total_score = 1234567.875, avatar_id = "unknown" },
                "own", catalog, "Current", "default");
            int style = rank <= 3 ? rank - 1 : 3;
            Assert(visual.Rank == rank && Image(row, "medal").sprite == props.FindProperty("medalSprites").GetArrayElementAtIndex(style).objectReferenceValue,
                prefab.name + " medal/plain state at global rank " + rank);
            Assert(Image(row, "ring").sprite == props.FindProperty("ringSprites").GetArrayElementAtIndex(style).objectReferenceValue,
                prefab.name + " preserves own/rank ring at " + rank);
            Assert(Text(row, "nameText").text == "Current" && Text(row, "scoreText").text == GoldCardsFormat.Number(1234567.875), "Identity and double score");
            var layers = new SerializedObject(visual).FindProperty("scoreTextLayers");
            Assert(layers.arraySize == 1 && ((TMP_Text)layers.GetArrayElementAtIndex(0).objectReferenceValue).text == Text(row, "scoreText").text,
                "Prepared ScoreText/Fill layer shows actual score instead of preview placeholder");
        }
        row.BindGlobal(new Entry { rank = 4, device_id = "other", avatar_id = "unknown" }, "own", catalog, "Local", "default");
        Assert(Image(row, "avatar").sprite == catalog.GetSprite("default"), "Unknown other avatar falls back to catalog default");
        Object.DestroyImmediate(row.gameObject);
    }
    private static void CheckSceneBindings()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        var wiring = new List<string>();
        try
        {
            foreach (string name in AvatarProfileInstaller.Scenes)
            {
                var scene = EditorSceneManager.OpenScene("Assets/_Scenes/" + name + ".unity", OpenSceneMode.Single);
                var controller = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Leaderboard>(true)).Single();
                var props = new SerializedObject(controller);
                string Hierarchy(Transform t) => t == null ? "missing" : t.parent == null ? t.name : Hierarchy(t.parent) + "/" + t.name;
                var context = props.FindProperty("_profileContext").objectReferenceValue as GameManager;
                wiring.Add(name + ": Leaderboard=" + Hierarchy(controller.transform) + "; GameManager=" + Hierarchy(context != null ? context.transform : null));
                foreach (var button in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)))
                    for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                    {
                        Object target = button.onClick.GetPersistentTarget(i);
                        if (target == controller.gameObject || target is Component component && component.gameObject == controller.gameObject)
                            wiring.Add("  Button=" + Hierarchy(button.transform) + "; Method=" + button.onClick.GetPersistentMethodName(i));
                    }
                var view = props.FindProperty("_virtualList").objectReferenceValue as LeaderboardVirtualList;
                if (name == "PlanetLevel1") Assert(view != null, "Reference scene keeps its prepared global UI");
                if (view == null)
                {
                    Assert(!controller.TryValidateConfiguration(out _), name + " is explicitly pending manual global UI wiring");
                    Invoke(controller, "OnEnable"); Invoke(controller, "Update"); controller.RetryLeaderboard();
                    Assert(!(bool)Get(controller, "_pagingReady") && Get(controller, "_activeRequest") == null,
                        name + " missing UI does not start requests or throw");
                    Invoke(controller, "OnDisable");
                    continue;
                }
                Assert(controller.TryValidateConfiguration(out _), name + " global UI configuration is valid");
                Assert(props.FindProperty("_pageSize").intValue == 100 && props.FindProperty("_refreshSeconds").floatValue >= 15,
                    "Default 100 and throttled refresh configured");
                foreach (string field in new[] { "_playerRow", "_window", "_statusLabel", "_retryButton", "_profileContext" })
                    Assert(props.FindProperty(field).objectReferenceValue != null, "Controller Inspector binding " + field);
                var player = (LeaderboardUser)props.FindProperty("_playerRow").objectReferenceValue;
                var vp = new SerializedObject(view);
                Assert(!player.transform.IsChildOf(view.Content) && view.ScrollRect.content == view.Content, "Pinned PlayerRow outside scroll content");
                foreach (string field in new[] { "_rowPrefab", "_ownRowPrefab" }) Assert(vp.FindProperty(field).objectReferenceValue != null, "Pool Inspector binding " + field);
                foreach (string field in new[] { "leaderboardEntryPrefab", "leaderboardContainer", "_gameRules", "serviceText", "_userManager", "totalScore" })
                    Assert(props.FindProperty(field) == null, "Removed legacy controller field " + field);
                var window = new SerializedObject(props.FindProperty("_window").objectReferenceValue);
                foreach (string field in new[] { "content", "rowPrefab", "playerRow" })
                    Assert(window.FindProperty(field).objectReferenceValue == null, "Gameplay window has no unused preview binding " + field);
                Assert(!AssetDatabase.GetDependencies(scene.path, true).Contains("Assets/_Prefabs/Leaderboard/LeaderboardEntry.prefab"),
                    "PlanetLevel1 has no dependency on obsolete LeaderboardEntry");
                Assert(player.gameObject.name == "PlayerRow" && ((TMP_Text)props.FindProperty("_statusLabel").objectReferenceValue).name == "Ellipsis", "Existing prepared objects reused");
            }
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
        File.WriteAllLines("Temp/LeaderboardCleanupSceneBindings.result", wiring);
    }
    private static TMP_Text Text(LeaderboardUser row, string field) => (TMP_Text)new SerializedObject(row.GetComponent<LeaderboardRowView>()).FindProperty(field).objectReferenceValue;
    private static Image Image(LeaderboardUser row, string field) => (Image)new SerializedObject(row.GetComponent<LeaderboardRowView>()).FindProperty(field).objectReferenceValue;
    private static object Get(object target, string field) => target.GetType().GetField(field, Private).GetValue(target);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
    private static object Invoke(object target, string method, params object[] args) => target.GetType().GetMethod(method, Private).Invoke(target, args);
    private static void Assert(bool value, string message) { _checks++; if (!value) throw new InvalidOperationException("Leaderboard check failed: " + message); }
    private static void Reject(Action action, string message)
    {
        bool rejected = false; try { action(); } catch (Exception) { rejected = true; }
        Assert(rejected, message);
    }
}
