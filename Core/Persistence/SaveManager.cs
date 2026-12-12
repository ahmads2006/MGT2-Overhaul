using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Core.Persistence
{
    /// <summary>
    /// Central persistence engine responsible for managing isolated JSON sidecars,
    /// atomic writes, backup recovery, and subsystem state serialization.
    /// </summary>
    public class SaveManager
    {
        private readonly List<IModSaveData> _persistedSystems = new List<IModSaveData>();
        private readonly Dictionary<string, IModSaveData> _systemMap = new Dictionary<string, IModSaveData>(StringComparer.OrdinalIgnoreCase);
        private readonly object _lock = new object();

        /// <summary>
        /// Currently active save identity, or null if running a new un-persisted session.
        /// </summary>
        public SaveIdentity ActiveIdentity { get; private set; }

        /// <summary>
        /// Number of systems currently registered for save data serialization.
        /// </summary>
        public int RegisteredSystemCount
        {
            get
            {
                lock (_lock)
                {
                    return _persistedSystems.Count;
                }
            }
        }

        #region Registration

        /// <summary>
        /// Registers a subsystem for state persistence.
        /// </summary>
        public bool RegisterSystem(IModSaveData system)
        {
            if (system == null)
            {
                Plugin.Log?.LogWarning("[SaveManager] Cannot register null IModSaveData system.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(system.SaveKey))
            {
                Plugin.Log?.LogWarning($"[SaveManager] Cannot register system '{system.GetType().Name}': SaveKey is null or empty.");
                return false;
            }

            lock (_lock)
            {
                if (_systemMap.ContainsKey(system.SaveKey))
                {
                    Plugin.Log?.LogWarning($"[SaveManager] System with SaveKey '{system.SaveKey}' is already registered.");
                    return false;
                }

                _persistedSystems.Add(system);
                _systemMap.Add(system.SaveKey, system);
                Plugin.Log?.LogInfo($"[SaveManager] Registered persistent system: '{system.SaveKey}' ({system.GetType().Name})");
                return true;
            }
        }

        /// <summary>
        /// Unregisters a subsystem from state persistence.
        /// </summary>
        public bool UnregisterSystem(string saveKey)
        {
            if (string.IsNullOrWhiteSpace(saveKey))
                return false;

            lock (_lock)
            {
                if (_systemMap.TryGetValue(saveKey, out var system))
                {
                    _systemMap.Remove(saveKey);
                    _persistedSystems.Remove(system);
                    return true;
                }
                return false;
            }
        }

        #endregion

        #region High-Level Lifecycle Operations

        /// <summary>
        /// Initiates a clean session state for a newly created campaign.
        /// Resets all registered persistent systems and clears the active save identity.
        /// </summary>
        public void OnNewGame()
        {
            lock (_lock)
            {
                ActiveIdentity = null;

                for (int i = 0; i < _persistedSystems.Count; i++)
                {
                    var system = _persistedSystems[i];
                    try
                    {
                        system.ResetState();
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogError($"[SaveManager] Error resetting system '{system.SaveKey}' on NewGame: {ex}");
                    }
                }
            }

            Plugin.Log?.LogInfo("[SaveManager] Reset all systems for new game session.");
        }

        /// <summary>
        /// Loads the sidecar corresponding to the target <see cref="SaveIdentity"/> and rehydrates registered systems.
        /// If the sidecar is missing (vanilla save), systems are cleanly reset without errors.
        /// </summary>
        public PersistenceResult LoadSave(SaveIdentity identity)
        {
            if (identity == null)
            {
                Plugin.Log?.LogWarning("[SaveManager] Cannot load save: SaveIdentity is null.");
                return PersistenceResult.Failure(PersistenceStatus.InvalidSaveIdentity, "SaveIdentity is null.");
            }

            lock (_lock)
            {
                for (int i = 0; i < _persistedSystems.Count; i++)
                {
                    if (_persistedSystems[i] is ISaveLoadLifecycleParticipant participant)
                    {
                        try
                        {
                            participant.BeforeSaveLoad(identity, ActiveIdentity);
                        }
                        catch (Exception ex)
                        {
                            Plugin.Log?.LogError($"[SaveManager] Error preparing system '{_persistedSystems[i].SaveKey}' before loading '{identity.SaveName}': {ex}");
                        }
                    }
                }

                // 1. Reset all systems first to avoid cross-slot data contamination
                for (int i = 0; i < _persistedSystems.Count; i++)
                {
                    try { _persistedSystems[i].ResetState(); }
                    catch (Exception ex) { Plugin.Log?.LogError($"[SaveManager] Error resetting '{_persistedSystems[i].SaveKey}': {ex}"); }
                }

                // 2. Read sidecar envelope from disk
                var result = ReadEnvelope(identity);

                // 3. Dispatch data to systems if envelope is available
                if (result.IsSuccess && result.Envelope != null)
                {
                    var envelope = result.Envelope;

                    for (int i = 0; i < _persistedSystems.Count; i++)
                    {
                        var system = _persistedSystems[i];
                        try
                        {
                            envelope.Systems.TryGetValue(system.SaveKey, out var dataToken);
                            system.LoadData(dataToken);
                        }
                        catch (Exception ex)
                        {
                            Plugin.Log?.LogError($"[SaveManager] Error rehydrating persistent system '{system.SaveKey}': {ex}");
                        }
                    }
                }

                // 4. Update active identity only after load attempt completes
                ActiveIdentity = identity;

                for (int i = 0; i < _persistedSystems.Count; i++)
                {
                    if (_persistedSystems[i] is ISaveLoadLifecycleParticipant participant)
                    {
                        try
                        {
                            participant.SaveLoadCompleted(identity, result);
                        }
                        catch (Exception ex)
                        {
                            Plugin.Log?.LogError($"[SaveManager] Error notifying system '{_persistedSystems[i].SaveKey}' after loading '{identity.SaveName}': {ex}");
                        }
                    }
                }

                return result;
            }
        }

        /// <summary>
        /// Collects serialized state from all registered systems and writes the sidecar atomically to disk.
        /// </summary>
        /// <param name="targetIdentity">The destination save identity, or null to use <see cref="ActiveIdentity"/>.</param>
        public PersistenceResult SaveCurrent(SaveIdentity targetIdentity = null)
        {
            lock (_lock)
            {
                var identity = targetIdentity ?? ActiveIdentity;
                if (identity == null)
                {
                    string msg = "Cannot save: No valid SaveIdentity provided and no active identity is set.";
                    Plugin.Log?.LogWarning($"[SaveManager] {msg}");
                    return PersistenceResult.Failure(PersistenceStatus.InvalidSaveIdentity, msg);
                }

                // 1. Construct envelope
                var envelope = SaveDataEnvelope.CreateNew(identity);

                // Check if existing envelope on disk has a Creation timestamp to preserve
                var existingResult = ReadEnvelope(identity);
                if (existingResult.IsSuccess && existingResult.Envelope != null && !string.IsNullOrEmpty(existingResult.Envelope.CreatedAtUtc))
                {
                    envelope.CreatedAtUtc = existingResult.Envelope.CreatedAtUtc;
                }

                // 2. Collect payloads from systems
                for (int i = 0; i < _persistedSystems.Count; i++)
                {
                    var system = _persistedSystems[i];
                    try
                    {
                        var token = system.SaveData();
                        if (token != null)
                        {
                            envelope.SetSystemData(system.SaveKey, token);
                        }
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogError($"[SaveManager] Error collecting save data from system '{system.SaveKey}': {ex}");
                    }
                }

                // 3. Write atomically to disk
                var writeResult = WriteEnvelopeAtomic(identity, envelope);
                if (writeResult.IsSuccess)
                {
                    ActiveIdentity = identity;
                }

                for (int i = 0; i < _persistedSystems.Count; i++)
                {
                    if (_persistedSystems[i] is ISaveLoadLifecycleParticipant participant)
                    {
                        try
                        {
                            participant.SaveCompleted(identity, writeResult.IsSuccess);
                        }
                        catch (Exception ex)
                        {
                            Plugin.Log?.LogError($"[SaveManager] Error notifying system '{_persistedSystems[i].SaveKey}' after saving '{identity.SaveName}': {ex}");
                        }
                    }
                }

                return writeResult;
            }
        }

        /// <summary>
        /// Clears active save context on game shutdown.
        /// </summary>
        public void ClearActiveContext()
        {
            lock (_lock)
            {
                ActiveIdentity = null;
            }
        }

        #endregion

        #region Disk I/O & Atomic Storage

        /// <summary>
        /// Reads and validates a sidecar envelope from disk, handling backup recovery if main file is corrupted.
        /// </summary>
        public PersistenceResult ReadEnvelope(SaveIdentity identity)
        {
            if (identity == null)
                return PersistenceResult.Failure(PersistenceStatus.InvalidSaveIdentity, "SaveIdentity is null.");

            string mainPath = identity.FullSidecarPath;
            string backupPath = identity.FullBackupPath;

            // 1. If main file does not exist, check backup or declare not found
            if (!File.Exists(mainPath))
            {
                if (File.Exists(backupPath))
                {
                    Plugin.Log?.LogWarning($"[SaveManager] Main sidecar missing for '{identity.SaveName}'. Attempting backup recovery from '{backupPath}'...");
                    return TryReadFromPath(identity, backupPath, isBackup: true);
                }

                return PersistenceResult.NotFound(identity, $"No sidecar file found at '{mainPath}'.");
            }

            // 2. Try reading main file
            try
            {
                return TryReadFromPath(identity, mainPath, isBackup: false);
            }
            catch (Exception mainEx)
            {
                Plugin.Log?.LogWarning($"[SaveManager] Main sidecar corrupted for '{identity.SaveName}': {mainEx.Message}. Attempting backup recovery...");

                // 3. Attempt backup recovery
                if (File.Exists(backupPath))
                {
                    try
                    {
                        var backupResult = TryReadFromPath(identity, backupPath, isBackup: true);
                        if (backupResult.IsSuccess)
                        {
                            Plugin.Log?.LogInfo($"[SaveManager] Successfully recovered '{identity.SaveName}' data from backup file!");
                            return backupResult;
                        }
                    }
                    catch (Exception backupEx)
                    {
                        Plugin.Log?.LogError($"[SaveManager] Backup recovery also failed for '{identity.SaveName}': {backupEx.Message}");
                    }
                }

                // Both main and backup failed or backup missing. Preserve corrupted main file without deletion!
                return PersistenceResult.Corrupted(identity, $"Main sidecar is corrupted and no valid backup could be loaded.", mainEx);
            }
        }

        private PersistenceResult TryReadFromPath(SaveIdentity identity, string path, bool isBackup)
        {
            string json;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                json = reader.ReadToEnd();
            }

            if (string.IsNullOrWhiteSpace(json))
                throw new JsonReaderException($"Save file at '{path}' is empty or whitespace.");

            var envelope = JsonConvert.DeserializeObject<SaveDataEnvelope>(json);
            if (envelope == null)
                throw new JsonReaderException($"Deserialization produced a null envelope from '{path}'.");

            if (envelope.SchemaVersion > SaveDataEnvelope.MaxSupportedSchemaVersion)
            {
                string msg = $"Save '{identity.SaveName}' requires schema v{envelope.SchemaVersion}, but current mod version only supports up to v{SaveDataEnvelope.MaxSupportedSchemaVersion}.";
                Plugin.Log?.LogError($"[SaveManager] {msg}");
                return PersistenceResult.Failure(PersistenceStatus.UnsupportedSchemaVersion, msg, identity);
            }

            return isBackup
                ? PersistenceResult.Recovered(identity, envelope)
                : PersistenceResult.Success(identity, envelope);
        }

        /// <summary>
        /// Performs defensive, atomic persistence using a temp-write and safe replacement strategy.
        /// Preserves the existing valid sidecar as a .bak file before replacing.
        /// </summary>
        public PersistenceResult WriteEnvelopeAtomic(SaveIdentity identity, SaveDataEnvelope envelope)
        {
            if (identity == null)
                return PersistenceResult.Failure(PersistenceStatus.InvalidSaveIdentity, "SaveIdentity is null.");

            if (envelope == null)
                throw new ArgumentNullException(nameof(envelope));

            string mainPath = identity.FullSidecarPath;
            string tempPath = identity.FullTempPath;
            string backupPath = identity.FullBackupPath;
            string dir = identity.DirectoryPath;

            try
            {
                // 1. Ensure target directory exists
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                // 2. Serialize payload
                envelope.LastUpdatedAtUtc = DateTime.UtcNow.ToString("o");
                string json = JsonConvert.SerializeObject(envelope, Formatting.Indented);

                // 3. Write payload to temporary file and flush to disk
                using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream, Encoding.UTF8))
                {
                    writer.Write(json);
                    writer.Flush();
                    stream.Flush(true);
                }

                // 4. Safe atomic replace / move
                if (File.Exists(mainPath))
                {
                    // Existing sidecar: backup first, then replace
                    try
                    {
                        File.Copy(mainPath, backupPath, overwrite: true);
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogWarning($"[SaveManager] Could not update backup before replace: {ex.Message}");
                    }

                    try
                    {
                        // File.Replace replaces mainPath with tempPath, and can also set backup
                        File.Replace(tempPath, mainPath, backupPath, ignoreMetadataErrors: true);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        // Fallback for filesystems that do not support File.Replace
                        File.Copy(tempPath, mainPath, overwrite: true);
                        File.Delete(tempPath);
                    }
                }
                else
                {
                    // First time save for this slot: move temp directly to main
                    File.Move(tempPath, mainPath);
                }

                Plugin.Log?.LogInfo($"[SaveManager] Successfully persisted sidecar for '{identity.SaveName}' to '{mainPath}'.");
                return PersistenceResult.Success(identity, envelope, "Sidecar persisted successfully.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[SaveManager] Atomic write failed for '{identity.SaveName}': {ex}");

                // Clean up orphaned temp file if left behind
                try
                {
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);
                }
                catch { }

                return PersistenceResult.Failure(PersistenceStatus.WriteFailed, $"Atomic write failed: {ex.Message}", identity, ex);
            }
        }

        #endregion
    }
}
