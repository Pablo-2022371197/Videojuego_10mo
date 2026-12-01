using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fin de demo: duendes del camino y jefe derrotados → «Continuará…» / «Fin de la demo».
/// </summary>
[DisallowMultipleComponent]
public sealed class DemoCompleteView : MonoBehaviour
{
    static readonly Color Gold = new Color(0.96f, 0.82f, 0.45f, 1f);
    static readonly Color Parchment = new Color(0.9f, 0.82f, 0.68f, 1f);

    static bool _pathEnemiesCleared;
    static bool _bossDefeated;
    static bool _presented;

    /// <summary>True mientras el mensaje de fin de demo está visible.</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>Reinicia el progreso (nueva partida en Volcán o revancha).</summary>
    public static void ResetProgress()
    {
        _pathEnemiesCleared = false;
        _bossDefeated = false;
        _presented = false;
        DismissIfOpen();
    }

    /// <summary>Ya no quedan duendes vivos del camino.</summary>
    public static void NotifyPathEnemiesCleared()
    {
        if (_pathEnemiesCleared)
            return;

        _pathEnemiesCleared = true;
        TryPresent();
    }

    /// <summary>El Immortal Demonic fue derrotado.</summary>
    public static void NotifyBossDefeated()
    {
        if (_bossDefeated)
            return;

        _bossDefeated = true;
        TryPresent();
    }

    static void TryPresent()
    {
        if (_presented || !_pathEnemiesCleared || !_bossDefeated)
            return;

        _presented = true;
        Present();
    }

    /// <summary>Muestra el mensaje y pausa el juego.</summary>
    public static void Present()
    {
        if (IsOpen)
            return;

        if (GameOverView.IsOpen)
            return;

        IsOpen = true;
        Time.timeScale = 0f;
        if (PauseMenuView.Instance != null)
            PauseMenuView.Instance.Hide();

        var go = new GameObject("DemoComplete");
        go.AddComponent<DemoCompleteView>().Build();
    }

    /// <summary>Cierra el mensaje si el jugador reinicia la pelea.</summary>
    public static void DismissIfOpen()
    {
        if (!IsOpen)
            return;

        var view = FindFirstObjectByType<DemoCompleteView>();
        if (view != null)
            Destroy(view.gameObject);
    }

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 5500;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var veil = CreateImage(transform, new Color(0.02f, 0f, 0f, 0.55f));
        Stretch(veil.rectTransform);
        veil.raycastTarget = false;

        var font = Resources.Load<Font>("UI/Cinzel");
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var title = CreateText(transform, font, "Continuará...", 80, Gold);
        var titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.pivot = new Vector2(0.5f, 0.5f);
        titleRect.anchoredPosition = new Vector2(0f, 28f);
        titleRect.sizeDelta = new Vector2(1100f, 110f);
        title.alignment = TextAnchor.MiddleCenter;

        var subtitle = CreateText(transform, font, "Fin de la demo", 34, Parchment);
        var subRect = subtitle.rectTransform;
        subRect.anchorMin = new Vector2(0.5f, 0.5f);
        subRect.anchorMax = new Vector2(0.5f, 0.5f);
        subRect.pivot = new Vector2(0.5f, 0.5f);
        subRect.anchoredPosition = new Vector2(0f, -52f);
        subRect.sizeDelta = new Vector2(700f, 56f);
        subtitle.alignment = TextAnchor.MiddleCenter;
    }

    void OnDestroy()
    {
        if (!IsOpen)
            return;

        IsOpen = false;
        if (!GameOverView.IsOpen && Time.timeScale == 0f)
            Time.timeScale = 1f;
    }

    static Text CreateText(Transform parent, Font font, string value, int size, Color color)
    {
        var go = new GameObject(value);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var text = go.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    static Image CreateImage(Transform parent, Color color)
    {
        var go = new GameObject("Image");
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var image = go.AddComponent<Image>();
        image.color = color;
        return image;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}