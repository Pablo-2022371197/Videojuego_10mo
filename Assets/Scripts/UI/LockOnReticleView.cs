using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Retícula 2D blanca que sigue al punto de lock-on en pantalla (WorldToScreenPoint).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class LockOnReticleView : MonoBehaviour
{
    [SerializeField] PlayerLockOn playerLockOn;
    [SerializeField] Camera viewCamera;
    [SerializeField] Image reticleImage;

    RectTransform _rectTransform;

    /// <summary>
    /// Crea Canvas + retícula si no hay ninguna en la escena (p. ej. sin correr el menú de editor).
    /// </summary>
    public static LockOnReticleView EnsureInScene(PlayerLockOn lockOn, Camera viewCam)
    {
        var existing = FindFirstObjectByType<LockOnReticleView>();
        if (existing != null)
            return existing;

        var canvasGo = new GameObject("LockOnCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 0;
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();

        var reticleGo = new GameObject("LockOnReticle", typeof(RectTransform));
        reticleGo.transform.SetParent(canvasGo.transform, false);

        var rect = reticleGo.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(12f, 12f);

        var image = reticleGo.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = Color.white;

        var reticle = reticleGo.AddComponent<LockOnReticleView>();
        reticle.Configure(lockOn, viewCam, image);
        return reticle;
    }

    /// <summary>
    /// Asigna referencias tras crear la retícula en runtime.
    /// </summary>
    public void Configure(PlayerLockOn lockOn, Camera viewCam, Image image)
    {
        playerLockOn = lockOn;
        viewCamera = viewCam;
        reticleImage = image;
    }

    /// <summary>
    /// Cachea componentes y sprite de anillo si hace falta.
    /// </summary>
    void Awake()
    {
        _rectTransform = GetComponent<RectTransform>();
        if (reticleImage == null)
            reticleImage = GetComponent<Image>();
        if (viewCamera == null)
            viewCamera = Camera.main;
        if (playerLockOn == null)
        {
            var player = GameObject.Find("Archangel");
            if (player != null)
                playerLockOn = player.GetComponentInParent<PlayerLockOn>();
        }

        EnsureReticleSprite();
    }

    /// <summary>
    /// Actualiza posición y visibilidad de la retícula.
    /// </summary>
    void LateUpdate()
    {
        if (_rectTransform == null || reticleImage == null)
            return;

        if (playerLockOn == null || !playerLockOn.IsLocked || viewCamera == null)
        {
            reticleImage.enabled = false;
            return;
        }

        var worldPoint = playerLockOn.AimWorldPoint;
        var screenPoint = viewCamera.WorldToScreenPoint(worldPoint);
        if (screenPoint.z <= 0f)
        {
            reticleImage.enabled = false;
            return;
        }

        _rectTransform.position = screenPoint;
        reticleImage.enabled = true;
    }

    /// <summary>
    /// Asigna un sprite de anillo blanco (generado una vez si no hay asset).
    /// </summary>
    void EnsureReticleSprite()
    {
        if (reticleImage == null)
            return;

        reticleImage.sprite = CreateRingSprite(28, 6);
        reticleImage.color = Color.white;
    }

    /// <summary>
    /// Textura en forma de anillo para la retícula.
    /// </summary>
    static Sprite CreateRingSprite(int size, int thickness)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var center = (size - 1) * 0.5f;
        var outer = center;
        var inner = outer - thickness;

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var dx = x - center;
                var dy = y - center;
                var dist = Mathf.Sqrt(dx * dx + dy * dy);
                var alpha = dist <= outer && dist >= inner ? 1f : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
