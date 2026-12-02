using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MenuForestBreezeSetup
{
    const string MenuPath = "Assets/Scenes/MAIN MENU.unity";

    [InitializeOnLoadMethod]
    static void AfterCompile()
    {
        EditorApplication.delayCall += () =>
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!EditorApplication.isPlayingOrWillChangePlaymode && scene.path == MenuPath)
                Connect(scene, false);
        };
    }

    [MenuItem("Tools/Gatekeeper/Tampilkan Menu Forest Breeze")]
    static void ShowComponent()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != MenuPath || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.Log("Buka scene MAIN MENU di Edit Mode untuk mengatur angin.");
            return;
        }
        Connect(scene, true);
    }

    static void Connect(Scene scene, bool select)
    {
        var trees = new List<Transform>();
        Transform character = null;
        Camera camera = null;
        MainMenuController menu = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.TryGetComponent<MainMenuController>(out var ui)) menu = ui;
            if (root.TryGetComponent<Camera>(out var cam) && root.CompareTag("MainCamera")) camera = cam;
            if (root.GetComponent<MenuCharacterIdle>() != null || root.name.StartsWith("Meshy_AI_chibi_"))
                character = root.transform;
            switch (root.name)
            {
                case "pine 2": case "pine 3": case "pine 3 (1)":
                case "pohon 2": case "pohon 3": case "sawit 3":
                    trees.Add(root.transform);
                    break;
            }
        }
        if (menu == null) return;
        var breeze = menu.GetComponent<MenuForestBreeze>();
        if (breeze == null) breeze = Undo.AddComponent<MenuForestBreeze>(menu.gameObject);
        var data = new SerializedObject(breeze);
        var array = data.FindProperty("trees");
        if (array.arraySize == 0)
        {
            array.arraySize = trees.Count;
            for (int i = 0; i < trees.Count; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = trees[i];
        }
        SetIfEmpty(data.FindProperty("character"), character);
        SetIfEmpty(data.FindProperty("menuCamera"), camera);
        SetIfEmpty(data.FindProperty("leafMaterial"), AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Materials/PestDefense/TreeFoliage_tree_birch.mat"));
        if (data.ApplyModifiedProperties()) EditorSceneManager.MarkSceneDirty(scene);
        if (select)
        {
            Selection.activeGameObject = menu.gameObject;
            UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(breeze, true);
            EditorGUIUtility.PingObject(menu.gameObject);
        }
    }

    static void SetIfEmpty(SerializedProperty property, Object value)
    {
        if (property.objectReferenceValue == null && value != null)
            property.objectReferenceValue = value;
    }
}
