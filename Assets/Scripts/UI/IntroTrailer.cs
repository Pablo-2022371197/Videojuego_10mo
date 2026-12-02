using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Trailer en el viewport del juego (resolución elegida). Letterbox 16:9 solo si la ventana no es 16:9.
/// </summary>
public sealed class IntroTrailer : MonoBehaviour
{
    const float HoldSeconds = 0.8f;
    const float SixteenByNineTolerance = 0.04f;

    Canvas _canvas;
    Image _black;
    RawImage _videoImage;
    AspectRatioFitter _videoAspect;
    Text _skip;
    VideoPlayer _player;
    AudioSource _audio;
    RenderTexture _rt;
    Action _onFinished;
    bool _playing;
    bool _skipArmed;
    bool _shown;
    bool _finished;
    bool _prepareRequested;
    float _hold;
    float _timeScaleBeforePlay = 1f;
    readonly System.Collections.Generic.List<Camera> _pausedCameras = new System.Collections.Generic.List<Camera>(8);

    public bool Finished => _finished;

    public static IntroTrailer Begin(Action onFinished)
    {
        var go = new GameObject("IntroTrailer");
        DontDestroyOnLoad(go);
        var intro = go.AddComponent<IntroTrailer>();
        intro._onFinished = onFinished;
        intro.StartCoroutine(intro.Run());
        return intro;
    }

    public static void SkipIfPlaying()
    {
        var intro = FindFirstObjectByType<IntroTrailer>();
        if (intro != null)
            intro.RequestSkip();
    }

    void Update()
    {
        if (!_skipArmed || _skip == null)
            return;

        if (!IsHoldingSkip())
        {
            _hold = 0f;
            _skip.color = new Color(0.96f, 0.9f, 0.78f, 0.55f);
            return;
        }

        _hold += Time.unscaledDeltaTime;
        var u = Mathf.Clamp01(_hold / HoldSeconds);
        _skip.color = Color.Lerp(new Color(0.96f, 0.9f, 0.78f, 0.55f), new Color(1f, 0.95f, 0.82f, 1f), u);
        if (_hold >= HoldSeconds)
            RequestSkip();
    }

    void RequestSkip()
    {
        StopVideo();
        Finish();
    }

    System.Collections.IEnumerator Run()
    {
        BuildCanvas();
        _canvas.enabled = false;
        while (!_prepareRequested && !_finished)
            yield return null;
        if (_finished)
            yield break;
        if (!TryPrepare())
        {
            Finish();
            yield break;
        }

        while (!_shown && !_finished)
            yield return null;

        while (_playing && !_finished)
            yield return null;

        yield return null;
        Finish();
    }

    /// <summary>
    /// Reproduce tapado por la carga hasta que el primer tramo ya está decodificado.
    /// </summary>
    public System.Collections.IEnumerator PlayAndShow()
    {
        if (_finished || _player == null)
            yield break;

        var started = Time.unscaledTime;
        while (!_player.isPrepared)
        {
            if (_finished || Time.unscaledTime - started > 8f)
            {
                Finish();
                yield break;
            }

            yield return null;
        }

        PauseWorldForVideo();
        _playing = true;
        _player.Play();
        if (_audio != null)
            _audio.volume = 1f;

        var preroll = 0f;
        while (_playing)
        {
            preroll += Time.unscaledDeltaTime;
            if (_player.frame >= 1 && preroll >= 0.3f)
                break;
            if (preroll >= 1.2f)
                break;
            yield return null;
        }

        if (!_playing || _finished)
        {
            Finish();
            yield break;
        }

        Show();
    }

    bool TryPrepare()
    {
        if (!TryResolveTrailerPath(out var path))
            return false;

        var viewport = GetViewportSize();
        _rt = new RenderTexture(viewport.x, viewport.y, 0);
        _rt.Create();
        _videoImage.texture = _rt;
        ApplyVideoLayout(viewport);

        _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.spatialBlend = 0f;
        _audio.volume = 0f;
        _audio.ignoreListenerVolume = true;
        _audio.ignoreListenerPause = true;

        _player = gameObject.AddComponent<VideoPlayer>();
        _player.playOnAwake = false;
        _player.waitForFirstFrame = true;
        _player.renderMode = VideoRenderMode.RenderTexture;
        _player.targetTexture = _rt;
        _player.source = VideoSource.Url;
        _player.url = new Uri(path).AbsoluteUri;
        _player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        _player.controlledAudioTrackCount = 1;
        _player.EnableAudioTrack(0, true);
        _player.SetTargetAudioSource(0, _audio);
        _player.isLooping = false;
        _player.skipOnDrop = true;
        _player.playbackSpeed = 1f;
        _player.timeUpdateMode = VideoTimeUpdateMode.DSPTime;
        _player.loopPointReached += _ => _playing = false;
        _player.errorReceived += (_, __) => _playing = false;
        _player.Prepare();
        return true;
    }

    static bool TryResolveTrailerPath(out string path)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // En el navegador StreamingAssets es una URL; File.Exists no aplica.
        path = Application.streamingAssetsPath + "/Video/TRAILER%20ANGEL.mp4";
        return !string.IsNullOrEmpty(Application.streamingAssetsPath);
#else
        path = Path.Combine(Application.streamingAssetsPath, "Video", "TRAILER ANGEL.mp4");
        if (File.Exists(path))
            return true;

