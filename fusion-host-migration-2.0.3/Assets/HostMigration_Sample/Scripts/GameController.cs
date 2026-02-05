using System.Collections.Generic;
using UnityEngine;
using System.Threading.Tasks;
using Fusion.Sockets;
using System;
using UnityEngine.SceneManagement;

namespace Fusion.Samples.HostMigration {
  public enum GameState {
    Idle,      // Initial non running state
    StartAuto, // Starting Peer
    Started    // Peer is running
  }

  public class SceneNOSolver : NetworkSceneManagerDefault {
    private Dictionary<NetworkObjectTypeId, NetworkObject> _sceneObjects;

    public bool TryResolveSceneObject(NetworkRunner runner, NetworkObjectTypeId sceneObjectGuid, out NetworkObject instance) {
      Log.Warn($"Try to resolve: {sceneObjectGuid}");

      if (_sceneObjects == null) {
        _sceneObjects = new Dictionary<NetworkObjectTypeId, NetworkObject>();

        var scene = SceneManager.GetActiveScene();

        var sceneNOs = scene.FindObjectsOfTypeInOrder<NetworkObject>();

        foreach (var sceneNO in sceneNOs) {
          Log.Warn($"Register: {sceneNO.NetworkTypeId}");

          _sceneObjects.Add(sceneNO.NetworkTypeId, sceneNO);
        }
      }

      return _sceneObjects.TryGetValue(sceneObjectGuid, out instance);
    }
  }

  /// <summary>
  /// Game Manager Class
  /// </summary>
  public class GameController : MonoBehaviour, INetworkRunnerCallbacks {
    // ---------------- PUBLIC MEMBERS --------------------------------------------------------------------------------

    // Current Game State
    public GameState CurrentGameState { get; private set; }

    // GameController Instance reference
    public static GameController Instance {
      get {
        if (_instance == null) {
          _instance = FindObjectOfType<GameController>();
        }

        return _instance;
      }
    }

    // ---------------- PRIVATE MEMBERS --------------------------------------------------------------------------------

    // List of game prefabs
    [Header("Prefabs")] [SerializeField] private NetworkRunner _runnerPrefab;
    [SerializeField] private NetworkObject _playerPrefab;

    [SerializeField] private NetworkObject _goalPrefab;
    [SerializeField] private NetworkObject _interactablePrefab;

    // Singleton GameController instance reference
    private static GameController _instance;

    // Current NetworkRunner instance
    private NetworkRunner _instanceRunner;

    // Unique Client Token ID
    private byte[] _connectionToken;

    // Mapping between Token ID and Re-created Players
    Dictionary<int, NetworkObject> _playersMap;

    // Mapping between a Player Ref and Player Characters
    Dictionary<PlayerRef, NetworkObject> _playerCharacterMap;

    // Pending Players to Join
    List<int> _pendingTokens;

    // Clean Up Timer
    System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();

    // Clean Up Timeout
    float CLEANUP_TIMEOUT = 1000 * 10; // 10 secs

    // UI
    private Rect _shutdownButtonRect;
    private Rect _menuArea;

    // ---------------- PUBLIC METHODS --------------------------------------------------------------------------------

    public void ChangeGameState(GameState newGameState) {
      // ignore
      if (CurrentGameState == newGameState) { return; }

      Debug.Log($"Game State changed from {CurrentGameState} to {newGameState}");

      // update
      CurrentGameState = newGameState;

      switch (CurrentGameState) {
        case GameState.Idle:
          // ignore
          break;
        case GameState.StartAuto:

          Run_StartGame();

          break;
        case GameState.Started:

          Run_PlayGame();

          break;
        default:
          break;
      }
    }

    // ---------------- PRIVATE METHODS -------------------------------------------------------------------------------

