using System;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor;
using UnityEngine;

public sealed class LeaderboardApiBuildGuard : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        var configuration = AssetDatabase.LoadAssetAtPath<LeaderboardApiConfiguration>(LeaderboardApiConfiguration.AssetPath);
        if (configuration != null && Resources.Load<LeaderboardApiConfiguration>(LeaderboardApiConfiguration.ResourceName) != configuration)
            throw new BuildFailedException("The shared API resource does not match " + LeaderboardApiConfiguration.AssetPath);
        ValidateForBuild(configuration, (report.summary.options & BuildOptions.Development) != 0);
    }

    public static void ValidateForBuild(LeaderboardApiConfiguration configuration, bool developmentBuild)
        => ValidateForBuild(configuration, developmentBuild, Application.isBatchMode, ConfirmInternalTesting);

    internal static void ValidateForBuild(LeaderboardApiConfiguration configuration, bool developmentBuild,
        bool batchMode, Func<string, bool> confirm)
    {
        if (configuration == null)
            throw new BuildFailedException("Missing API configuration: " + LeaderboardApiConfiguration.AssetPath);
        if (!configuration.Validate(out string error)) throw new BuildFailedException(error);
        if (developmentBuild || configuration.Environment == LeaderboardApiEnvironment.Production) return;

        var settings = configuration.Resolve();
        string warning = "This release build will use the Development Leaderboard API:\n" + settings.ApiUrl +
            "\nAvatar sync: " + (settings.AvatarSyncEnabled ? "Enabled" : "Disabled") +
            "\n\nContinue only for internal testing (Google Play Internal Testing / TestFlight). " +
            "Select Production in " + LeaderboardApiConfiguration.AssetPath + " before public distribution.";
        Debug.LogWarning(warning, configuration);
        if (batchMode)
            throw new BuildFailedException("Release build with Development API requires interactive confirmation. " +
                "Batch builds cannot confirm it; select Production or enable Development Build for automated testing.");
        if (confirm == null || !confirm(warning))
            throw new BuildFailedException("Build cancelled: use of the Development API in a release build was not confirmed.");
    }

    private static bool ConfirmInternalTesting(string warning) => EditorUtility.DisplayDialog(
        "Release build uses Development API", warning, "Build for internal testing", "Cancel build");
}
