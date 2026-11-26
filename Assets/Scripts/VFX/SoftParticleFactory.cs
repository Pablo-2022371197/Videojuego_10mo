using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Crea y reutiliza ParticleSystems de billboard suave (textura radial) para feedback de gameplay.
/// Material aditivo para brillo/chispas/cura; alpha para sangre, polvo y rocas.
/// </summary>
public static class SoftParticleFactory
{
    public enum BlendKind
    {
        Additive,
        Alpha
    }

    const int TextureSize = 64;
    const float FloorNormalY = 0.7f;

    static readonly Color HealColor = new Color(0.18f, 0.91f, 0.765f, 1f);
    static readonly Color BloodColor = new Color(0.48f, 0.03f, 0.06f, 1f);
    static readonly Color SparkColor = new Color(1f, 0.86f, 0.42f, 1f);
    static readonly Color DustColor = new Color(0.46f, 0.43f, 0.38f, 0.85f);
    static readonly Color RockColor = new Color(0.28f, 0.24f, 0.2f, 1f);
    static readonly Color DodgeColor = new Color(0.72f, 0.7f, 0.66f, 0.8f);

    static Transform _host;
    static Texture2D _softTexture;
    static Material _additiveMaterial;
    static Material _alphaMaterial;

    /// <summary>
    /// Burst teal alrededor del pecho al gastar una carga de cura.
    /// </summary>
    public static void PlayHealUse(Vector3 chestWorldPosition)
    {
        var system = GetSystem("HealUse", BlendKind.Additive, 64, ParticleSystemShapeType.Sphere, 0.4f);
        ConfigureBurst(system, HealColor, lifetime: 0.55f, speed: 1.6f, size: 0.22f, gravity: -0.35f, sizeEnd: 0.2f);
        PlayAt(system, chestWorldPosition, Vector3.up, 28);
    }

    /// <summary>
    /// Burst teal al recoger el orbe. Vive en el host, no en el pickup que se destruye.
    /// </summary>
    public static void PlayHealPickup(Vector3 worldPosition)
    {
        var system = GetSystem("HealPickup", BlendKind.Additive, 48, ParticleSystemShapeType.Sphere, 0.25f);
        ConfigureBurst(system, HealColor, lifetime: 0.45f, speed: 2.1f, size: 0.16f, gravity: -0.2f, sizeEnd: 0.1f);
        PlayAt(system, worldPosition, Vector3.up, 20);
    }

    /// <summary>
    /// Gotas de sangre en el punto de impacto contra un enemigo.
    /// </summary>
    public static void PlayBlood(Vector3 worldPosition, Vector3 sprayDirection)
    {
        var direction = sprayDirection.sqrMagnitude > 0.0001f ? sprayDirection.normalized : Vector3.up;
        direction = (direction + Vector3.up * 0.35f).normalized;
        var system = GetSystem("Blood", BlendKind.Alpha, 32, ParticleSystemShapeType.Cone, 0.04f);
        ConfigureBurst(system, BloodColor, lifetime: 0.4f, speed: 1.5f, size: 0.07f, gravity: 1.15f, sizeEnd: 0.35f);
        SetStartRanges(system, sizeMin: 0.05f, sizeMax: 0.09f, speedMin: 1.1f, speedMax: 2.0f);
        PlayAt(system, worldPosition, direction, 12);
    }

