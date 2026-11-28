using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barras del pack Fantasy HUD: el marco se queda y un velo tapa el color que ya no es vida.
/// </summary>
public static class FantasyHudBars
{
    public const string HealthPath = "UI/FantasyHud/health_bar_full";
    public const string ManaPath = "UI/FantasyHud/mana_bar";
    public const string FramePath = "UI/FantasyHud/health_bar_frame";

    const float ArtX = 16f / 512f;
    const float ArtY = 200f / 512f;
    const float ArtW = 480f / 512f;
    const float ArtH = 112f / 512f;

    const float LiquidLeft = 0.084f;
    const float LiquidRight = 0.918f;
    const float LiquidBottom = 0.255f;
    const float LiquidTop = 0.630f;

    static readonly Color EmptyColor = new Color(0.05f, 0.018f, 0.012f, 1f);

    /// <summary>
    /// Imagen de la barra, recortada al marco para no estirar el espacio vacío del PNG.
    /// </summary>
    public static RawImage CreateArt(Transform parent, string resourcePath)
    {
        var go = new GameObject("Art", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = go.AddComponent<RawImage>();
        image.texture = Resources.Load<Texture2D>(resourcePath);
        image.uvRect = new Rect(ArtX, ArtY, ArtW, ArtH);
        image.raycastTarget = false;
        return image;
    }

    /// <summary>
    /// Marco dorado encima del velo. El centro es transparente y deja ver el líquido.
    /// </summary>
    public static RawImage CreateFrame(Transform parent)
    {
        var image = CreateArt(parent, FramePath);
        image.gameObject.name = "Frame";
        image.rectTransform.SetAsLastSibling();
        return image;
    }

    /// <summary>
    /// Velo oscuro sobre el líquido. El ancho que queda a la izquierda es la vida o las curas.
    /// </summary>
    public static RectTransform CreateDrain(Transform parent)
    {
        var go = new GameObject("Drain", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.sprite = EnemyHealthBarView.GetOrCreateBarSprite();
        image.color = EmptyColor;
        image.raycastTarget = false;
        var rect = go.GetComponent<RectTransform>();
        SetDrain(rect, 1f);
        return rect;
    }

    /// <summary>
    /// 1 deja el color completo. 0 tapa todo el líquido.
    /// </summary>
    public static void SetDrain(RectTransform drain, float normalized)
    {
        if (drain == null)
            return;

        var cut = Mathf.Lerp(LiquidLeft, LiquidRight, Mathf.Clamp01(normalized));
        drain.anchorMin = new Vector2(cut, LiquidBottom);
        drain.anchorMax = new Vector2(LiquidRight, LiquidTop);
        drain.offsetMin = Vector2.zero;
        drain.offsetMax = Vector2.zero;
    }
}
