using System;
using UnityEngine;

namespace Underlord.Core
{
    /// <summary>
    /// Thin scene adapter that builds the one GameManager: catalog from a GameDatabaseAsset,
    /// JsonUtility save system under persistentDataPath, wall clock as a Unix-seconds provider.
    /// Put one on a bootstrap object in the scene and assign `database`.
    /// UNVERIFIED against the Unity Editor on this machine.
    /// </summary>
    public sealed class CoreHost : MonoBehaviour
    {
        [SerializeField] private GameDatabaseAsset database;
        [SerializeField] private bool loadSavedGameOnStart = true;

        public GameManager Manager { get; private set; }

        /// <summary>
        /// Editor/scene-wiring helper: assigns the database asset (Assets/_Project/Data/GameDatabase.asset)
        /// and the load-saved-game-on-start flag without reflection. In the Editor also call
        /// EditorUtility.SetDirty(coreHost) afterwards (the serialized field names are `database` and
        /// `loadSavedGameOnStart` if a SerializedObject is preferred).
        /// </summary>
        public void Configure(GameDatabaseAsset databaseAsset, bool loadSaveOnStart = true)
        {
            database = databaseAsset;
            loadSavedGameOnStart = loadSaveOnStart;
        }

        private void Awake()
        {
            BalanceConfig config = database != null ? database.BuildBalanceConfig() : new BalanceConfig();
            WorldCatalog catalog = database != null ? database.BuildCatalog() : new WorldCatalog();
            SaveSystem saves = new SaveSystem(new JsonUtilitySerializer(), new FileSaveStore());
            Manager = new GameManager(config, catalog, saves, UnixNowSeconds);
        }

        private void Start()
        {
            if (Manager == null) return;
            if (loadSavedGameOnStart && Manager.SaveSystem.HasSave())
            {
                SaveLoadResult loaded = Manager.LoadGame();
                if (loaded.success) return;
                Debug.LogWarning("Underlord: load failed (" + loaded.error + "), starting a new game.");
            }
            Manager.NewGame();
        }

        private void OnApplicationQuit()
        {
            if (Manager != null && Manager.State != null) Manager.SaveNow();
        }

        private static long UnixNowSeconds()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
    }
}
