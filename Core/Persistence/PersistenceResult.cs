using System;

namespace MGT2_OverhaulMod.Core.Persistence
{
    /// <summary>
    /// Status code indicating the outcome of a persistence load or save operation.
    /// </summary>
    public enum PersistenceStatus
    {
        /// <summary>
        /// Operation completed successfully without errors.
        /// </summary>
        Success,

        /// <summary>
        /// Sidecar file was not found on disk (normal behavior for unmodded or vanilla saves).
        /// </summary>
        SidecarNotFound,

        /// <summary>
        /// Main sidecar file was corrupted or unreadable, but data was successfully recovered from backup (.bak).
        /// </summary>
        RecoveredFromBackup,

        /// <summary>
        /// Main sidecar was corrupted and backup file was either missing or also corrupted.
        /// Corrupted files are preserved to prevent data loss.
        /// </summary>
        CorruptedNoBackup,

        /// <summary>
        /// Provided save identity was missing, invalid, or contained disallowed path traversal characters.
        /// </summary>
        InvalidSaveIdentity,

        /// <summary>
        /// File system write, flush, or atomic rename failed.
        /// </summary>
        WriteFailed,

        /// <summary>
        /// Loaded envelope specifies a schema version newer than supported by this mod build.
        /// </summary>
        UnsupportedSchemaVersion,

        /// <summary>
        /// General unexpected system error.
        /// </summary>
        SystemError
    }

    /// <summary>
    /// Rich result payload returned by <see cref="SaveManager"/> operations.
    /// </summary>
    public sealed class PersistenceResult
    {
        public bool IsSuccess => Status == PersistenceStatus.Success || Status == PersistenceStatus.RecoveredFromBackup;
        public PersistenceStatus Status { get; }
        public string Message { get; }
        public Exception Exception { get; }
        public SaveIdentity Identity { get; }
        public SaveDataEnvelope Envelope { get; }

        public PersistenceResult(
            PersistenceStatus status,
            string message,
            SaveIdentity identity = null,
            SaveDataEnvelope envelope = null,
            Exception exception = null)
        {
            Status = status;
            Message = message ?? string.Empty;
            Identity = identity;
            Envelope = envelope;
            Exception = exception;
        }

        public static PersistenceResult Success(SaveIdentity identity, SaveDataEnvelope envelope, string message = "Operation succeeded.")
        {
            return new PersistenceResult(PersistenceStatus.Success, message, identity, envelope);
        }

        public static PersistenceResult NotFound(SaveIdentity identity, string message = "Sidecar file not found.")
        {
            return new PersistenceResult(PersistenceStatus.SidecarNotFound, message, identity);
        }

        public static PersistenceResult Recovered(SaveIdentity identity, SaveDataEnvelope envelope, string message = "Recovered data from backup.")
        {
            return new PersistenceResult(PersistenceStatus.RecoveredFromBackup, message, identity, envelope);
        }

        public static PersistenceResult Corrupted(SaveIdentity identity, string message, Exception ex = null)
        {
            return new PersistenceResult(PersistenceStatus.CorruptedNoBackup, message, identity, null, ex);
        }

        public static PersistenceResult Failure(PersistenceStatus status, string message, SaveIdentity identity = null, Exception ex = null)
        {
            return new PersistenceResult(status, message, identity, null, ex);
        }

        public override string ToString() => $"PersistenceResult [{Status}: {Message}]";
    }
}