    void Awake() {
      Application.targetFrameRate = 60;

      _shutdownButtonRect = new Rect(Screen.width         - 200, Screen.height - 100, 190, 60);
      _menuArea           = new Rect(10, 10, Screen.width - 20, Screen.height  - 20);

      if (_instance == null) {
        // Setup a Singleton GameController instance
        _instance = this;

        // Create a new Unique client Token, that will be used to identify the Player on the Host
        _instance._connectionToken    = ConnectionTokenUtils.NewToken();
        _instance._playersMap         = new Dictionary<int, NetworkObject>();
        _instance._playerCharacterMap = new Dictionary<PlayerRef, NetworkObject>();
        _instance._pendingTokens      = new List<int>();

        Debug.Log($"Stating client with Token: {ConnectionTokenUtils.TokenToString(_instance._connectionToken)}");
      }

      if (_instance != this) {
        Destroy(gameObject);
      } else {
        DontDestroyOnLoad(gameObject);
      }
    }

    void Update() {
      if (_instanceRunner == null) { return; }

      // Time for Clean up
      if (_instanceRunner.IsServer && _watch.IsRunning && _watch.ElapsedMilliseconds > CLEANUP_TIMEOUT) {
        // Stop timer
        _watch.Stop();
        _watch.Reset();

        lock (_pendingTokens) {
          foreach (var token in _pendingTokens) {
            if (_playersMap.TryGetValue(token, out var playerController)) {
              Log.Warn($"Removing TOKEN {token}");

              _playersMap.Remove(token);
              _playerCharacterMap.Remove(playerController.InputAuthority);

              _instanceRunner.Despawn(playerController);
            }
          }

          if (_pendingTokens.Count > 0) {
            PushNewSnapshot(_instanceRunner);
          }

          _pendingTokens.Clear();
        }
      }
    }

    void OnGUI() {
      GUILayout.BeginArea(_menuArea);

      GUILayout.Label($"Token: {ConnectionTokenUtils.HashToken(_instance._connectionToken)}");

      switch (CurrentGameState) {
        case GameState.Idle:
          UI_State_SelectMode();
          break;
        case GameState.Started:
          UI_State_Started();
          break;
      }

      GUILayout.EndArea();
    }

    /// <summary>
    /// Show the Start UI
    /// </summary>
    void UI_State_SelectMode() {
      if (ExpandButton("Start")) {
        ChangeGameState(GameState.StartAuto);
      }
    }

    /// <summary>
    /// Show the Started UI
    /// </summary>
    void UI_State_Started() {
      if (_instanceRunner != null && _instanceRunner.IsRunning) {
        var originalColor = GUI.color;
        GUILayout.Label("SCORE:");

        foreach (var playerRef in _instanceRunner.ActivePlayers) {
          if (_playerCharacterMap.TryGetValue(playerRef, out var playerController) && playerController && playerController.TryGetBehaviour<PlayerController>(out var playerControllerBehavior)) {
            GUI.color = Color.white;

            if (_instanceRunner.LocalPlayer == playerRef) {
              GUI.color = Color.yellow;
            }

            GUILayout.Label($"{playerRef}: {playerControllerBehavior.Points}");
          }
        }

        GUI.color = originalColor;

        GUILayout.FlexibleSpace();

        GUILayout.BeginHorizontal();
        {
          GUILayout.FlexibleSpace();

          if (GUILayout.Button("Shutdown", GUILayout.ExpandWidth(false), GUILayout.MinHeight(50), GUILayout.MinWidth(200))) {
            _instanceRunner.Shutdown();
          }

          if (_instanceRunner.IsServer && GUILayout.Button("Push Snapshot", GUILayout.ExpandWidth(false), GUILayout.MinHeight(50), GUILayout.MinWidth(200))) {
            PushNewSnapshot(_instanceRunner);
          }
        }
        GUILayout.EndHorizontal();
      }
    }

    /// <summary>
    /// Runs when the Game enters the <see cref="GameState.StartAuto"/> state
    /// 
    /// It will create a new NetworkRunner and start the simulation
    /// </summary>
    async void Run_StartGame() {
      // If there is already a Runner running, ignore
      if (_instanceRunner != null) return;

      Log.Debug("Run_StartGame");
      _instanceRunner = GetRunner("Runner");

      var result = await StartSimulation(_instanceRunner, GameMode.AutoHostOrClient, _connectionToken, SceneRef.FromIndex(SceneManager.GetActiveScene().buildIndex));

      if (result.Ok) {
        await SetupWorld(_instanceRunner);

        ChangeGameState(GameState.Started);
        Debug.Log("Done");
      } else {
        ChangeGameState(GameState.Idle);

        Destroy(_instanceRunner);
        _instanceRunner = null;
      }
    }

