using MGT2_OverhaulMod.Systems.AIResearch.Departments;

namespace MGT2_OverhaulMod.Systems.AIResearch.UI
{
    public enum AIResearchUIRoute
    {
        Vanilla,
        CustomAIResearch,
        BlockedInvalidIdentity
    }

    public static class AIResearchUIRouter
    {
        public static AIResearchUIRoute Resolve(
            AIResearchDepartmentManager departments,
            int roomId,
            int physicalRoomType)
        {
            if (departments == null)
                return AIResearchUIRoute.Vanilla;

            switch (departments.ResolveIdentity(roomId, physicalRoomType, out _, out _))
            {
                case DepartmentIdentityResolution.Valid:
                    return AIResearchUIRoute.CustomAIResearch;
                case DepartmentIdentityResolution.Invalid:
                    return AIResearchUIRoute.BlockedInvalidIdentity;
                default:
                    return AIResearchUIRoute.Vanilla;
            }
        }
    }
}
