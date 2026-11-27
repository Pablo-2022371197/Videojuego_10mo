using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Carga escenas de jugador y nivel encima del bootstrap (luz/volumen).
/// No vuelve a cargar una escena que ya está en el Hierarchy (Play con workspace aditivo).
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-1000)]
public sealed class AdditiveSceneLoader : MonoBehaviour
{
    [SerializeField] string[] scenesToLoad =
    {
        "PlayerSandbox",
        "Level_Arena",
        "BossSandbox"
    };

    /// <summary>
    /// Aplica resolución, gráficos y teclas guardadas antes de cargar las escenas.
    /// </summary>
    void Awake()
    {
        GameSettings.ApplyOnStartup();
    }

    /// <summary>
    /// Tras los Awake del setup aditivo del editor: solo carga lo que falte.
    /// </summary>
    void Start()
    {
        for (var i = 0; i < scenesToLoad.Length; i++)
        {
            var sceneName = scenesToLoad[i];
            if (string.IsNullOrEmpty(sceneName) || IsSceneAlreadyLoaded(sceneName))
                continue;

            if (sceneName == "PlayerSandbox" && GameObject.Find("Archangel") != null)
                continue;

            SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
        }

        var playerScene = SceneManager.GetSceneByName("PlayerSandbox");
        if (playerScene.IsValid() && playerScene.isLoaded)
            SceneManager.SetActiveScene(playerScene);

        ApplyPlayerSpawn();
        GamePause.EnsureInScene();
        CombatDebugDrawer.EnsureInScene();
    }

    /// <summary>
    /// True si ya hay una escena con ese nombre en el SceneManager (incluye las abiertas en el editor al dar Play).
    /// </summary>
    static bool IsSceneAlreadyLoaded(string sceneName)
    {
        for (var i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (scene.name == sceneName)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Coloca Archangel en el <see cref="SpawnPoint"/> de tipo Player.
    /// </summary>
    static void ApplyPlayerSpawn()
    {
        var player = GameObject.Find("Archangel");
        if (player == null)
            return;

        var spawns = FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None);
        for (var i = 0; i < spawns.Length; i++)
        {
            if (spawns[i] == null || spawns[i].SpawnKind != SpawnPoint.Kind.Player)
                continue;

            player.transform.SetPositionAndRotation(
                spawns[i].transform.position,
                spawns[i].transform.rotation);
            return;
        }
    }
}
