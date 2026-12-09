using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AuthoredUIValidation
{
    [Serializable] class Layout { public List<Entry> entries = new List<Entry>(); }
    [Serializable] class Entry
    {
        public string path;
        public Vector2 min, max, pivot, size, position;
        public Vector3 scale;
    }

    public static void CaptureLayout()
    {
        Canvas.ForceUpdateCanvases();
        var layout = new Layout();
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
        {
            if (rect.GetComponent<Canvas>() != null || rect.drivenByObject != null) continue;
            layout.entries.Add(new Entry { path = Path(rect), min = rect.anchorMin, max = rect.anchorMax,
                pivot = rect.pivot, size = rect.sizeDelta, position = rect.anchoredPosition, scale = rect.localScale });
        }
        SessionState.SetString("GG.UI.Layout", JsonUtility.ToJson(layout));
    }

    public static string CompareLayout()
    {
        Canvas.ForceUpdateCanvases();
        var layout = JsonUtility.FromJson<Layout>(SessionState.GetString("GG.UI.Layout", "{}"));
        var current = SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<RectTransform>(true)).ToDictionary(r => Path(r));
        var changes = new List<string>();
        foreach (var old in layout.entries)
        {
            if (!current.TryGetValue(old.path, out var rect)) { changes.Add("MISSING " + old.path); continue; }
            if ((old.min - rect.anchorMin).sqrMagnitude > .001f || (old.max - rect.anchorMax).sqrMagnitude > .001f ||
                (old.pivot - rect.pivot).sqrMagnitude > .001f || (old.size - rect.sizeDelta).sqrMagnitude > .01f ||
                (old.position - rect.anchoredPosition).sqrMagnitude > .01f || (old.scale - rect.localScale).sqrMagnitude > .001f)
                changes.Add(old.path + " pos " + old.position + " -> " + rect.anchoredPosition +
                    " size " + old.size + " -> " + rect.sizeDelta);
        }
        return "Compared " + layout.entries.Count + " authored RectTransforms; changed=" + changes.Count + "\n" + string.Join("\n", changes);
    }

    public static string AuditScene()
    {
        var errors = new List<string>();
        int tmpCount = 0;
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0) errors.Add("Missing script " + Path(t));
            foreach (var legacy in root.GetComponentsInChildren<UnityEngine.UI.Text>(true)) errors.Add("Legacy Text " + Path(legacy.transform));
            foreach (var legacy in root.GetComponentsInChildren<TextMesh>(true)) errors.Add("Legacy TextMesh " + Path(legacy.transform));
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                tmpCount++;
                if (text.font == null || (!text.font.name.StartsWith("Nunito") && !text.font.name.StartsWith("Lilita")))
                    errors.Add("Wrong font " + Path(text.transform));
            }
            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null) continue;
                if (!(behaviour is EndGamePanelUI || behaviour is PestWarningUI || behaviour is SettingsPanelUI ||
                    behaviour is InventoryUI || behaviour is ShopPanel || behaviour is DecomposerPanel ||
                    behaviour is DayTransitionOverlay || behaviour is TutorialQuestManager ||
                    behaviour is DialogueBoxUI ||
                    behaviour is TreeEditController || behaviour is PestDefenseGame ||
                    behaviour is TreeAttackIndicator)) continue;
                var so = new SerializedObject(behaviour);
                var p = so.GetIterator();
                while (p.NextVisible(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference || p.objectReferenceValue != null) continue;
                    bool check = p.type.Contains("Text") || p.type.Contains("Button") || p.type.Contains("Canvas") || p.type.Contains("CanvasGroup") ||
                        (behaviour is EndGamePanelUI && p.propertyPath.EndsWith("Frame")) ||
                        (behaviour is TreeEditController && p.propertyPath == "actionBarRoot") ||
                        (behaviour is TreeAttackIndicator && p.propertyPath == "screenArrow") ||
                        (behaviour is TutorialQuestManager && (p.propertyPath.Contains("Canvas") || p.propertyPath.Contains("Rect") ||
                         p.propertyPath.Contains("Bg") || p.propertyPath.Contains("Fill") || p.propertyPath.Contains("Image") ||
                         p.propertyPath.Contains("Root") || p.propertyPath.Contains("Group") || p.propertyPath.Contains("Pointer") ||
                         p.propertyPath.Contains("Layout") || p.propertyPath.EndsWith("Sprite")));
                    if (check) errors.Add("Unwired " + behaviour.GetType().Name + "." + p.propertyPath);
                }
            }
        }
        return SceneManager.GetActiveScene().name + ": TMP=" + tmpCount + ", issues=" + errors.Count + "\n" + string.Join("\n", errors);
    }

    static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
}