        path = Path.Combine(Application.dataPath, "Video", "TRAILER ANGEL.mp4");
        return File.Exists(path);
#endif
    }

    /// <summary>Empieza a decodificar el video. La carga del mapa ya terminó.</summary>
    public void BeginPrepare()
    {
        _prepareRequested = true;
    }

    /// <summary>Pantalla negra, sin video, para que el volcán termine de asentarse.</summary>
    public void ShowBlack()
    {
        if (_finished)
            return;
        if (_canvas != null)
            _canvas.enabled = true;
        if (_videoImage != null)
            _videoImage.enabled = false;
        SetBlack(1f);
    }

    void Show()
    {
        if (_canvas != null)
            _canvas.enabled = true;
        if (_videoImage != null)
            _videoImage.enabled = true;
        SetBlack(1f);
        _shown = true;
        _skipArmed = true;
        if (_skip != null)
            _skip.enabled = true;
    }

    void StopVideo()
    {
        _playing = false;
        if (_player != null)
            _player.Stop();
    }

    bool IsHoldingSkip()
    {
        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.isPressed)
            return true;

        var keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.isPressed || keyboard.spaceKey.isPressed))
            return true;

        var pad = Gamepad.current;
        return pad != null && pad.buttonSouth.isPressed;
    }

    void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        _playing = false;
        _skipArmed = false;
        if (_player != null)
            _player.Stop();
        CoverBlack();
        ResumeWorldAfterVideo();
        _onFinished?.Invoke();
    }

    /// <summary>
    /// Quita el negro cuando el primer fotograma de juego ya pasó detrás.
    /// </summary>
    public void Dismiss()
    {
        if (_rt != null)
        {
            _rt.Release();
            Destroy(_rt);
            _rt = null;
        }

        Destroy(gameObject);
    }

    void CoverBlack()
    {
        if (_canvas != null)
            _canvas.enabled = true;
        if (_videoImage != null)
            _videoImage.enabled = false;
        if (_skip != null)
            _skip.enabled = false;
        SetBlack(1f);
    }

    void PauseWorldForVideo()
    {
        _timeScaleBeforePlay = Time.timeScale > 0.01f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        _pausedCameras.Clear();
        var cameras = Camera.allCameras;
        for (var i = 0; i < cameras.Length; i++)
        {
            var camera = cameras[i];
            if (camera == null || !camera.enabled || camera.cameraType != CameraType.Game)
                continue;
            camera.enabled = false;
            _pausedCameras.Add(camera);
        }
    }

    void ResumeWorldAfterVideo()
    {
        for (var i = 0; i < _pausedCameras.Count; i++)
        {
            if (_pausedCameras[i] != null)
                _pausedCameras[i].enabled = true;
        }

        _pausedCameras.Clear();
        if (Time.timeScale < 0.01f)
            Time.timeScale = _timeScaleBeforePlay > 0.01f ? _timeScaleBeforePlay : 1f;
    }

    void BuildCanvas()
    {
        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 8500;
        var viewport = GetViewportSize();
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(viewport.x, viewport.y);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        _black = CreateImage("Black", Color.black);
        SetBlack(0f);
        _videoImage = CreateRaw("Video");
        _videoImage.enabled = false;

        var font = Resources.Load<Font>("UI/Cinzel");
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var skipGo = new GameObject("Skip");
        skipGo.transform.SetParent(transform, false);
        _skip = skipGo.AddComponent<Text>();
        _skip.font = font;
        _skip.fontSize = 18;
        _skip.alignment = TextAnchor.LowerRight;
        _skip.color = new Color(0.96f, 0.9f, 0.78f, 0.55f);
        _skip.text = "Mantén clic / A para saltar";
        _skip.raycastTarget = false;
        _skip.enabled = false;
        var skipRect = _skip.rectTransform;
        skipRect.anchorMin = new Vector2(1f, 0f);
        skipRect.anchorMax = new Vector2(1f, 0f);
        skipRect.pivot = new Vector2(1f, 0f);
        skipRect.anchoredPosition = new Vector2(-48f, 36f);
        skipRect.sizeDelta = new Vector2(420f, 32f);
    }

    RawImage CreateRaw(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var raw = go.AddComponent<RawImage>();
        raw.color = Color.white;
        raw.raycastTarget = false;
        Stretch(raw.rectTransform);
        return raw;
    }

    static Vector2Int GetViewportSize()
    {
        var width = GameSettings.HasSavedDisplay ? GameSettings.SavedWidth : Screen.width;
        var height = GameSettings.HasSavedDisplay ? GameSettings.SavedHeight : Screen.height;
        width = Mathf.Max(640, width);
        height = Mathf.Max(480, height);
        return new Vector2Int(width, height);
    }

    static bool IsApproximatelySixteenByNine(int width, int height)
    {
        if (height <= 0)
            return true;
        var aspect = width / (float)height;
        return Mathf.Abs(aspect - (16f / 9f)) < SixteenByNineTolerance;
    }

    /// <summary>
    /// En 16:9 el video ocupa todo el viewport; en cuadrado u otro ratio, letterbox.
    /// </summary>
    void ApplyVideoLayout(Vector2Int viewport)
    {
        if (_videoImage == null)
            return;

        var scaler = GetComponent<CanvasScaler>();
        if (scaler != null)
            scaler.referenceResolution = new Vector2(viewport.x, viewport.y);

        var rect = _videoImage.rectTransform;
        if (IsApproximatelySixteenByNine(viewport.x, viewport.y))
        {
            if (_videoAspect != null)
            {
                Destroy(_videoAspect);
                _videoAspect = null;
            }

            Stretch(rect);
            return;
        }

        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
        if (_videoAspect == null)
            _videoAspect = _videoImage.gameObject.AddComponent<AspectRatioFitter>();
        _videoAspect.enabled = true;
        _videoAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        _videoAspect.aspectRatio = 16f / 9f;
    }

    Image CreateImage(string name, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = true;
        Stretch(image.rectTransform);
        return image;
    }

    void SetBlack(float alpha)
    {
        if (_black == null)
            return;
        var c = _black.color;
        c.a = alpha;
        _black.color = c;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
