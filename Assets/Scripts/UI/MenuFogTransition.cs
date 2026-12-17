using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuFogTransition : MonoBehaviour
{
    static MenuFogTransition active;
    [SerializeField] Image cover;
    [SerializeField] RawImage farMist, nearMist;
    [SerializeField] Texture2D fogTexture;
    float density, drift;
    public static bool IsRunning => active != null;

    public static void EnterGame(bool resume, AudioClip fogSound, float fogVolume,
        System.Action<float> setMenuFogAmount)
    {
        if (IsRunning || (resume && !SaveSystem.HasSave)) return;
        if (!Application.CanStreamedLevelBeLoaded(SaveSystem.SceneName))
        {
            Debug.LogError("Scene gameplay tidak tersedia: " + SaveSystem.SceneName);
            return;
        }

        var prefab = Resources.Load<MenuFogTransition>("UI/MenuFogTransition");
        if (prefab == null) { Debug.LogError("Missing MenuFogTransition prefab."); return; }
        active = Instantiate(prefab);
        DontDestroyOnLoad(active.gameObject);
        if (fogSound != null)
        {
            var source = active.GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.PlayOneShot(fogSound, fogVolume * GameSettings.SfxVolume / 100f);
        }
        active.StartCoroutine(active.Cross(resume, setMenuFogAmount));
    }

    IEnumerator Cross(bool resume, System.Action<float> setMenuFogAmount)
    {
        SetDensity(0f);

        // Cover the menu before loading work can stall the rendering thread.
        yield return Fade(0f, 1f, 0.85f, setMenuFogAmount);
        yield return null;
        AsyncOperation load = SceneManager.LoadSceneAsync(SaveSystem.SceneName);
        if (load != null)
        {
            load.allowSceneActivation = false;
            while (load.progress < 0.9f) yield return null;
            if (resume) SaveSystem.RequestContinue();
            else SaveSystem.RequestNewGame();
            load.allowSceneActivation = true;
            yield return load;
            yield return null;
        }
        yield return Fade(1f, 0f, 0.95f, load == null ? setMenuFogAmount : null);
        Destroy(gameObject);
    }

    IEnumerator Fade(float from, float to, float duration, System.Action<float> setMenuFogAmount)
    {
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float amount = Mathf.SmoothStep(from, to, t / duration);
            SetDensity(amount);
            setMenuFogAmount?.Invoke(amount);
            yield return null;
        }
        SetDensity(to);
        setMenuFogAmount?.Invoke(to);
    }

    void SetDensity(float amount)
    {
        density = amount;
        // The opaque backing hides scene activation even through wispy outer edges.
        cover.color = new Color(0.43f, 0.48f, 0.45f, amount * amount * amount);
        farMist.color = new Color(0.69f, 0.76f, 0.72f, amount * 0.84f);
        nearMist.color = new Color(0.84f, 0.88f, 0.83f, amount * amount * 0.72f);
        PositionMist();
    }

    void Update()
    {
        drift += Time.unscaledDeltaTime;
        PositionMist();
    }

    void PositionMist()
    {
        if (nearMist == null || fogTexture == null) return;
        Vector2 view = ((RectTransform)transform).rect.size;
        float aspect = fogTexture.width / (float)fogTexture.height;
        // Overscan lets both mist layers drift without exposing a texture edge.
        float width = Mathf.Max(view.x, view.y * aspect) * 1.32f;
        Vector2 size = new Vector2(width, width / aspect);
        float flow = Mathf.Sin(drift * 0.42f);
        farMist.rectTransform.sizeDelta = size;
        farMist.rectTransform.anchoredPosition = new Vector2(
            view.x * (-0.09f + 0.065f * density + 0.018f * flow), view.y * 0.045f);

        nearMist.rectTransform.sizeDelta = size * (1.10f + 0.08f * density);
        nearMist.uvRect = new Rect(1, 0, -1, 1);
        nearMist.rectTransform.anchoredPosition = new Vector2(
            view.x * (0.13f - 0.10f * density - 0.025f * flow), -view.y * 0.08f);
    }
    void OnDestroy()
    {
        if (active == this) active = null;

    }
}
