using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Random = UnityEngine.Random;

public partial class UserManager : MonoBehaviour
{
    private string deviceID;
    private string userName;

    public double totalScore;

    void Start()
    {
        deviceID = SystemInfo.deviceUniqueIdentifier;
        StartProfileSession();
    }

    private void OnApplicationQuit()
    {
        UpdateLeaderboardData();
    }

    private bool IsInternetAvailable()
    {
        return Application.internetReachability != NetworkReachability.NotReachable;
    }

    #region LOGIN

    IEnumerator Login()
    {
        string url = ApiUrl + "login.php";

        userName = CurrentName;
        if (string.IsNullOrWhiteSpace(userName))
            userName = "Planet_" + Random.Range(1000, 9999);
        string json = JsonUtility.ToJson(new LoginPayload { device_id = deviceID, name = userName });

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            _activeProfileRequest = request;
            request.timeout = RequestTimeout;
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            _activeProfileRequest = null;
            HandleLoginResponse(request);
        }
    }

    #endregion

    #region UPDATE USERNAME

    // Legacy SettingsUI prefab callbacks open the shared profile instead of its removed inline editor.
    public void UpdateNickname() => OpenProfile();

    public AvatarProfileResult UpdateNickname(string newName)
    {
        if (_profileContext == null) return AvatarProfileResult.NotReady;
        AvatarProfileResult result = _profileContext.TrySetUserName(newName);
        if (result == AvatarProfileResult.Success)
        {
            _nameNeedsSync = true;
            _nameAttempts = 0;
            _nextNameAttempt = 0f;
            _nextProfileAttempt = 0f;
        }
        return result;
    }

    public void ShowEditName() => OpenProfile();

    private IEnumerator UpdateUserNameRequest(string deviceID, string newName)
    {
        WWWForm form = new WWWForm();
        form.AddField("device_id", deviceID);
        form.AddField("name", newName);

        using (UnityWebRequest request = UnityWebRequest.Post(ApiUrl + "update_name.php", form))
        {
            _activeProfileRequest = request;
            request.timeout = RequestTimeout;
            yield return request.SendWebRequest();
            _activeProfileRequest = null;
            _nameRequestSucceeded = request.result == UnityWebRequest.Result.Success &&
                AvatarApiResponse.TryParse(request.downloadHandler.text, out var reply) && reply.success;
            if (_nameRequestSucceeded && CurrentName == newName) _nameNeedsSync = false;
        }
    }

    #endregion

    #region UPDATE TOTAL SCORE

    private void UpdateLeaderboardData()
    {
        if (!IsInternetAvailable())
        {
            Debug.LogWarning("No internet connection!");
            return;
        }

        if (_profileContext == null || !_profileContext.IsProfileReady) return;
        totalScore = _profileContext.TotalScore;
        StartCoroutine(UpdateLeaderboard());
    }

    private IEnumerator UpdateLeaderboard()
    {
        WWWForm form = new WWWForm();
        form.AddField("device_id", deviceID);
        form.AddField("total_score", totalScore.ToString(System.Globalization.CultureInfo.InvariantCulture));

        using (UnityWebRequest request = UnityWebRequest.Post(ApiUrl + "update_score.php", form))
        {
            request.timeout = RequestTimeout;
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.ConnectionError || request.result == UnityWebRequest.Result.ProtocolError)
            {
                Debug.LogError("Error updating score: " + request.error);
            }
            else
            {
                Debug.Log("Score updated successfully");
            }
        }
    }

    #endregion


}
