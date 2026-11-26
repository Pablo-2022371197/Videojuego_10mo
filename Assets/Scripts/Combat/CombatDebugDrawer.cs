using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Overlay de debug: cápsulas de cuerpo en blanco y hitboxes de daño en rojo (solo activas).
/// F3 o el toggle de Configuración. Visible en Game view sin el botón Gizmos.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(200)]
public sealed class CombatDebugDrawer : MonoBehaviour
{
    const int LongitudeSegments = 12;
    const int HemisphereRings = 3;
    const float VertexCrossScale = 0.12f;
    const float MinCrossSize = 0.03f;
    const float MaxCrossSize = 0.08f;
    const int HudSortOrder = 60;

    static readonly Color BodyColor = Color.white;
    static readonly Color DamageColor = new Color(1f, 0.12f, 0.1f, 1f);

    /// <summary>Instancia activa, o null si aún no se creó.</summary>
    public static CombatDebugDrawer Instance { get; private set; }

    readonly List<Vector3> _bodyLines = new List<Vector3>(512);
    readonly List<Vector3> _damageLines = new List<Vector3>(256);
    readonly List<Collider> _colliderBuffer = new List<Collider>(8);
    readonly Vector3[] _ringA = new Vector3[LongitudeSegments];
    readonly Vector3[] _ringB = new Vector3[LongitudeSegments];
    readonly Vector3[] _prevRing = new Vector3[LongitudeSegments];
    readonly Vector3[] _boxCorners = new Vector3[8];

    Material _bodyMaterial;
    Material _damageMaterial;
    GameObject _hudRoot;

    /// <summary>
    /// Crea el overlay si no hay uno en la escena.
    /// </summary>
    public static CombatDebugDrawer EnsureInScene()
    {
        if (Instance != null)
            return Instance;

        var existing = FindFirstObjectByType<CombatDebugDrawer>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        var go = new GameObject("CombatDebugDrawer");
        return go.AddComponent<CombatDebugDrawer>();
    }

