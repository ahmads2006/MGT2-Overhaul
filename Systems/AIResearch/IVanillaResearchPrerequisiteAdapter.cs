using MGT2_OverhaulMod.Systems.AIResearch.Models;

namespace MGT2_OverhaulMod.Systems.AIResearch
{
    public interface IVanillaResearchPrerequisiteAdapter
    {
        VanillaUnlockStatus GetUnlockStatus(int vanillaUnlockId, out string reason);
        bool TryGetCurrentDate(out ResearchDate currentDate);
    }
}
