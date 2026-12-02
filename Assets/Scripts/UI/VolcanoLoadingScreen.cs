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
    Text _tipTitle;
    Text _tipBody;
    LoadingTips _tips;
    bool _silenceGameplay;
    float _listenerVolume = -1f;

    /// <summary>True desde Jugar hasta que el trailer y el calentado de la cámara terminan.</summary>
    public static bool IsCovering { get; private set; }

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
        screen._tipTitle = title;
        screen._tipBody = body;
        screen._tips = tips;
        screen.SetProgress(0f);
        return screen;
    }

    void Start()
    {
        StartCoroutine(RotateTips());
    }

    public void Begin(string sceneName)
    {
        ThirdPersonFollowCamera.HoldLook = false;
        var trailer = FindFirstObjectByType<IntroTrailer>();
        if (trailer != null)
            Destroy(trailer.gameObject);
        StartCoroutine(LoadAndDismiss(sceneName));
    }

    /// <summary>
    /// Primero la barra y el volcán. Negro para asentar. Luego el trailer.
    /// Al saltar o terminar, el negro tapa el tirón del primer fotograma.
    /// </summary>
    public void BeginWithTrailer(string sceneName)
    {
        IsCovering = true;
        ThirdPersonFollowCamera.HoldLook = true;
        _silenceGameplay = true;
        StartCoroutine(LoadThenTrailer(sceneName));
    }

    System.Collections.IEnumerator LoadAndDismiss(string sceneName)
    {
        yield return LoadUntilReady(sceneName);
        Destroy(gameObject);
    }

    System.Collections.IEnumerator LoadThenTrailer(string sceneName)
    {
        var videoDone = false;
        var warmDone = false;
        var intro = IntroTrailer.Begin(() => videoDone = true);

        yield return LoadUntilReady(sceneName);

        var pause = GamePause.EnsureInScene();
        if (pause != null)
            pause.UseMenuInput();

        if (intro != null)
        {
            intro.BeginPrepare();
            intro.ShowBlack();
        }
        var canvas = GetComponent<Canvas>();
        if (canvas != null)
            canvas.enabled = false;

        StartCoroutine(WarmSpawnView(() => warmDone = true));

        const float blackSeconds = 3f;
        var black = 0f;
        while (black < blackSeconds || !warmDone)
        {
            black += Time.unscaledDeltaTime;
            yield return null;
        }

        if (intro != null && !intro.Finished)
            yield return intro.PlayAndShow();

        if (canvas != null && !videoDone)
            canvas.enabled = false;

        while (!videoDone)
            yield return null;

        while (!warmDone)
            yield return null;

        yield return SettleAfterVideo();

        var gameplayCam = FindFirstObjectByType<ThirdPersonFollowCamera>();
        if (gameplayCam != null)
            gameplayCam.SnapBehindTarget();
        var risen = FindFirstObjectByType<PlayerDeath>();
        if (risen != null)
            risen.PlayRiseFromKnees();
        if (intro != null)
            intro.Dismiss();
        ThirdPersonFollowCamera.HoldLook = false;
        if (GamePause.Instance != null)
            GamePause.Instance.RestoreGameplayInput();
        RestoreGameplayAudio();
        IsCovering = false;
        Destroy(gameObject);
    }

    /// <summary>
    /// El mundo ya volvió a dibujar detrás del negro: deja pasar el hitch
    /// de sombras y SSAO antes de mostrar el juego.
    /// </summary>
    System.Collections.IEnumerator SettleAfterVideo()
    {
        for (var i = 0; i < 12; i++)
            yield return new WaitForEndOfFrame();

        var hold = 0f;
        while (hold < 0.4f)
        {
            hold += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    System.Collections.IEnumerator LoadUntilReady(string sceneName)
    {
        Time.timeScale = 1f;
        yield return ReleaseSameScene(sceneName);

        var op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        if (op == null)
        {
            if (_silenceGameplay)
                SilenceGameplayAudio();
            SceneManager.LoadScene(sceneName);
            yield break;
        }

        op.allowSceneActivation = false;
        var shown = 0f;
        while (op.progress < 0.9f)
        {
            var cap = Mathf.Clamp01(op.progress / 0.9f) * 0.85f;
            shown = Mathf.MoveTowards(shown, Mathf.Max(shown, cap), 0.45f * Time.unscaledDeltaTime);
            SetProgress(shown);
            yield return null;
        }

        while (shown < 0.85f)
        {
            shown = Mathf.MoveTowards(shown, 0.85f, 0.55f * Time.unscaledDeltaTime);
            SetProgress(shown);
            yield return null;
        }

        if (_silenceGameplay)
            SilenceGameplayAudio();
        op.allowSceneActivation = true;
        while (!op.isDone)
        {
            shown = Mathf.MoveTowards(shown, 0.95f, 0.35f * Time.unscaledDeltaTime);
            SetProgress(shown);
            yield return null;
        }

        for (var i = 0; i < 8; i++)
            yield return new WaitForEndOfFrame();

        while (shown < 1f)
        {
            shown = Mathf.MoveTowards(shown, 1f, 0.8f * Time.unscaledDeltaTime);
            SetProgress(shown);
            yield return null;
        }
    }

    /// <summary>
    /// Si el volcán ya está abierto, lo suelta y libera la memoria de la tarjeta
    /// antes de cargar otra copia. Sin esto, «Jugar de nuevo» revienta la GPU.
    /// </summary>
    System.Collections.IEnumerator ReleaseSameScene(string sceneName)
    {
        var current = SceneManager.GetActiveScene();
        if (!current.IsValid() || current.name != sceneName)
            yield break;

        var cams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (var i = 0; i < cams.Length; i++)
        {
            if (cams[i] != null && cams[i].gameObject.scene == current)
                cams[i].enabled = false;
        }

        var hold = SceneManager.CreateScene("ReloadHold");
        SceneManager.SetActiveScene(hold);
        yield return null;

        var unload = SceneManager.UnloadSceneAsync(current);
        if (unload != null)
        {
            while (!unload.isDone)
                yield return null;
        }

        var flush = Resources.UnloadUnusedAssets();
        if (flush != null)
        {
            while (!flush.isDone)
                yield return null;
        }
    }

    /// <summary>
    /// Deja la cámara quieta detrás del ángel mientras el negro tapa la pantalla.
    /// </summary>
    System.Collections.IEnumerator WarmSpawnView(System.Action done)
    {
        ThirdPersonFollowCamera cam = null;
        for (var i = 0; i < 45 && cam == null; i++)
        {
            cam = FindFirstObjectByType<ThirdPersonFollowCamera>();
            yield return null;
        }

        if (cam != null)
            cam.SnapBehindTarget();

        done?.Invoke();
    }

    System.Collections.IEnumerator RotateTips()
    {
        var elapsed = 0f;
        while (true)
        {
            var canvas = GetComponent<Canvas>();
            if (canvas != null && canvas.enabled)
            {
                elapsed += Time.unscaledDeltaTime;
                if (elapsed >= 5f)
                {
                    elapsed = 0f;
                    ShowNextTip();
                }
            }

            yield return null;
        }
    }

    void ShowNextTip()
    {
        if (_tips == null || !_tips.TryPick(out var entry))
            return;
        if (_tipTitle != null)
            _tipTitle.text = entry.title;
        if (_tipBody != null)
            _tipBody.text = entry.body;
    }

    void SilenceGameplayAudio()
    {
        if (_listenerVolume >= 0f)
            return;
        _listenerVolume = AudioListener.volume;
        AudioListener.volume = 0f;
    }

    void RestoreGameplayAudio()
    {
        if (_listenerVolume < 0f)
            return;
        AudioListener.volume = _listenerVolume;
        _listenerVolume = -1f;
    }

    void OnDestroy()
    {
        RestoreGameplayAudio();
        if (!IsCovering)
            return;
        IsCovering = false;
        ThirdPersonFollowCamera.HoldLook = false;
        if (GamePause.Instance != null)
            GamePause.Instance.RestoreGameplayInput();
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