    /// <summary>
    /// Runs when the Game enters the <see cref="GameState.Started"/> state
    /// </summary>
    void Run_PlayGame() {
      // empty callback
    }

    async void PushNewSnapshot(NetworkRunner runner) {
      Log.Debug($"Pushing new Snapshot");

      var result = await runner.PushHostMigrationSnapshot();

      Log.Debug($"New Snapshot: {result}");
    }


    /// <summary>
    /// Start the Fusion simulation on a particular NetworkRunner
    /// </summary>
    /// <param name="runner">NetworkRunner to start the simulation</param>
    /// <param name="gameMode">GameMode used to start the Runner</param>
    /// <param name="connectionToken">Connection Token used to identify a particular Client</param>
    /// <param name="sceneRef">Scene reference</param>
    /// <param name="migrationToken">[Optional] Host Migration Token</param>
    /// <param name="migrationResume">[Optional] Host Migration Resume Callback</param>
    /// <returns></returns>
    Task<StartGameResult> StartSimulation(NetworkRunner runner,
      GameMode gameMode,
      byte[] connectionToken,
      SceneRef sceneRef,
      HostMigrationToken migrationToken = null,
      Action<NetworkRunner> migrationResume = null) {
      if (runner.gameObject.TryGetComponent<NetworkSceneManagerDefault>(out var sceneManager) == false) {
        sceneManager = runner.gameObject.AddComponent<NetworkSceneManagerDefault>();
      }

      return runner.StartGame(new StartGameArgs() {
        GameMode            = gameMode,
        SceneManager        = sceneManager,
        Scene               = sceneRef,
        HostMigrationToken  = migrationToken,
        HostMigrationResume = migrationResume,
        ConnectionToken     = connectionToken
      });
    }

    /// <summary>
    /// Create a new NetworkRunner instance
    /// </summary>
    /// <param name="runnerId">Runner Name</param>
    /// <returns>A reference to a new NetworkRunner</returns>
    private NetworkRunner GetRunner(string runnerId) {
      var runner = Instantiate(_runnerPrefab);
      runner.name         = runnerId;
      runner.ProvideInput = true;
      runner.AddCallbacks(this);

      return runner;
    }

    /// <summary>
    /// Create all in-game objects
    /// </summary>
    private async Task SetupWorld(NetworkRunner runner) {
      if (runner.IsServer == false) { return; }

      await Task.Yield();

      for (var i = 0; i < 3; i++) {
        runner.Spawn(_goalPrefab);
      }

      for (var i = 0; i < 10; i++) {
        await Task.Delay(5);
        runner.Spawn(_interactablePrefab);
      }
    }

