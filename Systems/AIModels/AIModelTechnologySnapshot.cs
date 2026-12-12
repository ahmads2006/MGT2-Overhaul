using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelTechnologySnapshotAvailability
    {
        Captured = 0,
        LegacyUnavailable = 1
    }

    public sealed class AIModelTechnologySnapshot
    {
        private static readonly AIModelTechnologySnapshot EmptySnapshot =
            new AIModelTechnologySnapshot(
                AIModelTechnologySnapshotAvailability.Captured,
                new Dictionary<string, AIModelTechnologyState>(StringComparer.Ordinal));
        private static readonly AIModelTechnologySnapshot LegacyUnavailableSnapshot =
            new AIModelTechnologySnapshot(
                AIModelTechnologySnapshotAvailability.LegacyUnavailable,
                new Dictionary<string, AIModelTechnologyState>(StringComparer.Ordinal));

        private readonly ReadOnlyDictionary<string, AIModelTechnologyState> _states;

        public AIModelTechnologySnapshotAvailability Availability { get; }
        public IReadOnlyDictionary<string, AIModelTechnologyState> States => _states;

        private AIModelTechnologySnapshot(
            AIModelTechnologySnapshotAvailability availability,
            IDictionary<string, AIModelTechnologyState> states)
        {
            Availability = availability;
            _states = new ReadOnlyDictionary<string, AIModelTechnologyState>(
                new Dictionary<string, AIModelTechnologyState>(states, StringComparer.Ordinal));
        }

        public static AIModelTechnologySnapshot Empty => EmptySnapshot;

        public static AIModelTechnologySnapshot LegacyUnavailable =>
            LegacyUnavailableSnapshot;

        public static AIModelTechnologySnapshot Capture(
            AIModelTechnologyStateSet stateSet,
            AIModelTechnologyCatalog catalog,
            string specializationId)
        {
            if (stateSet == null)
                throw new ArgumentNullException(nameof(stateSet));
            if (catalog == null)
                throw new ArgumentNullException(nameof(catalog));
            if (!stateSet.IsComplete)
                throw new ArgumentException(
                    "Only a complete technology state set can be captured.",
                    nameof(stateSet));
            if (!AIModelCatalog.IsValidIdentifier(specializationId))
                throw new ArgumentException(
                    "Specialization identifier must be valid.",
                    nameof(specializationId));

            foreach (KeyValuePair<string, AIModelTechnologyState> entry in stateSet.States)
            {
                if (!catalog.TryGetDefinition(
                        entry.Key,
                        out AIModelTechnologyDefinition definition) ||
                    !definition.ApplicableSpecializationIds.Contains(
                        specializationId,
                        StringComparer.Ordinal) ||
                    entry.Value == null ||
                    !entry.Value.IsValidFor(definition))
                {
                    throw new ArgumentException(
                        "Technology state set is invalid for the model specialization.",
                        nameof(stateSet));
                }
            }

            if (!TryRestoreCaptured(
                    stateSet.States,
                    specializationId,
                    out AIModelTechnologySnapshot snapshot))
            {
                throw new ArgumentException(
                    "Technology state set is invalid for the model specialization.",
                    nameof(stateSet));
            }

            return snapshot;
        }

        internal static bool TryRestoreCaptured(
            IEnumerable<KeyValuePair<string, AIModelTechnologyState>> states,
            string specializationId,
            out AIModelTechnologySnapshot snapshot)
        {
            snapshot = null;
            if (states == null || !AIModelCatalog.IsValidIdentifier(specializationId))
                return false;

            KeyValuePair<string, AIModelTechnologyState>[] entries = states
                .OrderBy(item => item.Key, StringComparer.Ordinal)
                .ToArray();
            var restored = new Dictionary<string, AIModelTechnologyState>(
                StringComparer.Ordinal);
            foreach (KeyValuePair<string, AIModelTechnologyState> entry in entries)
            {
                if (!AIModelCatalog.IsValidIdentifier(entry.Key) ||
                    entry.Value == null ||
                    restored.ContainsKey(entry.Key))
                    return false;

                restored.Add(entry.Key, entry.Value);
            }

            snapshot = restored.Count == 0
                ? Empty
                : new AIModelTechnologySnapshot(
                    AIModelTechnologySnapshotAvailability.Captured,
                    restored);
            return true;
        }
    }
}
