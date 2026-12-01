using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [General] Membuat scene Main Menu sederhana (Mulai Baru / Lanjutkan / Keluar)
/// beserta kamera dan EventSystem, lalu memasukkannya ke Build Settings sebelum
/// scene permainan.
///
/// Jalankan: Tools &gt; Gameplay &gt; Create Main Menu Scene
/// </summary>
public static class MainMenuSetup
{
    const string ScenePath = "Assets/Scenes/MAIN MENU.unity";
    const string GameScenePath = "Assets/Scenes/BaseMechanic.unity";

    [MenuItem("Tools/Gameplay/Create Main Menu Scene", priority = 71)]
    public static void CreateFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene scene;

        if (File.Exists(ScenePath))
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        else
        {
            EnsureFolder("Assets/Scenes");
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        GameObject root = GameObject.Find("MainMenu");
        if (root == null) root = new GameObject("MainMenu");
        if (root.GetComponent<MainMenuUI>() == null) root.AddComponent<MainMenuUI>();

        EnsureCamera();
        EnsureEventSystem();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        SetupBuildScenes();

        Debug.Log("[MainMenuSetup] Scene " + ScenePath + " siap. Build Settings: MainMenu -> BaseMechanic.");
    }

    static void EnsureCamera()
    {
        Camera camera = Camera.main;
        if (camera == null) camera = Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include);
        if (camera != null) return;

        GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);

        Camera created = cameraObject.GetComponent<Camera>();
        created.clearFlags = CameraClearFlags.SolidColor;
        created.backgroundColor = new Color(0.025f, 0.055f, 0.048f, 1f);
        created.orthographic = true;
        created.orthographicSize = 5f;
    }

    static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;

        GameObject eventSystem = new GameObject("EventSystem",
            typeof(EventSystem), typeof(InputSystemUIInputModule));
        InputSystemUIInputModule module = eventSystem.GetComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    static void SetupBuildScenes()
    {
        List<EditorBuildSettingsScene> result = new List<EditorBuildSettingsScene>();

        if (File.Exists(ScenePath)) result.Add(new EditorBuildSettingsScene(ScenePath, true));
        if (File.Exists(GameScenePath)) result.Add(new EditorBuildSettingsScene(GameScenePath, true));

        EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
        for (int i = 0; i < existing.Length; i++)
        {
            EditorBuildSettingsScene scene = existing[i];
            if (scene == null) continue;
            if (scene.path == ScenePath || scene.path == GameScenePath) continue;
            result.Add(scene);
        }

        EditorBuildSettings.scenes = result.ToArray();
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        int lastSlash = path.LastIndexOf('/');
        if (lastSlash < 0) return;

        string parent = path.Substring(0, lastSlash);
        string leaf = path.Substring(lastSlash + 1);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