    private static bool ExpandButton(string text) {
      return GUILayout.Button(text, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
    }

    /// <summary>
    /// Get the Connection Token hash associated with a particular PlayerRef
    /// </summary>
    /// <param name="runner">NetworkRunner to check for the Connection Token</param>
    /// <param name="player">PlayerRef to get the associated token</param>
    /// <returns>Connection Token Hash, or 0 if not found or invalid</returns>
    private int GetPlayerToken(NetworkRunner runner, PlayerRef player) {
      if (runner.LocalPlayer == player) {
        // Just use the local Player Connection Token
        return ConnectionTokenUtils.HashToken(_connectionToken);
      }

      // Get the Connection Token stored when the Client connects to this Host
      var token = runner.GetPlayerConnectionToken(player);

      if (token != null) {
        return ConnectionTokenUtils.HashToken(token);
      }

      throw new InvalidOperationException();
    }

    // ------------ NETWORK RUNNER CALLBACKS --------------------------------------------------------------------------

    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) {
      Log.Warn($"{nameof(OnPlayerJoined)}: {player}");

      if (_playerPrefab != null && runner.IsServer) {
        var playerToken = GetPlayerToken(runner, player);

        Log.Debug($"Player Joined with token {playerToken}");

        // If there is a reference for this particular Connection Token
        // then this must be a re-connect after a host migration and the old Player
        // was already spawned and just needs to be taken control over
        if (_playersMap.TryGetValue(playerToken, out var playerController)) {
          Log.DebugWarn("Taking control over pre-created Player");
          playerController.AssignInputAuthority(player);

          _playerCharacterMap[player] = playerController;

          lock (_pendingTokens) {
            if (_pendingTokens.Contains(playerToken)) {
              _pendingTokens.Remove(playerToken);
            }
          }
        } else {
          Log.DebugWarn("Creating new Player");

          // random position
          var pos = UnityEngine.Random.insideUnitSphere * 3;
          pos.y = 1;

          // Spawn a new Player
          var playerInstance = runner.Spawn(_playerPrefab, pos, Quaternion.identity, inputAuthority: player, onBeforeSpawned: (runner, obj) => {
            obj.GetBehaviour<FPSPlayerController>().Token = playerToken;
          });

          // Store player ref
          _playersMap[playerToken]    = playerInstance;
          _playerCharacterMap[player] = playerInstance;

          if(player == runner.LocalPlayer)
                    {
                        inputManager = playerInstance.gameObject.GetComponent<PlayerInputManager>();
                    }
        }

        PushNewSnapshot(runner);

        Log.Warn("Spawn in ClientServer Mode");
      }
        }

    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) {
      if (runner.IsServer && _playerCharacterMap.TryGetValue(player, out var playerCharacter) && playerCharacter) {
        var playerToken = playerCharacter.GetComponent<PlayerController>().Token; // invalid

        runner.Despawn(playerCharacter);

        Log.Debug($"Recovered Token: {playerToken}");

        if (_playersMap.ContainsKey(playerToken)) {
          _playersMap.Remove(playerToken);
        }

        PushNewSnapshot(runner);
      }

      Log.Warn($"{nameof(OnPlayerLeft)}: {player}");
    }

    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) {
      ChangeGameState(GameState.Idle);

      _playersMap.Clear();
      _playerCharacterMap.Clear();
      lock (_pendingTokens) {
        _pendingTokens.Clear();
      }

      // Reload scene after shutdown
      if (Application.isPlaying && shutdownReason != ShutdownReason.HostMigration) {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
      }
    }

    public void OnDisconnectedFromServer(NetworkRunner runner) {
      runner.Shutdown();
    }

    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) {
      runner.Shutdown();
    }

    public async void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) {
      Log.Debug($"Shutdown old Runner: {runner.gameObject.name}");

      // Shutdown old Runner
      await runner.Shutdown(shutdownReason: ShutdownReason.HostMigration);

      Log.Debug("Shutdown old Runner DONE");

      // Continue with the restart

      // Reload Scene
      var completedLoad = new TaskCompletionSource<bool>();
      var sceneAsync    = SceneManager.LoadSceneAsync(SceneManager.GetActiveScene().buildIndex);

      sceneAsync.completed += (finishOp) => completedLoad.SetResult(true);

      // Wait scene to reload
      await completedLoad.Task;

      // Create a new Custom Runner
      _instanceRunner = GetRunner(hostMigrationToken.GameMode.ToString());

      Log.Debug($"Created new Runner: {_instanceRunner.gameObject.name}");

      // Update Game State
      ChangeGameState(GameState.Started);

      Log.Debug("Start new RUNNER");

      var sceneRef = SceneRef.FromIndex(SceneManager.GetActiveScene().buildIndex);

      // Start new Runner with the Host Migration Token
      var result = await StartSimulation(
        _instanceRunner,
        hostMigrationToken.GameMode,           // New Fusion GameMode comes from the Host Migration process
        _connectionToken,                      // Make sure we are connecting as a client with the same Token
        sceneRef,                              // Load same Scene
        migrationToken: hostMigrationToken,    // Host Migration Token contains all necessary for Fusion to re-start
        migrationResume: HostMigrationResume); // Host Migration Resume callback is invoked only on the new Host in order to "re-create" the game

      // Check results as usual
      if (result.Ok == false) {
        Debug.LogWarning(result.ShutdownReason);
        ChangeGameState(GameState.Idle);
      } else {
        var pushResult = await _instanceRunner.PushHostMigrationSnapshot();

        Debug.Log($"Done. Push {pushResult}");
      }

      void HostMigrationResume(NetworkRunner networkRunner) {
        Log.Debug($"Resume Simulation on new Runner");

        // Loop through all NetworkObjects in the simulation based on the latest Snapshot sent by the old Host
        // All NetworkObject here must be used only as a reference to re-create the Simulation
        // None of those are attached to the new Simulation but they store all States from the old Simulation
        foreach (var resumeNO in networkRunner.GetResumeSnapshotNetworkObjects()) {
          if (
            ( // Check for specific NetworkObject "Types"
              // This is simply done by checking if the "resumeNO" has some specific components
              resumeNO.TryGetBehaviour<InteractableController>(out var _) ||
              resumeNO.TryGetBehaviour<GoalController>(out var _)         ||
              resumeNO.TryGetBehaviour<ObstacleController>(out var _)     ||
              resumeNO.TryGetBehaviour<PlayerController>(out var _)
            )
            &&
            // Extract any NetworkBehavior used to represent the position/rotation of the NetworkObject
            // this can be either a NetworkTransform or a NetworkRigidBody, for example
            resumeNO.TryGetBehaviour<NetworkTRSP>(out var posRot)) {
            Log.Debug($"Resume NetworkObject: {resumeNO.Id}/{resumeNO.NetworkTypeId}/{resumeNO.name}");

            if (resumeNO.NetworkTypeId.IsPrefab) {
              // Spawn a new NetworkObject of the same Type of the Resume NetworkObject, at the same location
              // At this point, it is possible to just skip the creation of some particular NetworkObjects,
              // or even put then in a completely different position, for example
              var newNetworkObject = networkRunner.Spawn(resumeNO, position: posRot.Data.Position, rotation: posRot.Data.Rotation, onBeforeSpawned: (innerRunner, networkObject) => {
                // One key aspects of the Host Migration is to have a simple way of restoring the old NetworkObjects state
                // If all state of the old NetworkObject is all what is necessary, just call the NetworkObject.CopyStateFrom
                networkObject.CopyStateFrom(resumeNO);

                // If only partial State is necessary, it is possible to copy it only from specific NetworkBehaviours
                //if (resumeNO.TryGetBehaviour<PlayerController>(out var playerControllerComponentRef)) {
                //  newNO.GetComponent<PlayerController>().CopyStateFrom(playerControllerComponentRef);
                //}
              });

              // In this sample we map old Players to the same remote Clients based on the Connection Token hash stored in the
              // Player's state, as a way to unically indentify a Player.
              // this is just one way of doing it
              if (newNetworkObject.TryGetBehaviour<PlayerController>(out var playerController)) {
                // Store Player for reconnection

                if (_playersMap.TryGetValue(playerController.Token, out var oldPlayerController)) {
                  networkRunner.Despawn(oldPlayerController);
                }

                _playersMap[playerController.Token] = newNetworkObject;
                lock (_pendingTokens) {
                  _pendingTokens.Add(playerController.Token);
                }

                Log.Debug($"Resume PlayerController: {newNetworkObject.name} with Token {playerController.Token}");
              }
            }
          }
        }

        foreach (var resumeSceneObject in networkRunner.GetResumeSnapshotNetworkSceneObjects()) {
          var sceneObject = resumeSceneObject.Item1; // Reference to local Scene Object
          var objectState = resumeSceneObject.Item2; // Reference to Scene Object State from old Host

          // Copy data back to Scene Object 
          // sceneObject.CopyStateFromSceneObject(objectState);
          sceneObject.CopyStateFrom(objectState);

          Log.Debug($"Resume SceneObject: {sceneObject.name}");
        }

        // Start clean up timeout
        _watch.Restart();

        Log.Debug("Resume Simulation DONE");
      }
    }

        #region other callbacks

        private PlayerInputManager inputManager;

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            if (inputManager == null)
            {
                return;
            }

            input.Set(inputManager.CollectInput());
        }
    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
    public void OnConnectedToServer(NetworkRunner runner) { }
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ArraySegment<byte> data) { }
    public void OnSceneLoadDone(NetworkRunner runner) { }
    public void OnSceneLoadStart(NetworkRunner runner) { }
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }

    #endregion
  }
}