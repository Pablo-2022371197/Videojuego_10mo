using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Imagen del volcán, tip cultural o de combate, y barra 0–100.
/// </summary>
public sealed class VolcanoLoadingScreen : MonoBehaviour
{
    const string ArtResource = "UI/VolcanoLoading";

    Image _fill;
    Text _percent;

    public static VolcanoLoadingScreen Create()
    {
        var canvasGo = new GameObject("VolcanoLoading");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 8000;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var artGo = new GameObject("Art");
        artGo.transform.SetParent(canvasGo.transform, false);
        var art = artGo.AddComponent<RawImage>();
        art.texture = Resources.Load<Texture2D>(ArtResource);
        art.color = art.texture != null ? Color.white : new Color(0.12f, 0.03f, 0.02f, 1f);
        art.raycastTarget = true;
        Stretch(art.rectTransform);

        var shadeGo = new GameObject("Shade");
        shadeGo.transform.SetParent(canvasGo.transform, false);
        var shade = shadeGo.AddComponent<Image>();
        shade.color = new Color(0f, 0f, 0f, 0.62f);
        shade.raycastTarget = false;
        var shadeRect = shade.rectTransform;
        shadeRect.anchorMin = new Vector2(0f, 0f);
        shadeRect.anchorMax = new Vector2(1f, 0f);
        shadeRect.pivot = new Vector2(0.5f, 0f);
        shadeRect.anchoredPosition = Vector2.zero;
        shadeRect.sizeDelta = new Vector2(0f, 300f);

        var font = Resources.Load<Font>("UI/Cinzel");
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var parchment = new Color(0.96f, 0.9f, 0.78f, 1f);
        var gold = new Color(0.96f, 0.82f, 0.45f, 1f);

        var title = CreateLabel(canvasGo.transform, font, "", 28, gold, TextAnchor.LowerCenter);
        var titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0.08f, 0f);
        titleRect.anchorMax = new Vector2(0.92f, 0f);
        titleRect.pivot = new Vector2(0.5f, 0f);
        titleRect.anchoredPosition = new Vector2(0f, 210f);
        titleRect.sizeDelta = new Vector2(0f, 40f);

        var body = CreateLabel(canvasGo.transform, font, "", 18, parchment, TextAnchor.UpperCenter);
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.verticalOverflow = VerticalWrapMode.Overflow;
        var bodyRect = body.rectTransform;
        bodyRect.anchorMin = new Vector2(0.1f, 0f);
        bodyRect.anchorMax = new Vector2(0.9f, 0f);
        bodyRect.pivot = new Vector2(0.5f, 1f);
        bodyRect.anchoredPosition = new Vector2(0f, 200f);
        bodyRect.sizeDelta = new Vector2(0f, 110f);

        var tips = LoadingTips.LoadDefault();
        if (tips != null && tips.TryPick(out var entry))
        {
            title.text = entry.title;
            body.text = entry.body;
        }

        var percent = CreateLabel(canvasGo.transform, font, "0%", 28, gold, TextAnchor.MiddleCenter);
        var percentRect = percent.rectTransform;
        percentRect.anchorMin = new Vector2(0.5f, 0f);
        percentRect.anchorMax = new Vector2(0.5f, 0f);
        percentRect.pivot = new Vector2(0.5f, 0f);
        percentRect.anchoredPosition = new Vector2(0f, 78f);
        percentRect.sizeDelta = new Vector2(240f, 40f);

        var trackGo = new GameObject("Track");
        trackGo.transform.SetParent(canvasGo.transform, false);
        var track = trackGo.AddComponent<Image>();
        track.color = new Color(0.05f, 0.02f, 0.02f, 0.92f);
        track.raycastTarget = false;
        var trackRect = track.rectTransform;
        trackRect.anchorMin = new Vector2(0f, 0f);
        trackRect.anchorMax = new Vector2(1f, 0f);
        trackRect.pivot = new Vector2(0.5f, 0f);
        trackRect.anchoredPosition = new Vector2(0f, 36f);
        trackRect.sizeDelta = new Vector2(-96f, 22f);

        var fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(trackGo.transform, false);
        var fill = fillGo.AddComponent<Image>();
        fill.color = new Color(0.95f, 0.55f, 0.16f, 1f);
        fill.raycastTarget = false;
        var fillRect = fill.rectTransform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;

        var screen = canvasGo.AddComponent<VolcanoLoadingScreen>();
        screen._fill = fill;
        screen._percent = percent;
        screen.SetProgress(0f);
        return screen;
    }

    public void Begin(string sceneName)
    {
        StartCoroutine(LoadRoutine(sceneName));
    }

    System.Collections.IEnumerator LoadRoutine(string sceneName)
    {
        Time.timeScale = 1f;
        var op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        if (op == null)
        {
            SceneManager.LoadScene(sceneName);
            Destroy(gameObject);
            yield break;
        }

        op.allowSceneActivation = true;
        var shown = 0f;
        while (!op.isDone)
        {
            var cap = Mathf.Clamp01(op.progress / 0.9f) * 0.9f;
            shown = Mathf.MoveTowards(shown, Mathf.Max(shown, cap), 0.6f * Time.unscaledDeltaTime);
            SetProgress(shown);
            yield return null;
        }

        for (var i = 0; i < 5; i++)
            yield return new WaitForEndOfFrame();

        while (shown < 1f)
        {
            shown = Mathf.MoveTowards(shown, 1f, 0.5f * Time.unscaledDeltaTime);
            SetProgress(shown);
            yield return null;
        }

        Destroy(gameObject);
    }

    void SetProgress(float value)
    {
        var t = Mathf.Clamp01(value);
        if (_fill != null)
            _fill.rectTransform.anchorMax = new Vector2(t, 1f);
        if (_percent != null)
            _percent.text = Mathf.RoundToInt(t * 100f) + "%";
    }

    static Text CreateLabel(Transform parent, Font font, string value, int size, Color color, TextAnchor align)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.alignment = align;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
