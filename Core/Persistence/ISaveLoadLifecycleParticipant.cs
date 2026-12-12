namespace MGT2_OverhaulMod.Core.Persistence
{
    /// <summary>
    /// Allows a persistent system to inspect the current save context before SaveManager
    /// resets it and loads a different payload.
    /// </summary>
    public interface ISaveLoadLifecycleParticipant
    {
        void BeforeSaveLoad(SaveIdentity targetIdentity, SaveIdentity currentIdentity);
        void SaveLoadCompleted(SaveIdentity identity, PersistenceResult result);
        void SaveCompleted(SaveIdentity identity, bool succeeded);
    }
}
