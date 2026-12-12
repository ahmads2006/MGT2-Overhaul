using System;
using System.Collections.Generic;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    /// <summary>
    /// Immutable specialization identity. <see cref="All"/> and <see cref="TryGet"/> expose the
    /// five built-in values for compatibility; extension specializations are registered in
    /// <see cref="AIModelCatalog"/>.
    /// </summary>
    public sealed class AIModelType
    {
        private static readonly AIModelType[] KnownTypes =
        {
            new AIModelType("ai-model.graphics", "ai_model.type.graphics"),
            new AIModelType("ai-model.programming", "ai_model.type.programming"),
            new AIModelType("ai-model.audio", "ai_model.type.audio"),
            new AIModelType("ai-model.animation", "ai_model.type.animation"),
            new AIModelType("ai-model.game-intelligence", "ai_model.type.game_intelligence")
        };

        private static readonly IReadOnlyDictionary<string, AIModelType> TypesById =
            KnownTypes.ToDictionary(type => type.Id, StringComparer.Ordinal);

        public static IReadOnlyList<AIModelType> All { get; } =
            Array.AsReadOnly(KnownTypes);

        public string Id { get; }
        public string DisplayNameKey { get; }

        public AIModelType(string id, string displayNameKey)
        {
            if (!AIModelCatalog.IsValidIdentifier(id))
                throw new ArgumentException("Specialization ID must be a stable identifier.", nameof(id));
            if (!AIModelCatalog.IsValidIdentifier(displayNameKey))
                throw new ArgumentException("Display key must be a stable localization identifier.", nameof(displayNameKey));

            Id = id;
            DisplayNameKey = displayNameKey;
        }

        public static AIModelType Create(string id, string displayNameKey)
        {
            return new AIModelType(id, displayNameKey);
        }

        public static bool TryGet(string id, out AIModelType modelType)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                modelType = null;
                return false;
            }

            return TypesById.TryGetValue(id, out modelType);
        }
    }
}