    /// <summary>
    /// Chispas, polvo y rocas pequeñas al golpear una pared. No emite si la normal es de suelo.
    /// </summary>
    public static void PlayWallImpact(Vector3 worldPosition, Vector3 worldNormal)
    {
        var normal = worldNormal.sqrMagnitude > 0.0001f ? worldNormal.normalized : Vector3.up;
        if (normal.y > FloorNormalY)
            return;

        var sparks = GetSystem("WallSparks", BlendKind.Additive, 24, ParticleSystemShapeType.Cone, 0.03f);
        ConfigureBurst(sparks, SparkColor, lifetime: 0.22f, speed: 3.4f, size: 0.05f, gravity: 0.15f, sizeEnd: 0.05f);
        SetStartRanges(sparks, sizeMin: 0.03f, sizeMax: 0.07f, speedMin: 2.4f, speedMax: 4.2f);
        PlayAt(sparks, worldPosition, normal, 8);

        var dust = GetSystem("WallDust", BlendKind.Alpha, 24, ParticleSystemShapeType.Cone, 0.06f);
        ConfigureBurst(dust, DustColor, lifetime: 0.45f, speed: 0.7f, size: 0.18f, gravity: -0.05f, sizeEnd: 0.6f);
        PlayAt(dust, worldPosition, normal, 8);

        var rocks = GetSystem("WallRocks", BlendKind.Alpha, 16, ParticleSystemShapeType.Cone, 0.04f);
        ConfigureBurst(rocks, RockColor, lifetime: 0.5f, speed: 1.4f, size: 0.09f, gravity: 1.4f, sizeEnd: 0.7f);
        SetStartRanges(rocks, sizeMin: 0.06f, sizeMax: 0.13f, speedMin: 0.9f, speedMax: 1.8f);
        PlayAt(rocks, worldPosition, normal, 4);
    }

    /// <summary>
    /// Polvo corto a la altura de los pies al iniciar un esquive.
    /// </summary>
    public static void PlayDodge(Vector3 feetWorldPosition, Vector3 oppositeDodgeDirection)
    {
        var direction = oppositeDodgeDirection.sqrMagnitude > 0.0001f
            ? oppositeDodgeDirection.normalized
            : Vector3.back;
        direction = (direction + Vector3.up * 0.25f).normalized;
        var system = GetSystem("DodgeDust", BlendKind.Alpha, 24, ParticleSystemShapeType.Cone, 0.12f);
        ConfigureBurst(system, DodgeColor, lifetime: 0.35f, speed: 1.3f, size: 0.16f, gravity: -0.1f, sizeEnd: 0.4f);
        PlayAt(system, feetWorldPosition, direction, 10);
    }

    /// <summary>
    /// Coloca el sistema, lo limpia y emite <paramref name="count"/> partículas.
    /// </summary>
    static void PlayAt(ParticleSystem system, Vector3 position, Vector3 emitDirection, int count)
    {
        if (system == null || count <= 0)
            return;

        var forward = emitDirection.sqrMagnitude > 0.0001f ? emitDirection.normalized : Vector3.up;
        system.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        system.Play(true);
        system.Emit(count);
    }

