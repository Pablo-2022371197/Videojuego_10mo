using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barras del pack Fantasy HUD: el marco se queda, un velo tapa lo vacío y un chip blancuzco marca el rastro.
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

        PlaceLiquid(drain, Mathf.Clamp01(normalized), 1f);
    }

    /// <summary>
    /// Chip del rastro: cubre solo el tramo entre la vida actual y el borde que aún no se recorta.
    /// El velo vacío empieza después de ese chip. Llamar tras <see cref="HealthBarTrail.Apply"/>.
    /// </summary>
    public static void ApplyTrail(RectTransform drain, RectTransform fill, RectTransform chip)
    {
        var red = fill != null ? fill.anchorMax.x : 0f;
        var trail = chip != null ? chip.anchorMax.x : red;
        SetChip(chip, red, trail);
        SetDrain(drain, trail);
    }

    /// <summary>
    /// Coloca el rectángulo del rastro en el líquido, de la vida actual al valor retrasado.
    /// </summary>
    public static void SetChip(RectTransform chip, float fromNormalized, float toNormalized)
    {
        if (chip == null)
            return;

        var start = Mathf.Clamp01(Mathf.Min(fromNormalized, toNormalized));
        var end = Mathf.Clamp01(Mathf.Max(fromNormalized, toNormalized));
        PlaceLiquid(chip, start, end);
    }

    static void PlaceLiquid(RectTransform rect, float fromNormalized, float toNormalized)
    {
        var left = Mathf.Lerp(LiquidLeft, LiquidRight, fromNormalized);
        var right = Mathf.Lerp(LiquidLeft, LiquidRight, toNormalized);
        rect.anchorMin = new Vector2(left, LiquidBottom);
        rect.anchorMax = new Vector2(right, LiquidTop);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
    }
}
