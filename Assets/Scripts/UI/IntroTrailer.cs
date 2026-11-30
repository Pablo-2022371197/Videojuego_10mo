using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Fade a negro y trailer a pantalla completa antes de cargar el volcán.
/// </summary>
public sealed class IntroTrailer : MonoBehaviour
{
    const float FadeSeconds = 0.8f;

    Image _black;
    RawImage _videoImage;
    Text _skip;
    VideoPlayer _player;
    RenderTexture _rt;
    Action _onFinished;
    bool _playing;
    bool _skipArmed;
    bool _finished;

    public static void PlayThen(Action onFinished)
    {
        var go = new GameObject("IntroTrailer");
        DontDestroyOnLoad(go);
        var intro = go.AddComponent<IntroTrailer>();
        intro._onFinished = onFinished;
        intro.StartCoroutine(intro.Run());
    }

    public static void SkipIfPlaying()
    {
        var intro = FindFirstObjectByType<IntroTrailer>();
        if (intro != null)
            intro.RequestSkip();
    }

    void Update()
    {
        if (_skipArmed && SkipPressed())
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
        var t = 0f;
        while (t < FadeSeconds)
        {
            t += Time.unscaledDeltaTime;
            SetBlack(Mathf.Clamp01(t / FadeSeconds));
            yield return null;
        }

        SetBlack(1f);
        if (!TryStartVideo())
        {
            Finish();
            yield break;
        }

        _skipArmed = true;
        if (_skip != null)
            _skip.enabled = true;

        var started = Time.unscaledTime;
        while (_playing)
        {
            if (SkipPressed())
            {
                StopVideo();
                break;
            }

            if (_player != null && !_player.isPrepared && Time.unscaledTime - started > 4f)
            {
                StopVideo();
                break;
            }

            yield return null;
        }

        yield return null;
        Finish();
    }

    bool TryStartVideo()
    {
        var path = Path.Combine(Application.dataPath, "Video", "TRAILER ANGEL.mp4");
        if (!File.Exists(path))
            return false;

        _rt = new RenderTexture(1920, 1080, 0);
        _rt.Create();
        _videoImage.texture = _rt;
        _videoImage.enabled = true;
        _videoImage.transform.SetSiblingIndex(_black.transform.GetSiblingIndex() + 1);

        _player = gameObject.AddComponent<VideoPlayer>();
        _player.playOnAwake = false;
        _player.renderMode = VideoRenderMode.RenderTexture;
        _player.targetTexture = _rt;
        _player.source = VideoSource.Url;
        _player.url = new Uri(path).AbsoluteUri;
        _player.audioOutputMode = VideoAudioOutputMode.Direct;
        _player.isLooping = false;
        _player.skipOnDrop = true;
        _player.loopPointReached += _ => _playing = false;
        _player.errorReceived += (_, __) => _playing = false;
        _playing = true;
        _player.Prepare();
        _player.Play();
        return true;
    }

    void StopVideo()
    {
        _playing = false;
        if (_player != null)
            _player.Stop();
    }

    bool SkipPressed()
    {
        if (!_skipArmed)
            return false;

        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            return true;

        var keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
            return true;

        var pad = Gamepad.current;
        return pad != null && pad.buttonSouth.wasPressedThisFrame;
    }

    void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        _playing = false;
        _skipArmed = false;

        if (_rt != null)
        {
            _rt.Release();
            Destroy(_rt);
        }

        var cb = _onFinished;
        Destroy(gameObject);
        cb?.Invoke();
    }

    void BuildCanvas()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 8500;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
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
        _skip.text = "Clic / A para saltar";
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
        var rect = raw.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
        var fitter = go.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 16f / 9f;
        return raw;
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