    /// <summary>
    /// Cachea instancia y materiales de línea.
    /// </summary>
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        _bodyMaterial = CreateLineMaterial(BodyColor);
        _damageMaterial = CreateLineMaterial(DamageColor);
        EnsureHud();
        SetHudVisible(GameSettings.HitboxDebugEnabled);
    }

    /// <summary>
    /// Se suscribe al final del render URP y al flag de debug.
    /// </summary>
    void OnEnable()
    {
        RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        GameSettings.HitboxDebugChanged += OnHitboxDebugChanged;
    }

    /// <summary>
    /// Quita las suscripciones de render y settings.
    /// </summary>
    void OnDisable()
    {
        RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
        GameSettings.HitboxDebugChanged -= OnHitboxDebugChanged;
    }

    /// <summary>
    /// Limpia instancia y materiales.
    /// </summary>
    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        if (_bodyMaterial != null)
            Destroy(_bodyMaterial);
        if (_damageMaterial != null)
            Destroy(_damageMaterial);
    }

    /// <summary>
    /// Lee F3 y, si el overlay está on, junta las líneas del frame.
    /// </summary>
    void LateUpdate()
    {
        HandleToggle();

        _bodyLines.Clear();
        _damageLines.Clear();
        if (!GameSettings.HitboxDebugEnabled || GamePause.IsPaused)
            return;

        CollectBodyColliders();
        CollectDamageColliders();
    }

    /// <summary>
    /// F3 enciende o apaga el overlay; se ignora durante un rebind.
    /// </summary>
    void HandleToggle()
    {
        var menu = PauseMenuView.Instance;
        if (menu != null && menu.IsRebinding)
            return;

        var keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.f3Key.wasPressedThisFrame)
            return;

        GameSettings.SetHitboxDebugEnabled(!GameSettings.HitboxDebugEnabled);
    }

    /// <summary>
    /// Colliders de objetos con <see cref="Health"/> que no son de daño.
    /// </summary>
    void CollectBodyColliders()
    {
        var healths = FindObjectsByType<Health>(FindObjectsSortMode.None);
        for (var i = 0; i < healths.Length; i++)
        {
            var health = healths[i];
            if (health == null)
                continue;

            health.GetComponentsInChildren(_colliderBuffer);
            for (var c = 0; c < _colliderBuffer.Count; c++)
            {
                var collider = _colliderBuffer[c];
                if (collider == null || !collider.enabled)
                    continue;
                if (collider.GetComponent<DamageHitbox>() != null)
                    continue;

                AppendCollider(_bodyLines, collider);
            }
        }
    }

    /// <summary>
    /// Colliders marcados como daño, solo si están encendidos.
    /// </summary>
    void CollectDamageColliders()
    {
        var markers = FindObjectsByType<DamageHitbox>(FindObjectsSortMode.None);
        for (var i = 0; i < markers.Length; i++)
        {
            var marker = markers[i];
            if (marker == null || !marker.TryGetComponent<Collider>(out var collider))
                continue;
            if (!collider.enabled)
                continue;

            AppendCollider(_damageLines, collider);
        }
    }

    /// <summary>
    /// Añade el alambre y las cruces de un collider soportado.
    /// </summary>
    void AppendCollider(List<Vector3> lines, Collider collider)
    {
        if (collider is CapsuleCollider capsule)
        {
            AppendCapsule(lines, capsule);
            return;
        }

        if (collider is BoxCollider box)
        {
            AppendBox(lines, box);
            return;
        }

        if (collider is SphereCollider sphere)
            AppendSphere(lines, sphere);
    }

    /// <summary>
    /// Cápsula en espacio mundo (radio y altura según el scale de Unity).
    /// </summary>
    void AppendCapsule(List<Vector3> lines, CapsuleCollider capsule)
    {
        GetCapsuleWorld(capsule, out var top, out var bottom, out var radius);
        AppendCapsuleWorld(lines, top, bottom, radius);
    }

    /// <summary>
    /// Esfera como cápsula degenerada.
    /// </summary>
    void AppendSphere(List<Vector3> lines, SphereCollider sphere)
    {
        var transform = sphere.transform;
        var center = transform.TransformPoint(sphere.center);
        var scale = transform.lossyScale;
        var radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        AppendCapsuleWorld(lines, center, center, radius);
    }

    /// <summary>
    /// Doce aristas del AABB local transformado + cruces en las esquinas.
    /// </summary>
    void AppendBox(List<Vector3> lines, BoxCollider box)
    {
        var transform = box.transform;
        var center = box.center;
        var extents = box.size * 0.5f;
        var i = 0;
        for (var x = -1; x <= 1; x += 2)
        {
            for (var y = -1; y <= 1; y += 2)
            {
                for (var z = -1; z <= 1; z += 2)
                {
                    _boxCorners[i++] = transform.TransformPoint(center + Vector3.Scale(extents, new Vector3(x, y, z)));
                }
            }
        }

        AppendEdge(lines, _boxCorners[0], _boxCorners[1]);
        AppendEdge(lines, _boxCorners[0], _boxCorners[2]);
        AppendEdge(lines, _boxCorners[0], _boxCorners[4]);
        AppendEdge(lines, _boxCorners[1], _boxCorners[3]);
        AppendEdge(lines, _boxCorners[1], _boxCorners[5]);
        AppendEdge(lines, _boxCorners[2], _boxCorners[3]);
        AppendEdge(lines, _boxCorners[2], _boxCorners[6]);
        AppendEdge(lines, _boxCorners[3], _boxCorners[7]);
        AppendEdge(lines, _boxCorners[4], _boxCorners[5]);
        AppendEdge(lines, _boxCorners[4], _boxCorners[6]);
        AppendEdge(lines, _boxCorners[5], _boxCorners[7]);
        AppendEdge(lines, _boxCorners[6], _boxCorners[7]);

        var cross = Mathf.Clamp(extents.magnitude * VertexCrossScale, MinCrossSize, MaxCrossSize);
        for (var c = 0; c < _boxCorners.Length; c++)
            AppendCross(lines, _boxCorners[c], cross);
    }

    /// <summary>
    /// Anillos, meridianos, casquetes y cruces de vértice entre dos polos.
    /// </summary>
    void AppendCapsuleWorld(List<Vector3> lines, Vector3 top, Vector3 bottom, float radius)
    {
        if (radius < 0.0001f)
            radius = 0.0001f;

        var axis = top - bottom;
        if (axis.sqrMagnitude < 0.000001f)
            axis = Vector3.up;
        else
            axis.Normalize();

        var n1 = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.99f ? Vector3.up : Vector3.right).normalized;
        var n2 = Vector3.Cross(axis, n1);
        FillRing(_ringA, top, n1, n2, radius);
        FillRing(_ringB, bottom, n1, n2, radius);

        ConnectRing(lines, _ringA);
        ConnectRing(lines, _ringB);
        for (var i = 0; i < LongitudeSegments; i++)
            AppendEdge(lines, _ringA[i], _ringB[i]);

        AppendHemisphere(lines, top, axis, n1, n2, radius);
        AppendHemisphere(lines, bottom, -axis, n1, n2, radius);

        var cross = Mathf.Clamp(radius * VertexCrossScale, MinCrossSize, MaxCrossSize);
        for (var i = 0; i < LongitudeSegments; i++)
        {
            AppendCross(lines, _ringA[i], cross);
            AppendCross(lines, _ringB[i], cross);
        }

        AppendCross(lines, top + axis * radius, cross);
        AppendCross(lines, bottom - axis * radius, cross);
    }

    /// <summary>
    /// Casquete de hemisferio (anillos de latitud + meridianos hasta el polo).
    /// </summary>
    void AppendHemisphere(List<Vector3> lines, Vector3 equatorCenter, Vector3 outward, Vector3 n1, Vector3 n2, float radius)
    {
        FillRing(_prevRing, equatorCenter, n1, n2, radius);
        var cross = Mathf.Clamp(radius * VertexCrossScale, MinCrossSize, MaxCrossSize);

        for (var ring = 1; ring <= HemisphereRings; ring++)
        {
            var t = ring / (float)(HemisphereRings + 1);
            var phi = t * Mathf.PI * 0.5f;
            var ringRadius = radius * Mathf.Cos(phi);
            var along = radius * Mathf.Sin(phi);
            var center = equatorCenter + outward * along;
            FillRing(_ringB, center, n1, n2, ringRadius);
            ConnectRing(lines, _ringB);
            for (var i = 0; i < LongitudeSegments; i++)
            {
                AppendEdge(lines, _prevRing[i], _ringB[i]);
                AppendCross(lines, _ringB[i], cross);
            }

            CopyRing(_ringB, _prevRing);
        }

        var pole = equatorCenter + outward * radius;
        for (var i = 0; i < LongitudeSegments; i++)
            AppendEdge(lines, _prevRing[i], pole);
    }

    /// <summary>
    /// Puntos de un anillo en el plano n1/n2.
    /// </summary>
    static void FillRing(Vector3[] ring, Vector3 center, Vector3 n1, Vector3 n2, float radius)
    {
        for (var i = 0; i < LongitudeSegments; i++)
        {
            var angle = i * Mathf.PI * 2f / LongitudeSegments;
            ring[i] = center + (n1 * Mathf.Cos(angle) + n2 * Mathf.Sin(angle)) * radius;
        }
    }

    /// <summary>
    /// Cierra un anillo con aristas consecutivas.
    /// </summary>
    static void ConnectRing(List<Vector3> lines, Vector3[] ring)
    {
        var count = ring.Length;
        for (var i = 0; i < count; i++)
            AppendEdge(lines, ring[i], ring[(i + 1) % count]);
    }

    /// <summary>
    /// Copia los puntos de un anillo a otro buffer.
    /// </summary>
    static void CopyRing(Vector3[] from, Vector3[] to)
    {
        for (var i = 0; i < LongitudeSegments; i++)
            to[i] = from[i];
    }

    /// <summary>
    /// Un segmento (dos vértices) en la lista de GL.LINES.
    /// </summary>
    static void AppendEdge(List<Vector3> lines, Vector3 a, Vector3 b)
    {
        lines.Add(a);
        lines.Add(b);
    }

    /// <summary>
    /// Cruz de tres ejes en un vértice, para leer el punto.
    /// </summary>
    static void AppendCross(List<Vector3> lines, Vector3 point, float size)
    {
        AppendEdge(lines, point + Vector3.right * size, point - Vector3.right * size);
        AppendEdge(lines, point + Vector3.up * size, point - Vector3.up * size);
        AppendEdge(lines, point + Vector3.forward * size, point - Vector3.forward * size);
    }

    /// <summary>
    /// Polos y radio de una cápsula, con el mismo criterio de scale que PhysX.
    /// </summary>
    static void GetCapsuleWorld(CapsuleCollider capsule, out Vector3 top, out Vector3 bottom, out float radius)
    {
        var transform = capsule.transform;
        var lossy = transform.lossyScale;
        Vector3 axisLocal;
        float heightScale;
        float radiusScale;
        if (capsule.direction == 0)
        {
            axisLocal = Vector3.right;
            heightScale = Mathf.Abs(lossy.x);
            radiusScale = Mathf.Max(Mathf.Abs(lossy.y), Mathf.Abs(lossy.z));
        }
        else if (capsule.direction == 1)
        {
            axisLocal = Vector3.up;
            heightScale = Mathf.Abs(lossy.y);
            radiusScale = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z));
        }
        else
        {
            axisLocal = Vector3.forward;
            heightScale = Mathf.Abs(lossy.z);
            radiusScale = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y));
        }

        radius = capsule.radius * radiusScale;
        var height = Mathf.Max(capsule.height * heightScale, radius * 2f);
        var halfCylinder = (height * 0.5f) - radius;
        var center = transform.TransformPoint(capsule.center);
        var axisWorld = transform.TransformDirection(axisLocal).normalized;
        top = center + axisWorld * halfCylinder;
        bottom = center - axisWorld * halfCylinder;
    }

    /// <summary>
    /// Dibuja las líneas acumuladas sobre la cámara Game.
    /// </summary>
    void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (!GameSettings.HitboxDebugEnabled || GamePause.IsPaused)
            return;
        if (camera == null || !camera.isActiveAndEnabled)
            return;
        if (camera.cameraType != CameraType.Game)
            return;

        DrawLineList(camera, _bodyMaterial, _bodyLines, BodyColor);
        DrawLineList(camera, _damageMaterial, _damageLines, DamageColor);
    }

    /// <summary>
    /// GL.LINES en espacio mundo, ZTest Always, para verse a través del modelo.
    /// En <c>endCameraRendering</c> URP ya dejó la proyección lista: <c>renderIntoTexture: true</c>
    /// vuelve a invertir Y y el alambre queda espejado respecto a la cámara.
    /// </summary>
    static void DrawLineList(Camera camera, Material material, List<Vector3> lines, Color color)
    {
        if (material == null || lines == null || lines.Count < 2)
            return;

        material.SetPass(0);
        GL.PushMatrix();
        GL.LoadProjectionMatrix(GL.GetGPUProjectionMatrix(camera.projectionMatrix, false));
        GL.modelview = camera.worldToCameraMatrix;
        GL.Begin(GL.LINES);
        GL.Color(color);
        for (var i = 0; i + 1 < lines.Count; i += 2)
        {
            GL.Vertex(lines[i]);
            GL.Vertex(lines[i + 1]);
        }

        GL.End();
        GL.PopMatrix();
    }

    /// <summary>
    /// Material Unlit de líneas que no escribe Z y siempre pasa el test.
    /// </summary>
    static Material CreateLineMaterial(Color color)
    {
        var shader = Shader.Find("Hidden/Internal-Colored");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");

        var material = new Material(shader)
        {
            hideFlags = HideFlags.HideAndDontSave,
            color = color
        };
        material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        material.SetInt("_Cull", (int)CullMode.Off);
        material.SetInt("_ZWrite", 0);
        material.SetInt("_ZTest", (int)CompareFunction.Always);
        material.renderQueue = 4000;
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);
        return material;
    }

    /// <summary>
    /// Etiqueta HITBOX DEBUG en la esquina superior derecha.
    /// </summary>
    void EnsureHud()
    {
        if (_hudRoot != null)
            return;

        _hudRoot = new GameObject("HitboxDebugHud");
        _hudRoot.transform.SetParent(transform, false);
        var canvas = _hudRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = HudSortOrder;
        var scaler = _hudRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var hudGroup = _hudRoot.AddComponent<CanvasGroup>();
        hudGroup.blocksRaycasts = false;
        hudGroup.interactable = false;

        var labelGo = new GameObject("Label", typeof(RectTransform));
        labelGo.transform.SetParent(_hudRoot.transform, false);
        var rect = labelGo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-24f, -18f);
        rect.sizeDelta = new Vector2(280f, 32f);

        var hudLabel = labelGo.AddComponent<Text>();
        hudLabel.font = ResolveUiFont();
        hudLabel.fontSize = 18;
        hudLabel.fontStyle = FontStyle.Bold;
        hudLabel.alignment = TextAnchor.UpperRight;
        hudLabel.color = DamageColor;
        hudLabel.text = "HITBOX DEBUG";
        hudLabel.raycastTarget = false;
        hudLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
        hudLabel.verticalOverflow = VerticalWrapMode.Overflow;
    }

    /// <summary>
    /// Muestra u oculta la etiqueta según el flag.
    /// </summary>
    void OnHitboxDebugChanged(bool enabled)
    {
        SetHudVisible(enabled);
    }

    /// <summary>
    /// Activa el canvas de la etiqueta.
    /// </summary>
    void SetHudVisible(bool visible)
    {
        if (_hudRoot != null)
            _hudRoot.SetActive(visible);
    }

    /// <summary>
    /// Fuente builtin de Unity (LegacyRuntime o Arial).
    /// </summary>
    static Font ResolveUiFont()
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null)
            return font;

        return Resources.GetBuiltinResource<Font>("Arial.ttf");
    }
}
