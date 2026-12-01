using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// En Volcán coloca al ángel en el cubo «spawning point» y deja la cura
/// como primer breadcrumb hacia los goblins del camino.
/// </summary>
public static class VolcanPlayerSpawn
{
    public const string MarkerName = "spawning point";
    const string VolcanSceneName = "Volcan";
    const string HealPrefabPath = "Assets/Prefabs/Items/HealGlow.prefab";
    const float HealAlongPath = 0.4f;
    const float HealHover = 0.55f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != VolcanSceneName)
            return;
        Apply();
        EnsureHealBreadcrumb();
    }

    /// <summary>True si hay marcador de jugador (cubo o <see cref="SpawnPoint"/>).</summary>
    public static bool HasPlayerMarker()
    {
        return FindPlayerMarker() != null;
    }

    /// <summary>Teleporta al ángel y oculta el cubo. Idempotente.</summary>
    public static void Apply()
    {
        var marker = FindPlayerMarker();
        if (marker == null)
            return;

        HideMarker(marker);
        var player = GameObject.Find("Archangel");
        var reader = Object.FindFirstObjectByType<PlayerInputReader>();
        if (reader != null && reader.gameObject.scene.name != "MainMenu")
            player = reader.gameObject;
        if (player == null)
            return;

        Teleport(player, marker.transform.position, marker.transform.rotation);
        var health = player.GetComponent<Health>();
        if (health == null)
            health = player.GetComponentInParent<Health>();
        if (health != null && health.Current > health.MaxHealth - 20)
            health.SetCurrent(health.MaxHealth - 20);
    }

    /// <summary>Esfera de cura entre el spawn y DuendePath_1.</summary>
    public static void EnsureHealBreadcrumb()
    {
        var marker = FindPlayerMarker();
        if (marker == null)
            return;

        var from = marker.transform.position;
        var to = FirstGoblinMarker(from);
        if (!TryBreadcrumbPoint(from, to, HealAlongPath, out var desired))
            return;
        desired = SnapToGround(desired) + Vector3.up * HealHover;

        var existing = Object.FindFirstObjectByType<HealPickup>(FindObjectsInactive.Exclude);
        if (existing != null)
        {
            var existingPos = existing.transform.position;
            var horiz = Vector2.Distance(
                new Vector2(existingPos.x, existingPos.z),
                new Vector2(desired.x, desired.z));
            if (horiz < 6f)
                return;

            Object.Destroy(existing.gameObject);
        }

        var go = InstantiateHeal(desired);
        if (go != null)
            go.name = "HealGlow";
    }

    static GameObject InstantiateHeal(Vector3 position)
    {
        GameObject prefab = null;
#if UNITY_EDITOR
        prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(HealPrefabPath);
#endif
        if (prefab == null)
            prefab = Resources.Load<GameObject>("Prefabs/Items/HealGlow");

        GameObject go;
        if (prefab != null)
        {
            go = Object.Instantiate(prefab, position, Quaternion.identity);
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * 0.8f;
            go.AddComponent<HealPickup>();
            go.transform.position = position;
        }

        return go;
    }

    static Vector3 FirstGoblinMarker(Vector3 fallback)
    {
        var pool = DuendePool.Instance != null
            ? DuendePool.Instance
            : Object.FindFirstObjectByType<DuendePool>(FindObjectsInactive.Include);
        if (pool != null)
        {
            var child = pool.transform.Find("DuendePath_1");
            if (child != null)
                return child.position;
        }

        var named = GameObject.Find("DuendePath_1");
        return named != null ? named.transform.position : fallback + Vector3.forward * 8f;
    }

    static bool TryBreadcrumbPoint(Vector3 from, Vector3 to, float t, out Vector3 point)
    {
        if (TryPointAlongWalkablePath(from, to, t, out point))
            return true;

        var dir = to - from;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f)
        {
            dir.Normalize();
            for (var d = 6f; d <= 24f; d += 4f)
            {
                var along = from + dir * d;
                along.y = from.y;
                if (!NavMesh.SamplePosition(along, out var alongHit, 6f, NavMesh.AllAreas))
                    continue;
                if (Mathf.Abs(alongHit.position.y - from.y) > 3f)
                    continue;
                point = alongHit.position;
                return true;
            }
        }

        for (var sample = 0.12f; sample <= 0.55f; sample += 0.04f)
        {
            var probe = Vector3.Lerp(from, to, sample);
            probe.y = from.y;
            if (!NavMesh.SamplePosition(probe, out var hit, 5f, NavMesh.AllAreas))
                continue;
            if (Mathf.Abs(hit.position.y - from.y) > 4f)
                continue;
            var horiz = Vector2.Distance(
                new Vector2(hit.position.x, hit.position.z),
                new Vector2(from.x, from.z));
            if (horiz < 3f)
                continue;

            point = hit.position;
            return true;
        }

        point = Vector3.Lerp(from, to, t);
        return true;
    }

    static bool TryPointAlongWalkablePath(Vector3 from, Vector3 to, float t, out Vector3 point)
    {
        point = default;
        if (NavMesh.SamplePosition(from, out var fromHit, 8f, NavMesh.AllAreas))
            from = fromHit.position;
        if (NavMesh.SamplePosition(to, out var toHit, 8f, NavMesh.AllAreas))
            to = toHit.position;

        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) || path.corners.Length < 2)
            return false;

        var total = 0f;
        for (var i = 1; i < path.corners.Length; i++)
            total += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        if (total < 0.01f)
        {
            point = path.corners[0];
            return true;
        }

        var want = total * Mathf.Clamp01(t);
        var accumulated = 0f;
        for (var i = 1; i < path.corners.Length; i++)
        {
            var segment = Vector3.Distance(path.corners[i - 1], path.corners[i]);
            if (accumulated + segment >= want)
            {
                var u = segment > 0.01f ? (want - accumulated) / segment : 0f;
                point = Vector3.Lerp(path.corners[i - 1], path.corners[i], u);
                return true;
            }

            accumulated += segment;
        }

        point = path.corners[path.corners.Length - 1];
        return true;
    }

    static Vector3 SnapToGround(Vector3 desired)
    {
        var y = desired.y;
        var origin = desired + Vector3.up * 40f;
        var hits = Physics.RaycastAll(origin, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore);
        var bestDelta = float.MaxValue;
        for (var i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider == null)
                continue;
            var delta = Mathf.Abs(hits[i].point.y - desired.y);
            if (delta < bestDelta && delta <= 3f)
            {
                bestDelta = delta;
                y = hits[i].point.y;
            }
        }

        var grounded = new Vector3(desired.x, y, desired.z);
        if (NavMesh.SamplePosition(grounded, out var nav, 3f, NavMesh.AllAreas))
        {
            var horiz = Vector2.Distance(
                new Vector2(desired.x, desired.z),
                new Vector2(nav.position.x, nav.position.z));
            if (horiz < 2.5f)
                return new Vector3(desired.x, nav.position.y, desired.z);
        }

        return grounded;
    }

    static Transform FindPlayerMarker()
    {
        var named = FindByName(MarkerName);
        if (named != null)
        {
            if (named.GetComponent<SpawnPoint>() == null)
                named.gameObject.AddComponent<SpawnPoint>();
            return named;
        }

        var spawns = Object.FindObjectsByType<SpawnPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < spawns.Length; i++)
        {
            if (spawns[i] != null && spawns[i].SpawnKind == SpawnPoint.Kind.Player)
                return spawns[i].transform;
        }

        return null;
    }

    static Transform FindByName(string name)
    {
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < all.Length; i++)
        {
            if (all[i] != null && NamesMatch(all[i].name, name))
                return all[i];
        }

        return null;
    }

    static bool NamesMatch(string a, string b)
    {
        return NormalizeName(a) == NormalizeName(b);
    }

    static string NormalizeName(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var buffer = new char[value.Length];
        var count = 0;
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c == ' ' || c == '_' || c == '-')
                continue;
            buffer[count++] = char.ToLowerInvariant(c);
        }

        return new string(buffer, 0, count);
    }

    static void HideMarker(Transform marker)
    {
        var renderers = marker.GetComponentsInChildren<Renderer>(true);
        for (var i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].enabled = false;
        }

        var colliders = marker.GetComponentsInChildren<Collider>(true);
        for (var i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
                colliders[i].enabled = false;
        }
    }

    static void Teleport(GameObject player, Vector3 position, Quaternion rotation)
    {
        player.transform.SetPositionAndRotation(position, rotation);
        var body = player.GetComponent<Rigidbody>();
        if (body == null)
            return;

        body.position = position;
        body.rotation = rotation;
        if (body.isKinematic)
            return;

        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
    }
}
