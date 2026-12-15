using UnityEngine;
using PlanetBuilder.Loading;
using PlanetBuilder.Messages.Tutorial;

public class LastSceneLoader : MonoBehaviour
{
    private void Start()
    {
        try
        {
            SaveSystem.RecoverGeneralProgressBeforeStartup();
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
            return;
        }

        int savedSceneId = PlayerPrefs.GetInt("SavedScene", 0);
        int startupSceneId = SaveSystem.HasCompletedMetaPlanetTransition
            ? MetaPlanetTutorialController.GetStartupSceneId(savedSceneId)
            : 0;
        if (startupSceneId == 4 && !SaveSystem.HasPurchasedRobotPartsFactory)
            startupSceneId = 0;
        string sceneName = GetSceneName(startupSceneId);

        if (string.IsNullOrEmpty(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            sceneName = "PlanetMeta";
        }

        if (PlanetLoadingScreen.Instance == null)
        {
            Debug.LogError(
                "[LastSceneLoader] PlanetLoadingScreen is missing.",
                this
            );

            return;
        }

        PlanetLoadingScreen.Instance.LoadBuiltInScene(sceneName);
    }

    public static string GetSceneName(int sceneId)
    {
        switch (sceneId)
        {
            case 0:
                return "PlanetMeta";
            case 1:
                return "PlanetLevel1";
            case 2:
                return "PlanetLevel3";
            case 3:
                return "PlanetLevel4";
            case 4:
                return "PlanetLevel5";
            case 5:
                return "PlanetLevel6";
            default:
                return null;
        }
    }

    public static bool TryGetSceneId(string sceneName, out int sceneId)
    {
        switch (sceneName)
        {
            case "PlanetMeta":
                sceneId = 0;
                return true;

            case "PlanetLevel1":
                sceneId = 1;
                return true;

            case "PlanetLevel3":
                sceneId = 2;
                return true;

            case "PlanetLevel4":
                sceneId = 3;
                return true;

            case "PlanetLevel5":
                sceneId = 4;
                return true;

            case "PlanetLevel6":
                sceneId = 5;
                return true;

            default:
                sceneId = -1;
                return false;
        }
    }
}
