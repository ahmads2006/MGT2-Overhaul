using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyStateSet
    {
        private readonly ReadOnlyDictionary<string, AIModelTechnologyState> _states;

        public AIModelTechnologyStateSetAvailability Availability { get; }
        public IReadOnlyDictionary<string, AIModelTechnologyState> States => _states;
        public string Error { get; }
        public bool IsComplete =>
            Availability == AIModelTechnologyStateSetAvailability.Complete;

        private AIModelTechnologyStateSet(
            AIModelTechnologyStateSetAvailability availability,
            IDictionary<string, AIModelTechnologyState> states,
            string error)
        {
            Availability = availability;
            _states = new ReadOnlyDictionary<string, AIModelTechnologyState>(
                new Dictionary<string, AIModelTechnologyState>(
                    states ?? new Dictionary<string, AIModelTechnologyState>(),
                    StringComparer.Ordinal));
            Error = error;
        }

        public static AIModelTechnologyStateSet Create(
            IEnumerable<KeyValuePair<string, AIModelTechnologyState>> states,
            AIModelTechnologyCatalog catalog,
            bool isComplete)
        {
            if (catalog == null)
                throw new ArgumentNullException(nameof(catalog));
            if (states == null)
            {
                return Malformed("Technology state records were not supplied.");
            }

            var snapshot = new Dictionary<string, AIModelTechnologyState>(
                StringComparer.Ordinal);
            foreach (KeyValuePair<string, AIModelTechnologyState> entry in states
                .OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                if (!AIModelCatalog.IsValidIdentifier(entry.Key) ||
                    entry.Value == null)
                {
                    return Malformed("Technology state set contains an invalid entry.");
                }
                if (!catalog.TryGetDefinition(
                        entry.Key,
                        out AIModelTechnologyDefinition definition))
                {
                    return Malformed(
                        $"Technology state set references unknown technology '{entry.Key}'.");
                }
                if (!entry.Value.IsValidFor(definition))
                {
                    return Malformed(
                        $"Technology state for '{entry.Key}' is invalid for its definition.");
                }
                if (!snapshot.TryAddCompat(entry.Key, entry.Value))
                {
                    return Malformed(
                        $"Technology state set contains duplicate technology '{entry.Key}'.");
                }
            }

            return new AIModelTechnologyStateSet(
                isComplete
                    ? AIModelTechnologyStateSetAvailability.Complete
                    : AIModelTechnologyStateSetAvailability.Incomplete,
                snapshot,
                null);
        }

        public static AIModelTechnologyStateSet Unavailable()
        {
            return new AIModelTechnologyStateSet(
                AIModelTechnologyStateSetAvailability.Unavailable,
                null,
                "Technology state is unavailable.");
        }

        public static AIModelTechnologyStateSet Malformed(string error)
        {
            if (string.IsNullOrWhiteSpace(error))
                throw new ArgumentException("A malformed state set requires an explanation.", nameof(error));
            return new AIModelTechnologyStateSet(
                AIModelTechnologyStateSetAvailability.Malformed,
                null,
                error);
        }

        public bool TryGetState(
            string technologyId,
            out AIModelTechnologyState state)
        {
            if (!AIModelCatalog.IsValidIdentifier(technologyId))
            {
                state = null;
                return false;
            }

            return _states.TryGetValue(technologyId, out state);
        }
    }
}
