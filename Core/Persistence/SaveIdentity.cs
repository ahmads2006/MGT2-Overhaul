using System;
using System.IO;
using System.Text.RegularExpressions;

namespace MGT2_OverhaulMod.Core.Persistence
{
    /// <summary>
    /// Immutable value object representing the verified identity of a game save slot.
    /// Manages file naming conventions, path traversal sanitization, and sidecar path construction.
    /// </summary>
    public sealed class SaveIdentity : IEquatable<SaveIdentity>
    {
        public const string SidecarSuffix = ".overhaul.json";
        public const string BackupSuffix = ".bak";
        public const string TempSuffix = ".tmp";

        public const string DefaultSinglePlayerPrefix = "savegame";
        public const string DefaultMultiplayerPrefix = "mp";

        private static readonly Regex InvalidNameCharacters = new Regex(@"[^a-zA-Z0-9_\-]", RegexOptions.Compiled);

        /// <summary>
        /// Slot integer identifier (0 = Autosave, 1+ = Manual saves).
        /// </summary>
        public int SlotIndex { get; }

        /// <summary>
        /// Game mode save prefix ("savegame" for single-player, "mp" for multiplayer).
        /// </summary>
        public string Prefix { get; }

        /// <summary>
        /// Clean base save title, matching vanilla naming (e.g. "savegame1", "mp0").
        /// </summary>
        public string SaveName { get; }

        /// <summary>
        /// Base directory path where save and sidecar files reside.
        /// </summary>
        public string DirectoryPath { get; }

        /// <summary>
        /// True if this identity represents a multiplayer campaign.
        /// </summary>
        public bool IsMultiplayer { get; }

        /// <summary>
        /// Sidecar file name: "&lt;SaveName&gt;.overhaul.json".
        /// </summary>
        public string SidecarFileName => SaveName + SidecarSuffix;

        /// <summary>
        /// Full absolute path to the main sidecar JSON file.
        /// </summary>
        public string FullSidecarPath => Path.Combine(DirectoryPath, SidecarFileName);

        /// <summary>
        /// Full absolute path to the backup file: "&lt;SaveName&gt;.overhaul.json.bak".
        /// </summary>
        public string FullBackupPath => FullSidecarPath + BackupSuffix;

        /// <summary>
        /// Full absolute path to the temporary atomic write file: "&lt;SaveName&gt;.overhaul.json.tmp".
        /// </summary>
        public string FullTempPath => FullSidecarPath + TempSuffix;

        /// <summary>
        /// Direct constructor with full path validation and sanitization.
        /// </summary>
        public SaveIdentity(int slotIndex, string prefix, string directoryPath, bool isMultiplayer = false)
        {
            if (slotIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(slotIndex), "Slot index cannot be negative.");

            string cleanPrefix = SanitizeIdentifier(prefix);
            if (string.IsNullOrWhiteSpace(cleanPrefix))
                cleanPrefix = isMultiplayer ? DefaultMultiplayerPrefix : DefaultSinglePlayerPrefix;

            SlotIndex = slotIndex;
            Prefix = cleanPrefix;
            IsMultiplayer = isMultiplayer;
            SaveName = $"{Prefix}{SlotIndex}";

            if (string.IsNullOrWhiteSpace(directoryPath))
                throw new ArgumentException("Directory path cannot be null or empty.", nameof(directoryPath));

            // Ensure directory path is canonical and normalized
            DirectoryPath = Path.GetFullPath(directoryPath);
        }

        /// <summary>
        /// Creates a <see cref="SaveIdentity"/> from a slot index and mode flag.
        /// </summary>
        public static SaveIdentity FromSlot(int slotIndex, bool isMultiplayer = false, string directoryPath = null)
        {
            string dir = directoryPath ?? GetDefaultSaveDirectory();
            string prefix = isMultiplayer ? DefaultMultiplayerPrefix : DefaultSinglePlayerPrefix;
            return new SaveIdentity(slotIndex, prefix, dir, isMultiplayer);
        }

        /// <summary>
        /// Creates a <see cref="SaveIdentity"/> from a base save name (e.g., "savegame0", "mp1").
        /// </summary>
        public static SaveIdentity FromSaveName(string saveName, string directoryPath = null)
        {
            if (string.IsNullOrWhiteSpace(saveName))
                throw new ArgumentException("Save name cannot be null or empty.", nameof(saveName));

            string dir = directoryPath ?? GetDefaultSaveDirectory();
            string name = Path.GetFileNameWithoutExtension(saveName).Trim();

            bool isMp = name.StartsWith(DefaultMultiplayerPrefix, StringComparison.OrdinalIgnoreCase);
            string prefix = isMp ? DefaultMultiplayerPrefix : DefaultSinglePlayerPrefix;

            string numberPart = name.Substring(prefix.Length);
            if (!int.TryParse(numberPart, out int slot))
                throw new ArgumentException($"Cannot parse slot number from save name '{saveName}'.", nameof(saveName));

            return new SaveIdentity(slot, prefix, dir, isMp);
        }

        /// <summary>
        /// Resolves the default save directory from Unity's runtime environment or falls back safely.
        /// </summary>
        public static string GetDefaultSaveDirectory()
        {
            try
            {
                // In Unity, Application.persistentDataPath points to %USERPROFILE%\AppData\LocalLow\Eggcode Games\Mad Games Tycoon 2
                string unityPath = UnityEngine.Application.persistentDataPath;
                if (!string.IsNullOrWhiteSpace(unityPath))
                    return unityPath;
            }
            catch
            {
                // Standalone test runners or non-Unity environments
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(appData, "Mad Games Tycoon 2", "Saves");
        }

        /// <summary>
        /// Strips invalid filename characters and directory traversal markers.
        /// </summary>
        public static string SanitizeIdentifier(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            // Remove path delimiters to prevent directory traversal
            string sanitized = input.Replace("/", string.Empty).Replace("\\", string.Empty).Replace("..", string.Empty);
            return InvalidNameCharacters.Replace(sanitized, string.Empty);
        }

        #region Equality

        public bool Equals(SaveIdentity other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            return SlotIndex == other.SlotIndex &&
                   string.Equals(Prefix, other.Prefix, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(DirectoryPath, other.DirectoryPath, StringComparison.OrdinalIgnoreCase);
        }

        public override bool Equals(object obj) => Equals(obj as SaveIdentity);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + SlotIndex.GetHashCode();
                hash = hash * 31 + StringComparer.OrdinalIgnoreCase.GetHashCode(Prefix ?? string.Empty);
                hash = hash * 31 + StringComparer.OrdinalIgnoreCase.GetHashCode(DirectoryPath ?? string.Empty);
                return hash;
            }
        }

        public override string ToString() => $"SaveIdentity [{SaveName} in '{DirectoryPath}']";

        #endregion
    }
}

