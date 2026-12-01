using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;

/// <summary>
/// Pool de duendes del camino: 5 instancias precalentadas, sin Destroy al morir.
/// Si Volcán aún tiene DuendePath_* colocados, los convierte en spawn al cargar.
/// </summary>
[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
public sealed class DuendePool : MonoBehaviour
{
    public const int PrewarmCount = 5;
    const int MaxPool = 8;
    const string VolcanSceneName = "Volcan";

    static DuendePool _instance;

    [SerializeField] DuendeMotor prefab;
    [SerializeField] Transform[] spawnPoints;
    [SerializeField, Min(1)] int spawnHealth = 80;

    ObjectPool<DuendeMotor> _pool;
    Transform _inactiveRoot;
    bool _pathSpawned;

    /// <summary>Pool de la escena Volcán, o null en sandboxes.</summary>
    public static DuendePool Instance => _instance;

    /// <summary>
    /// AfterSceneLoad solo corre en la primera escena (el menú). Jugar carga el
    /// volcán después: hay que enganchar sceneLoaded para cosechar DuendePath_*.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void HarvestPlacedPathDuendes()
    {
        TryHarvest();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != VolcanSceneName)
            return;
        DemoCompleteView.ResetProgress();
        TryHarvest();
        var pool = Object.FindFirstObjectByType<DuendePool>();
        if (pool != null)
            pool.BeginPathSpawn();
    }

    static void TryHarvest()
    {
        if (Object.FindFirstObjectByType<DuendePool>() != null)
            return;

        var motors = Object.FindObjectsByType<DuendeMotor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var placed = new List<DuendeMotor>(PrewarmCount);
        for (var i = 0; i < motors.Length; i++)
        {
            if (motors[i] != null && motors[i].name.StartsWith("DuendePath"))
                placed.Add(motors[i]);
        }

        if (placed.Count == 0)
            return;

        var go = new GameObject("DuendePool");
        var pool = go.AddComponent<DuendePool>();
        pool.HarvestPlaced(placed);
    }

    void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        if (_inactiveRoot == null)
        {
            var rootGo = new GameObject("DuendePoolInactive");
            rootGo.transform.SetParent(transform, false);
            _inactiveRoot = rootGo.transform;
        }

    }

    Coroutine _pathRoutine;

    void Start()
    {
        BeginPathSpawn();
    }

    void Update()
    {
        if (_pathSpawned || !IsNavMeshReady())
            return;
        EnsurePool();
        SpawnPath();
    }

    void BeginPathSpawn()
    {
        if (_pathSpawned || _pathRoutine != null)
            return;
        if (!isActiveAndEnabled)
            return;
        _pathRoutine = StartCoroutine(ActivatePathWhenNavMeshReady());
    }

    /// <summary>
    /// Instantiate con NavMeshAgent en Awake falla: el NavMesh del volcán
    /// todavía no está listo justo al cargar la escena.
    /// </summary>
    IEnumerator ActivatePathWhenNavMeshReady()
    {
        var frames = 0;
        while (!IsNavMeshReady() && frames++ < 300)
            yield return null;

        EnsurePool();
        SpawnPath();
        _pathRoutine = null;
    }

    bool IsNavMeshReady()
    {
        if (spawnPoints != null)
        {
            for (var i = 0; i < spawnPoints.Length; i++)
            {
                var point = spawnPoints[i];
                if (point == null)
                    continue;
                if (NavMesh.SamplePosition(point.position, out _, 8f, NavMesh.AllAreas))
                    return true;
            }
        }

        return NavMesh.SamplePosition(new Vector3(-455.5f, 106.29f, -378f), out _, 8f, NavMesh.AllAreas);
    }

    void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
        _pool?.Dispose();
    }

    /// <summary>
    /// Saca un duende en la pose dada. Crea uno extra si el pool está vacío (tope 8).
    /// </summary>
    public DuendeMotor Get(Vector3 position, Quaternion rotation, int health, bool holdStill)
    {
        EnsurePool();
        var motor = _pool.Get();
        motor.PrepareSpawn(this, position, rotation, health, holdStill);
        BindOverheadBar(motor);
        return motor;
    }

    /// <summary>
    /// Igual que <see cref="Get"/> si hay pool en la escena.
    /// </summary>
    public static DuendeMotor TryGet(Vector3 position, Quaternion rotation, int health, bool holdStill)
    {
        return _instance != null ? _instance.Get(position, rotation, health, holdStill) : null;
    }

    /// <summary>
    /// Devuelve el duende al pool. Ignora un Release doble.
    /// </summary>
    public void Release(DuendeMotor motor)
    {
        if (motor == null || !motor.IsPooledLive || _pool == null)
            return;

        _pool.Release(motor);
        TryPresentDemoComplete();
    }

    /// <summary>
    /// Revancha: los que siguen vivos recuperan la vida; los muertos vuelven a su sitio.
    /// </summary>
    public void RestoreAfterRematch()
    {
        DemoCompleteView.ResetProgress();

        var motors = Object.FindObjectsByType<DuendeMotor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < motors.Length; i++)
        {
            var motor = motors[i];
            if (motor == null || motor == prefab)
                continue;
            if (motor.NeedsRespawn)
                Release(motor);
            else
                motor.RefillHealth();
        }

        if (spawnPoints == null)
            return;

        var live = Object.FindObjectsByType<DuendeMotor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < spawnPoints.Length; i++)
        {
            var point = spawnPoints[i];
            if (point == null || HomeIsOccupied(live, point.position))
                continue;
            Get(point.position, point.rotation, spawnHealth, holdStill: false);
        }
    }

    static bool HomeIsOccupied(DuendeMotor[] live, Vector3 point)
    {
        for (var i = 0; i < live.Length; i++)
        {
            var motor = live[i];
            if (motor == null || !motor.HasHome || motor.NeedsRespawn)
                continue;
            if ((motor.HomePosition - point).sqrMagnitude < 0.25f)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Devuelve al pool de la escena si existe.
    /// </summary>
    public static void ReleaseOrDestroy(DuendeMotor motor)
    {
        if (motor == null)
            return;
        if (_instance != null)
        {
            _instance.Release(motor);
            return;
        }

        Destroy(motor.gameObject);
    }

    void HarvestPlaced(List<DuendeMotor> placed)
    {
        var templateGo = Instantiate(placed[0].gameObject, transform);
        templateGo.name = "DuendeTemplate";
        templateGo.SetActive(false);
        prefab = templateGo.GetComponent<DuendeMotor>();

        spawnPoints = new Transform[placed.Count];
        for (var i = 0; i < placed.Count; i++)
        {
            var source = placed[i];
            var marker = new GameObject(source.name);
            marker.transform.SetParent(transform, false);
            marker.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            spawnPoints[i] = marker.transform;
            source.gameObject.SetActive(false);
            Destroy(source.gameObject);
        }
    }

    void EnsurePool()
    {
        if (_pool != null || prefab == null)
            return;

        _pool = new ObjectPool<DuendeMotor>(
            CreateDuende,
            OnGet,
            OnRelease,
            OnDestroyDuende,
            collectionCheck: true,
            defaultCapacity: PrewarmCount,
            maxSize: MaxPool);

        for (var i = 0; i < PrewarmCount; i++)
        {
            var motor = _pool.Get();
            _pool.Release(motor);
        }
    }

    void SpawnPath()
    {
        if (_pathSpawned)
            return;
        if (spawnPoints == null || spawnPoints.Length == 0 || prefab == null)
            return;

        EnsurePool();
        if (_pool == null)
            return;

        var spawned = 0;
        for (var i = 0; i < spawnPoints.Length; i++)
        {
            var point = spawnPoints[i];
            if (point == null)
                continue;
            Get(point.position, point.rotation, spawnHealth, holdStill: false);
            spawned++;
        }

        if (spawned > 0)
            _pathSpawned = true;
    }

    static void BindOverheadBar(DuendeMotor motor)
    {
        if (motor == null)
            return;
        var lockOn = Object.FindFirstObjectByType<PlayerLockOn>();
        var target = motor.GetComponentInChildren<LockOnTarget>(true);
        if (lockOn == null || target == null)
            return;

        var canvas = LockOnReticleView.EnsureInScene(lockOn, Camera.main);
        var canvasTransform = canvas.transform.parent != null ? canvas.transform.parent : canvas.transform;
        OverheadHealthBarView.EnsureFor(lockOn, target, canvasTransform);
    }

    DuendeMotor CreateDuende()
    {
        var motor = Instantiate(prefab, _inactiveRoot);
        motor.gameObject.SetActive(false);
        motor.name = "Duende";
        var agent = motor.GetComponent<NavMeshAgent>();
        if (agent != null)
            agent.enabled = false;
        var health = motor.GetComponent<Health>();
        if (health != null)
            health.ResetTo(spawnHealth, destroyWhenDead: false);
        return motor;
    }

    static void OnGet(DuendeMotor motor)
    {
        if (motor == null)
            return;
        motor.gameObject.SetActive(true);
    }

    void OnRelease(DuendeMotor motor)
    {
        if (motor == null)
            return;
        motor.PrepareDespawn();
        motor.transform.SetParent(_inactiveRoot, false);
        motor.gameObject.SetActive(false);
    }

    static void OnDestroyDuende(DuendeMotor motor)
    {
        if (motor != null)
            Destroy(motor.gameObject);
    }

    void TryPresentDemoComplete()
    {
        if (!_pathSpawned || _pool == null)
            return;

        var motors = Object.FindObjectsByType<DuendeMotor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < motors.Length; i++)
        {
            var motor = motors[i];
            if (motor == null || !motor.IsPooledLive)
                continue;

            var health = motor.GetComponent<Health>();
            if (health != null && health.IsAlive)
                return;
        }

        DemoCompleteView.NotifyPathEnemiesCleared();
    }
}
