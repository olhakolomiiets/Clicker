using System;
using UnityEngine;

public enum LeaderboardApiEnvironment { Development, Production }

[Serializable]
public sealed class LeaderboardApiEnvironmentSettings
{
    public string ApiUrl;
    public bool AvatarSyncEnabled;
}

[CreateAssetMenu(fileName = ResourceName, menuName = "Planet Builder/Leaderboard API Configuration")]
public sealed class LeaderboardApiConfiguration : ScriptableObject
{
    public const string ResourceName = "LeaderboardApiConfiguration";
    public const string AssetPath = "Assets/Resources/" + ResourceName + ".asset";

    [Tooltip("Independent of Unity's Development Build option. Changes take effect at the next Play Mode session or application launch. Release builds using Development API require interactive confirmation; batch builds are blocked.")]
    public LeaderboardApiEnvironment Environment = LeaderboardApiEnvironment.Development;
    public LeaderboardApiEnvironmentSettings Production = new()
    {
        ApiUrl = "https://pbie.fatcat.com.ua/api/", AvatarSyncEnabled = false
    };
    public LeaderboardApiEnvironmentSettings Development = new()
    {
        ApiUrl = "https://pbie.fatcat.com.ua/api-dev/", AvatarSyncEnabled = true
    };

    private static ConnectionSettings? s_runtimeSettings;

    public readonly struct ConnectionSettings
    {
        public readonly LeaderboardApiEnvironment Environment;
        public readonly string ApiUrl;
        public readonly bool AvatarSyncEnabled;

        internal ConnectionSettings(LeaderboardApiEnvironment environment, string url, bool avatarSyncEnabled)
        {
            Environment = environment;
            ApiUrl = url;
            AvatarSyncEnabled = avatarSyncEnabled;
        }
    }

    public static ConnectionSettings Current
    {
        get
        {
            if (Application.isPlaying && s_runtimeSettings.HasValue) return s_runtimeSettings.Value;
            var configuration = Resources.Load<LeaderboardApiConfiguration>(ResourceName);
            if (configuration == null)
                throw new InvalidOperationException("Missing shared API configuration: " + AssetPath);
            ConnectionSettings settings = configuration.Resolve();
            // Keep login, subsequent writes and requests from other scenes in the same environment.
            if (Application.isPlaying) s_runtimeSettings = settings;
            return settings;
        }
    }

    public ConnectionSettings Resolve()
    {
        if (!Validate(out string error)) throw new InvalidOperationException(error);
        var settings = Environment == LeaderboardApiEnvironment.Production ? Production : Development;
        return new ConnectionSettings(Environment, NormalizeUrl(settings.ApiUrl), settings.AvatarSyncEnabled);
    }

    public bool Validate(out string error)
    {
        error = null;
        if (Environment != LeaderboardApiEnvironment.Development && Environment != LeaderboardApiEnvironment.Production)
            error = "Select Development or Production.";
        else if (!IsValidUrl(Production?.ApiUrl) || !IsValidUrl(Development?.ApiUrl))
            error = "Both API URLs must be absolute HTTPS URLs without credentials, query parameters or fragments.";
        else if (NormalizeUrl(Production.ApiUrl) == NormalizeUrl(Development.ApiUrl))
            error = "Development and Production must use different API URLs.";
        return error == null;
    }

    private static bool IsValidUrl(string value) => Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(uri.Host) &&
        string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);

    private static string NormalizeUrl(string value) => new Uri(value.Trim()).AbsoluteUri.TrimEnd('/') + "/";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeSettings() => s_runtimeSettings = null;

    private void OnValidate()
    {
        if (!Validate(out string error)) Debug.LogWarning(error, this);
    }
}
