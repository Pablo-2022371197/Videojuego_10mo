using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Viñeta radial de herida: negro con toque rojo desde los bordes. Detrás de las barras.
/// </summary>
public sealed class HurtPresentation : MonoBehaviour
{
    const int TextureSize = 256;
    const float MaxAlpha = 0.9f;
    static readonly Color EdgeColor = new Color(0.18f, 0.01f, 0.03f, 1f);

    static HurtPresentation _instance;

    RawImage _vignette;
    Texture2D _texture;
    float _intensity;

    public static void EnsureFor(Health _)
    {
        if (_instance != null)
            return;

        var existing = GameObject.Find("HurtVignette");
        if (existing != null)
        {
            _instance = existing.GetComponent<HurtPresentation>();
            if (_instance != null)
            {
                _instance.Resolve();
                return;
            }
        }

        var canvas = FindFirstObjectByType<LockOnReticleView>();
        Transform parent;
        if (canvas != null)
            parent = canvas.transform.parent != null ? canvas.transform.parent : canvas.transform;
        else
        {
            var canvasGo = new GameObject("LockOnCanvas");
            var c = canvasGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 0;
            canvasGo.AddComponent<CanvasScaler>();
            parent = canvasGo.transform;
        }

        var root = new GameObject("HurtVignette", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        root.transform.SetAsFirstSibling();
        var rect = root.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        _instance = root.AddComponent<HurtPresentation>();
        _instance.Build();
    }

    public static void SetIntensity(float intensity)
    {
        if (_instance == null)
            EnsureFor(null);
        if (_instance == null)
            return;
        _instance._intensity = Mathf.Clamp01(intensity);
        _instance.Apply();
    }

    void Update()
    {
        HurtMusic.TickFade();
    }

    void OnDestroy()
    {
        if (_vignette != null)
            _vignette.texture = null;
        if (_texture != null)
            Destroy(_texture);
        if (_instance == this)
            _instance = null;
    }

    void Build()
    {
        _texture = CreateRadialTexture();
        _vignette = gameObject.AddComponent<RawImage>();
        _vignette.texture = _texture;
        _vignette.raycastTarget = false;
        Apply();
    }

    void Resolve()
    {
        if (_vignette == null)
            _vignette = GetComponent<RawImage>();
        if (_texture == null)
        {
            _texture = CreateRadialTexture();
            if (_vignette != null)
                _vignette.texture = _texture;
        }
    }

    void Apply()
    {
        Resolve();
        if (_vignette == null)
            return;
        _vignette.enabled = _intensity > 0.001f;
        _vignette.color = new Color(1f, 1f, 1f, MaxAlpha * _intensity);
    }

    static Texture2D CreateRadialTexture()
    {
        var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave,
        };

        var pixels = new Color[TextureSize * TextureSize];
        var denom = TextureSize - 1f;
        for (var y = 0; y < TextureSize; y++)
        {
            var v = y / denom * 2f - 1f;
            for (var x = 0; x < TextureSize; x++)
            {
                var u = x / denom * 2f - 1f;
                var d = Mathf.Sqrt(u * u + v * v);
                var a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 1.12f, d));
                pixels[y * TextureSize + x] = new Color(EdgeColor.r, EdgeColor.g, EdgeColor.b, a);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return tex;
    }
}
