using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class RenderingDebugHotkey : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        DebugManager.instance.enableRuntimeUI = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        var host = new GameObject(nameof(RenderingDebugHotkey));
        DontDestroyOnLoad(host);
        host.AddComponent<RenderingDebugHotkey>();
#endif
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    void Update()
    {
        if (Keyboard.current?.f8Key.wasPressedThisFrame == true)
            DebugManager.instance.displayRuntimeUI = !DebugManager.instance.displayRuntimeUI;
    }
#endif
}
