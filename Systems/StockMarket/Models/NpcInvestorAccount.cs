using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;

namespace MGT2_OverhaulMod.Systems.StockMarket.Models
{
    /// <summary>
    /// Persisted NPC trading profile and finite cash balance.
    /// </summary>
    public sealed class NpcInvestorAccount
    {
        public int InvestorId { get; set; }
        public string Name { get; set; } = string.Empty;
        public NpcInvestorBehavior Behavior { get; set; }
        public long CashBalance { get; set; }
    }
}