    /// <summary>
    /// Color, vida, velocidad, tamaño y gravedad del burst reutilizado.
    /// </summary>
    static void ConfigureBurst(
        ParticleSystem system,
        Color color,
        float lifetime,
        float speed,
        float size,
        float gravity,
        float sizeEnd)
    {
        var main = system.main;
        main.startLifetime = lifetime;
        main.startSpeed = speed;
        main.startSize = size;
        main.startColor = color;
        main.gravityModifier = gravity;

        var colorOverLifetime = system.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(color, 0f),
                new GradientColorKey(color, 1f),
            },
            new[]
            {
                new GradientAlphaKey(color.a, 0f),
                new GradientAlphaKey(0f, 1f),
            });
        colorOverLifetime.color = gradient;

        var sizeOverLifetime = system.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(
            1f,
            AnimationCurve.EaseInOut(0f, 1f, 1f, Mathf.Clamp01(sizeEnd)));
    }

    /// <summary>
    /// Varía tamaño y velocidad inicial entre un mínimo y un máximo.
    /// </summary>
    static void SetStartRanges(ParticleSystem system, float sizeMin, float sizeMax, float speedMin, float speedMax)
    {
        var main = system.main;
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
    }

    /// <summary>
    /// Devuelve (o crea) un ParticleSystem hijo del host, por nombre.
    /// </summary>
    static ParticleSystem GetSystem(
        string name,
        BlendKind blend,
        int maxParticles,
        ParticleSystemShapeType shapeType,
        float shapeRadius)
    {
        EnsureHost();
        var child = _host.Find(name);
        if (child != null)
            return child.GetComponent<ParticleSystem>();

        var go = new GameObject(name);
        go.transform.SetParent(_host, false);
        var particles = go.AddComponent<ParticleSystem>();
        // AddComponent lo deja en Play (playOnAwake); duration no se puede setear así.
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        SetupSystem(particles, blend, maxParticles, shapeType, shapeRadius);
        return particles;
    }

    /// <summary>
    /// Módulos base: sin loop, world space, billboard, emisión solo por burst.
    /// </summary>
    static void SetupSystem(
        ParticleSystem particles,
        BlendKind blend,
        int maxParticles,
        ParticleSystemShapeType shapeType,
        float shapeRadius)
    {
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.maxParticles = maxParticles;
        main.duration = 0.6f;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

        var emission = particles.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = shapeType;
        shape.radius = shapeRadius;
        if (shapeType == ParticleSystemShapeType.Cone)
        {
            shape.angle = 32f;
            shape.length = 0.1f;
        }

        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = blend == BlendKind.Additive ? GetAdditiveMaterial() : GetAlphaMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    /// <summary>
    /// Crea el GameObject persistente que agrupa los sistemas.
    /// </summary>
    static void EnsureHost()
    {
        if (_host != null)
            return;

        var go = new GameObject("GameplayVfx");
        Object.DontDestroyOnLoad(go);
        _host = go.transform;
        EnsureAssets();
    }

    /// <summary>
    /// Textura y materiales compartidos, una sola vez.
    /// </summary>
    static void EnsureAssets()
    {
        if (_softTexture == null)
            _softTexture = CreateSoftTexture();
        if (_additiveMaterial == null)
            _additiveMaterial = CreateParticleMaterial(additive: true);
        if (_alphaMaterial == null)
            _alphaMaterial = CreateParticleMaterial(additive: false);
    }

    /// <summary>
    /// Círculo blanco con alpha que cae hacia el borde.
    /// </summary>
    static Texture2D CreateSoftTexture()
    {
        var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var center = (TextureSize - 1) * 0.5f;
        var radius = center;

        for (var y = 0; y < TextureSize; y++)
        {
            for (var x = 0; x < TextureSize; x++)
            {
                var dx = (x - center) / radius;
                var dy = (y - center) / radius;
                var dist = Mathf.Sqrt(dx * dx + dy * dy);
                var alpha = Mathf.Clamp01(1f - dist);
                alpha *= alpha;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply(false, false);
        tex.name = "SoftParticleTex";
        return tex;
    }

    /// <summary>
    /// URP Particles/Unlit transparente, aditivo o alpha.
    /// </summary>
    static Material CreateParticleMaterial(bool additive)
    {
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");

        var material = new Material(shader)
        {
            name = additive ? "SoftParticleAdditive" : "SoftParticleAlpha",
            hideFlags = HideFlags.HideAndDontSave
        };

        if (material.HasProperty("_BaseMap"))
            material.SetTexture("_BaseMap", _softTexture);
        if (material.HasProperty("_MainTex"))
            material.SetTexture("_MainTex", _softTexture);
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", Color.white);

        material.SetFloat("_Surface", 1f);
        material.SetFloat("_ZWrite", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = 3000;
        material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", additive ? (int)BlendMode.One : (int)BlendMode.OneMinusSrcAlpha);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        if (material.HasProperty("_Blend"))
            material.SetFloat("_Blend", additive ? 2f : 0f);
        if (material.HasProperty("_Cull"))
            material.SetFloat("_Cull", 0f);

        return material;
    }

    /// <summary>
    /// Material additive cacheado.
    /// </summary>
    static Material GetAdditiveMaterial()
    {
        EnsureAssets();
        return _additiveMaterial;
    }

    /// <summary>
    /// Material alpha cacheado.
    /// </summary>
    static Material GetAlphaMaterial()
    {
        EnsureAssets();
        return _alphaMaterial;
    }
}
