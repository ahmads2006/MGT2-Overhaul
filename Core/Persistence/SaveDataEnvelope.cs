using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Core.Persistence
{
    /// <summary>
    /// Root JSON envelope encapsulating versioned metadata and subsystem-specific payloads
    /// stored in the mod's sidecar file.
    /// </summary>
    public sealed class SaveDataEnvelope
    {
        /// <summary>
        /// Current persistence schema version supported by this mod build.
        /// </summary>
        public const int CurrentSchemaVersion = 1;

        /// <summary>
        /// Maximum schema version this build knows how to load safely.
        /// </summary>
        public const int MaxSupportedSchemaVersion = 1;

        [JsonProperty("schemaVersion")]
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        [JsonProperty("modVersion")]
        public string ModVersion { get; set; } = Plugin.PluginVersion;

        [JsonProperty("saveName")]
        public string SaveName { get; set; }

        [JsonProperty("slotIndex")]
        public int SlotIndex { get; set; }

        [JsonProperty("createdAtUtc")]
        public string CreatedAtUtc { get; set; }

        [JsonProperty("lastUpdatedAtUtc")]
        public string LastUpdatedAtUtc { get; set; }

        [JsonProperty("systems")]
        public Dictionary<string, JToken> Systems { get; set; } = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Creates a new, blank envelope stamped with the current UTC timestamp and active schema version.
        /// </summary>
        public static SaveDataEnvelope CreateNew(SaveIdentity identity)
        {
            string now = DateTime.UtcNow.ToString("o");
            return new SaveDataEnvelope
            {
                SchemaVersion = CurrentSchemaVersion,
                ModVersion = Plugin.PluginVersion,
                SaveName = identity?.SaveName ?? string.Empty,
                SlotIndex = identity?.SlotIndex ?? -1,
                CreatedAtUtc = now,
                LastUpdatedAtUtc = now,
                Systems = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase)
            };
        }

        /// <summary>
        /// Retrieves a system payload deserialized to the requested type <typeparamref name="T"/>.
        /// Returns default if the system is not present in the envelope.
        /// </summary>
        public T GetSystemData<T>(string systemKey)
        {
            if (string.IsNullOrWhiteSpace(systemKey) || !Systems.TryGetValue(systemKey, out var token) || token == null)
                return default;

            return token.ToObject<T>();
        }

        /// <summary>
        /// Attaches or updates a system payload token under the specified stable key.
        /// </summary>
        public void SetSystemData(string systemKey, JToken data)
        {
            if (string.IsNullOrWhiteSpace(systemKey))
                throw new ArgumentException("System key cannot be null or empty.", nameof(systemKey));

            if (data == null)
            {
                Systems.Remove(systemKey);
            }
            else
            {
                Systems[systemKey] = data;
            }
        }

        /// <summary>
        /// Checks whether data exists for the given system key.
        /// </summary>
        public bool HasSystemData(string systemKey)
        {
            return !string.IsNullOrWhiteSpace(systemKey) && Systems.ContainsKey(systemKey) && Systems[systemKey] != null;
        }
    }
}

