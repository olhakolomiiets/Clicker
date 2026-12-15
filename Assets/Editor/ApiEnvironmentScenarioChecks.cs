using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class ApiEnvironmentScenarioChecks
{
    private static int _checks;
    private static readonly string[] Endpoints = { "login.php", "leaderboard.php", "update_name.php", "update_score.php", "update_avatar.php", "get_player_rank.php" };

    [MenuItem("Tools/Planet Builder/API/Run Environment Scenario Checks")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before environment checks.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes before environment checks.");
        _checks = 0;
        var sample = ScriptableObject.CreateInstance<LeaderboardApiConfiguration>();
        var configuration = AssetDatabase.LoadAssetAtPath<LeaderboardApiConfiguration>(LeaderboardApiConfiguration.AssetPath);
        Assert(configuration != null && Resources.Load<LeaderboardApiConfiguration>(LeaderboardApiConfiguration.ResourceName) == configuration,
            "Inspector asset and runtime resource must be the same object");
        Assert(configuration.Environment == LeaderboardApiEnvironment.Development, "Development is selected for functional testing");
        Assert(configuration.Production.ApiUrl == "https://pbie.fatcat.com.ua/api/" && !configuration.Production.AvatarSyncEnabled,
            "Production URL and disabled avatar sync");
        Assert(configuration.Development.ApiUrl == "https://pbie.fatcat.com.ua/api-dev/" && configuration.Development.AvatarSyncEnabled,
            "Development URL and enabled avatar sync");
        var originalEnvironment = configuration.Environment;
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            CheckConfiguration(sample);
            foreach (string name in AvatarProfileInstaller.Scenes)
            {
                var scene = EditorSceneManager.OpenScene("Assets/_Scenes/" + name + ".unity", OpenSceneMode.Single);
                // OpenScene can unload an asset referenced only by a managed local variable.
                configuration = AssetDatabase.LoadAssetAtPath<LeaderboardApiConfiguration>(LeaderboardApiConfiguration.AssetPath);
                var managers = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UserManager>(true)).ToArray();
                var leaderboards = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Leaderboard>(true)).ToArray();
                Assert(managers.Length == 1 && leaderboards.Length == 1, "Working clients found in " + name);
                foreach (var environment in new[] { LeaderboardApiEnvironment.Development, LeaderboardApiEnvironment.Production })
                {
                    configuration.Environment = environment;
                    string expectedUrl = environment == LeaderboardApiEnvironment.Development
                        ? "https://pbie.fatcat.com.ua/api-dev/" : "https://pbie.fatcat.com.ua/api/";
                    Assert(managers[0].ApiUrl == expectedUrl && managers[0].AvatarSyncEnabled == (environment == LeaderboardApiEnvironment.Development),
                        name + " UserManager uses the shared URL and sync flag for " + environment);
                    Assert(ReadUrl(leaderboards[0]) == expectedUrl, name + " Leaderboard uses the same environment");
                    foreach (string endpoint in Endpoints)
                        Assert(new Uri(managers[0].ApiUrl + endpoint).AbsoluteUri == expectedUrl + endpoint,
                            name + " routes " + endpoint + " to " + environment);
                    Assert(ReadUrl(leaderboards[0]) + "leaderboard.php" == expectedUrl + "leaderboard.php" &&
                        ReadUrl(leaderboards[0]) + "update_score.php" == expectedUrl + "update_score.php",
                        name + " leaderboard reads and score writes stay together");
                }
                configuration.Environment = originalEnvironment;
                var managerProperties = new SerializedObject(managers[0]);
                var leaderboardProperties = new SerializedObject(leaderboards[0]);
                Assert(managerProperties.FindProperty("apiUrl") == null && managerProperties.FindProperty("_avatarSyncEnabled") == null &&
                    leaderboardProperties.FindProperty("apiUrl") == null, name + " has no per-scene API options");
                Assert(leaderboardProperties.FindProperty("leaderboardEntryPrefab") == null &&
                    leaderboardProperties.FindProperty("_gameRules") == null && leaderboardProperties.FindProperty("_userManager") == null &&
                    managerProperties.FindProperty("_gameRules") == null, name + " has no obsolete controller dependencies");
                string serialized = File.ReadAllText(scene.path);
                Assert(!serialized.Contains("  apiUrl:") && !serialized.Contains("  _avatarSyncEnabled:"), name + " has no stale serialized API options");
            }
            string result = $"API environment checks passed: {_checks} assertions. Five scenes, both environments, six endpoints. No HTTP requests or writes were made.\n";
            File.WriteAllText("Temp/ApiEnvironmentChecks.result", result);
            Debug.Log("[API] " + result);
        }
        finally
        {
            configuration = AssetDatabase.LoadAssetAtPath<LeaderboardApiConfiguration>(LeaderboardApiConfiguration.AssetPath);
            if (configuration != null) configuration.Environment = originalEnvironment;
            Object.DestroyImmediate(sample);
            EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
    }

    private static void CheckConfiguration(LeaderboardApiConfiguration configuration)
    {
        Assert(configuration.Validate(out _), "Default configuration is valid");
        var snapshot = configuration.Resolve();
        configuration.Environment = LeaderboardApiEnvironment.Production;
        Assert(snapshot.Environment == LeaderboardApiEnvironment.Development && snapshot.ApiUrl.EndsWith("/api-dev/") && snapshot.AvatarSyncEnabled,
            "An existing session snapshot does not change when the Inspector asset changes");
        Assert(configuration.Resolve().ApiUrl.EndsWith("/api/") && !configuration.Resolve().AvatarSyncEnabled,
            "A new session resolves Production settings");
        configuration.Production.AvatarSyncEnabled = true;
        Assert(configuration.Resolve().AvatarSyncEnabled, "Each environment owns its own sync switch");
        Assert(configuration.Development.AvatarSyncEnabled, "Changing Production does not change Development");
        configuration.Production.AvatarSyncEnabled = false;
        CheckBuildPolicy(configuration);
        AssertBuildRejected(null, true, "Missing configuration blocked even in development build");
        string original = configuration.Development.ApiUrl;
        foreach (string invalid in new[] { "", "relative/api/", "http://example.test/api/", "https://user:password@example.test/api/",
            "https://example.test/api/?environment=dev", "https://example.test/api/#dev" })
        {
            configuration.Development.ApiUrl = invalid;
            Assert(!configuration.Validate(out _), "Invalid API base URL rejected");
            AssertBuildRejected(configuration, true, "Invalid configuration blocked before build");
            AssertBuildRejected(() => LeaderboardApiBuildGuard.ValidateForBuild(configuration, false, false, _ =>
            {
                throw new InvalidOperationException("Invalid configuration must not reach confirmation.");
            }), "Confirmation cannot bypass invalid configuration");
        }
        configuration.Development.ApiUrl = configuration.Production.ApiUrl.TrimEnd('/');
        Assert(!configuration.Validate(out _), "Identical normalized URLs rejected");
        AssertBuildRejected(configuration, true, "Identical normalized URLs blocked before build");
        configuration.Development.ApiUrl = original.TrimEnd('/');
        Assert(configuration.Resolve().ApiUrl == original, "Trailing slash normalized for endpoint concatenation");
        configuration.Development.ApiUrl = original;
        configuration.Environment = (LeaderboardApiEnvironment)123;
        Assert(!configuration.Validate(out _), "Unknown environment rejected without falling back to Production");
        AssertBuildRejected(configuration, true, "Unknown environment blocked before build");
        configuration.Environment = LeaderboardApiEnvironment.Development;
    }

    private static void CheckBuildPolicy(LeaderboardApiConfiguration configuration)
    {
        foreach (var environment in new[] { LeaderboardApiEnvironment.Production, LeaderboardApiEnvironment.Development })
        foreach (bool developmentBuild in new[] { false, true })
        foreach (bool batchMode in new[] { false, true })
        {
            if (environment == LeaderboardApiEnvironment.Development && !developmentBuild) continue;
            configuration.Environment = environment;
            LeaderboardApiBuildGuard.ValidateForBuild(configuration, developmentBuild, batchMode, _ =>
            {
                throw new InvalidOperationException("This combination must not ask for confirmation.");
            });
            Assert(configuration.Environment == environment,
                $"{environment}, Development Build={developmentBuild}, batch={batchMode}: accepted without changing environment");
        }

        configuration.Environment = LeaderboardApiEnvironment.Development;
        int confirmations = 0;
        LeaderboardApiBuildGuard.ValidateForBuild(configuration, false, false, warning =>
        {
            confirmations++;
            Assert(warning.Contains("Development") && warning.Contains(configuration.Resolve().ApiUrl) &&
                warning.Contains("Avatar sync: Enabled") && warning.Contains("internal testing"),
                "Confirmation identifies the selected API, avatar sync and distribution purpose");
            return true;
        });
        Assert(confirmations == 1, "Release with Development API proceeds after one explicit confirmation");
        AssertDevelopmentSettingsUnchanged(configuration);
        AssertBuildRejected(() => LeaderboardApiBuildGuard.ValidateForBuild(configuration, false, false, _ =>
        {
            confirmations++;
            return false;
        }), "Cancelling a subsequent build aborts it; previous approval is not remembered");
        Assert(confirmations == 2, "Each Development API release build needs a fresh confirmation");
        AssertDevelopmentSettingsUnchanged(configuration);
        AssertBuildRejected(() => LeaderboardApiBuildGuard.ValidateForBuild(configuration, false, false, null),
            "Missing confirmation cannot implicitly approve a build");
        AssertBuildRejected(() => LeaderboardApiBuildGuard.ValidateForBuild(configuration, false, true, _ =>
        {
            throw new InvalidOperationException("Batch builds must not display or invoke confirmation.");
        }), "Batch release with Development API is blocked before confirmation");
        AssertDevelopmentSettingsUnchanged(configuration);
    }

    private static void AssertDevelopmentSettingsUnchanged(LeaderboardApiConfiguration configuration)
    {
        var settings = configuration.Resolve();
        Assert(settings.Environment == LeaderboardApiEnvironment.Development &&
            settings.ApiUrl == "https://pbie.fatcat.com.ua/api-dev/" && settings.AvatarSyncEnabled,
            "Build policy preserves Development API and avatar sync without fallback");
    }

    private static string ReadUrl(object target) => (string)target.GetType()
        .GetProperty("ApiUrl", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

    private static void AssertBuildRejected(LeaderboardApiConfiguration configuration, bool development, string message)
        => AssertBuildRejected(() => LeaderboardApiBuildGuard.ValidateForBuild(configuration, development), message);

    private static void AssertBuildRejected(Action build, string message)
    {
        bool rejected = false;
        try { build(); }
        catch (BuildFailedException) { rejected = true; }
        Assert(rejected, message);
    }
    private static void Assert(bool condition, string message)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException("API environment scenario failed: " + message);
    }
}
