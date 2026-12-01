using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Pantalla al morir: jugar de nuevo reinicia la pelea en el mismo mapa. Menú vuelve al título.
/// </summary>
[DisallowMultipleComponent]
public sealed class GameOverView : MonoBehaviour
{
    const string MenuSceneName = "MainMenu";
    const float DeathBeatSeconds = 1.35f;

    static readonly Color Gold = new Color(0.96f, 0.82f, 0.45f, 1f);
    static readonly Color Ink = new Color(0.9f, 0.82f, 0.68f, 1f);

    /// <summary>True mientras el game over está en pantalla.</summary>
    public static bool IsOpen { get; private set; }

    bool _busy;

    /// <summary>
    /// Espera a que se vea la muerte y entonces congela el juego con esta pantalla.
    /// </summary>
    public static void Present()
    {
        if (IsOpen)
            return;

        IsOpen = true;
        var go = new GameObject("GameOver");
        go.AddComponent<GameOverView>().Begin();
    }

    void Begin()
    {
        StartCoroutine(ShowAfterDeath());
    }

    IEnumerator ShowAfterDeath()
    {
        if (GamePause.IsPaused)
            GamePause.Instance?.Resume();

        yield return new WaitForSecondsRealtime(DeathBeatSeconds);

        Time.timeScale = 0f;
        if (PauseMenuView.Instance != null)
            PauseMenuView.Instance.Hide();

        var pause = GamePause.EnsureInScene();
        if (pause != null)
            pause.UseMenuInput();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Build();
    }

    void Build()
    {
        var module = FindFirstObjectByType<InputSystemUIInputModule>();
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var eventGo = new GameObject("EventSystem");
            eventGo.AddComponent<EventSystem>();
            module = eventGo.AddComponent<InputSystemUIInputModule>();
        }

        if (module != null && module.actionsAsset == null)
            module.actionsAsset = UnityEngine.InputSystem.InputSystem.actions;

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 6000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        var artGo = new GameObject("Art");
        artGo.transform.SetParent(transform, false);
        var art = artGo.AddComponent<RawImage>();
        art.texture = Resources.Load<Texture2D>("UI/VolcanoLoading");
        art.color = new Color(0.45f, 0.28f, 0.28f, 1f);
        art.raycastTarget = true;
        Stretch(art.rectTransform);

        var veil = CreateImage(transform, new Color(0.03f, 0f, 0f, 0.72f));
        Stretch(veil.rectTransform);
        veil.raycastTarget = false;

        var font = Resources.Load<Font>("UI/Cinzel");
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var title = CreateText(transform, font, "HAS CAÍDO", 78, Gold);
        var titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.pivot = new Vector2(0.5f, 0.5f);
        titleRect.anchoredPosition = new Vector2(0f, 120f);
        titleRect.sizeDelta = new Vector2(900f, 100f);
        title.alignment = TextAnchor.MiddleCenter;

        var rule = CreateImage(transform, Gold);
        var ruleRect = rule.rectTransform;
        ruleRect.anchorMin = new Vector2(0.5f, 0.5f);
        ruleRect.anchorMax = new Vector2(0.5f, 0.5f);
        ruleRect.pivot = new Vector2(0.5f, 0.5f);
        ruleRect.anchoredPosition = new Vector2(0f, 58f);
        ruleRect.sizeDelta = new Vector2(280f, 3f);
        rule.raycastTarget = false;

        var retry = CreateChoice(transform, font, "JUGAR DE NUEVO", new Vector2(0f, -20f), Replay);
        var menu = CreateChoice(transform, font, "MENÚ", new Vector2(0f, -110f), GoToMenu);
        Link(retry, menu);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(retry.gameObject);
    }

    void Replay()
    {
        if (_busy)
            return;

        _busy = true;
        IsOpen = false;
        Time.timeScale = 1f;
        if (GamePause.Instance != null)
            GamePause.Instance.RestoreGameplayInput();

        var bosses = FindObjectsByType<BossAttack>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < bosses.Length; i++)
        {
            if (bosses[i] != null)
                bosses[i].RecoverForRematch();
        }

        if (DuendePool.Instance != null)
            DuendePool.Instance.RestoreAfterRematch();

        var player = FindFirstObjectByType<PlayerDeath>();
        var playerHealth = player != null ? player.GetComponent<Health>() : null;
        var healths = FindObjectsByType<Health>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < healths.Length; i++)
        {
            var other = healths[i];
            if (other == null || other == playerHealth || !other.IsAlive)
                continue;
            if (other.Current < other.MaxHealth)
                other.SetCurrent(other.MaxHealth);
        }

        if (player != null)
        {
            player.ReviveAtSpawn();
            var bar = FindFirstObjectByType<PlayerHealthBarView>();
            if (bar != null)
                bar.SnapDisplayed();
        }

        VolcanPlayerSpawn.EnsureHealBreadcrumb();
        HurtMusic.ResumeAfterRematch();

        Destroy(gameObject);
    }

    void GoToMenu()
    {
        if (_busy)
            return;

        _busy = true;
        IsOpen = false;
        HurtMusic.StopIfPlaying();
        if (GamePause.Instance != null)
        {
            GamePause.Instance.ReturnToMainMenu();
            Destroy(gameObject);
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(MenuSceneName, LoadSceneMode.Single);
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (IsOpen)
            IsOpen = false;
    }

    static MainMenuButton CreateChoice(Transform parent, Font font, string label, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        var go = new GameObject(label);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(520f, 72f);

        var hit = go.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        var button = go.AddComponent<MainMenuButton>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;
        button.Label = CreateText(go.transform, font, label, 34, Ink);
        Stretch(button.Label.rectTransform);
        button.Label.alignment = TextAnchor.MiddleCenter;

        button.Mark = CreateImage(go.transform, Gold);
        var markRect = button.Mark.rectTransform;
        markRect.anchorMin = new Vector2(0f, 0.5f);
        markRect.anchorMax = new Vector2(0f, 0.5f);
        markRect.pivot = new Vector2(0f, 0.5f);
        markRect.anchoredPosition = new Vector2(36f, 0f);
        markRect.sizeDelta = new Vector2(18f, 8f);
        button.Mark.color = new Color(Gold.r, Gold.g, Gold.b, 0f);

        button.onClick.AddListener(action);
        return button;
    }

    static void Link(MainMenuButton first, MainMenuButton second)
    {
        var down = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnDown = second,
            selectOnUp = second
        };
        var up = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = first,
            selectOnDown = first
        };
        first.navigation = down;
        second.navigation = up;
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
