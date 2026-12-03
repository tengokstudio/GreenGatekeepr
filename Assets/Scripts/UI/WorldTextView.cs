using TMPro;
using UnityEngine;

/// <summary>Spawns a fully authored world-space TMP prefab; layout lives in the prefab.</summary>
public static class WorldTextView
{
    public static TextMeshPro Spawn(string prefabName, Transform parent, Vector3 position)
    {
        var prefab = Resources.Load<TextMeshPro>("UI/" + prefabName);
        if (prefab == null) { Debug.LogError("Missing UI prefab: " + prefabName); return null; }
        return Object.Instantiate(prefab, position, Quaternion.identity, parent);
    }
}
