using System;
using System.IO;
using Lean.Localization;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class AvatarProfileInstaller
{
    public const string CatalogPath = "Assets/_Data/Leaderboard/AvatarCatalog.asset";
    public const string PanelPath = "Assets/_Prefabs/Leaderboard/UserProfilePanel.prefab";
    public const string ItemPath = "Assets/_Prefabs/Leaderboard/AvatarItem.prefab";
    public static readonly string[] Scenes = { "PlanetMeta", "PlanetLevel1", "PlanetLevel3", "PlanetLevel4", "PlanetLevel5" };

    [MenuItem("Tools/Planet Builder/Avatars/Render Profile Preview")]
    public static void RenderPreview()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before previewing.");
        Scene original = SceneManager.GetActiveScene();
        Scene preview = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(preview);
        RenderTexture texture = RenderTexture.GetTemporary(1080, 1920, 24);
        RenderTexture previous = RenderTexture.active;
        Texture2D output = null;
        try
        {
            var contextObject = new GameObject("PreviewContext"); contextObject.SetActive(false);
            var context = contextObject.AddComponent<GameManager>();
            Set(context, "_avatarCatalog", AssetDatabase.LoadAssetAtPath<AvatarCatalog>(CatalogPath));
            var data = new GeneralGameData { UserName = LeanLocalization.GetTranslationText("profile_player", string.Empty) };
            var snapshot = JsonUtility.FromJson<GeneralGameDataSave>(data.GetSaveData());
            AvatarProfileChanges.Migrate(ref snapshot, null); data.SetData(JsonUtility.ToJson(snapshot));
            typeof(GameManager).GetField("_generalGameData", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(context, data);
            var manager = contextObject.AddComponent<UserManager>(); Set(manager, "_profileContext", context);
            var panel = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath), preview))
                .GetComponent<UserProfilePanel>();
            panel.Open(manager);
            typeof(UserProfilePanel).GetMethod("Bind", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(panel, null);
            foreach (Transform child in panel.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 31;
            var cameraObject = new GameObject("PreviewCamera");
            var camera = cameraObject.AddComponent<Camera>(); camera.cullingMask = 1 << 31;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.02f, .03f, .09f);
            camera.targetTexture = texture; camera.nearClipPlane = .1f;
            var canvas = panel.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera; canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            foreach (var text in panel.GetComponentsInChildren<TMP_Text>(true)) text.ForceMeshUpdate(true);
            camera.Render(); RenderTexture.active = texture;
            output = new Texture2D(1080, 1920, TextureFormat.RGB24, false);
            output.ReadPixels(new Rect(0, 0, 1080, 1920), 0, 0); output.Apply();
            File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "clicker-avatar-profile-preview.png"), output.EncodeToPNG());
            Debug.Log("[Avatars] Profile preview rendered to " + Path.Combine(Path.GetTempPath(), "clicker-avatar-profile-preview.png"));
        }
        finally
        {
            RenderTexture.active = previous;
            if (output != null) Object.DestroyImmediate(output);
            RenderTexture.ReleaseTemporary(texture);
            SceneManager.SetActiveScene(original); EditorSceneManager.CloseScene(preview, true);
        }
    }

    private static void Set(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        var property = serialized.FindProperty(field);
        if (property == null) throw new InvalidOperationException(target.GetType().Name + "." + field + " missing.");
        property.objectReferenceValue = value; serialized.ApplyModifiedPropertiesWithoutUndo();
        if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    }
}
