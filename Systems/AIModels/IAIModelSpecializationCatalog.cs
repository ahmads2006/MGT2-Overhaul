using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public interface IAIModelSpecializationCatalog
    {
        IReadOnlyList<IAIModelSpecialization> Specializations { get; }
        bool TryGetSpecialization(string specializationId, out IAIModelSpecialization specialization);
        bool TryRegister(IAIModelSpecialization specialization, out string error);
    }
}
