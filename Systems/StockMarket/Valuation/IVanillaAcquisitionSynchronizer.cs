namespace MGT2_OverhaulMod.Systems.StockMarket.Valuation
{
    /// <summary>
    /// Optional bridge for synchronizing player-owned acquisitions with vanilla publisher ownership.
    /// </summary>
    public interface IVanillaAcquisitionSynchronizer
    {
        bool TrySetPlayerCompanyOwner(int companyId, int playerOwnerId, out string errorReason);
    }
}
