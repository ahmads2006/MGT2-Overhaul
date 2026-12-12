using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.Storefront;
using StorefrontInstance = MGT2_OverhaulMod.Systems.Storefront.Models.Storefront;

namespace MGT2_OverhaulMod.Systems.StockMarket.Valuation
{
    /// <summary>
    /// Abstraction for querying digital storefront platform assets associated with a company.
    /// Enables calculating the digital platform asset value component of company valuation.
    /// </summary>
    public interface IStorefrontDataProvider
    {
        /// <summary>
        /// Returns all storefront instances owned by the given company/developer ID.
        /// </summary>
        IEnumerable<StorefrontInstance> GetStorefrontsForCompany(int companyId);
    }

    /// <summary>
    /// Production adapter linking <see cref="StorefrontManager"/> to <see cref="IStorefrontDataProvider"/>.
    /// Resolves storefront ownership via group association (<see cref="MGT2_OverhaulMod.Systems.Storefront.Models.StorefrontGroup.OwnerDeveloperId"/>).
    /// </summary>
    public sealed class StorefrontManagerAdapter : IStorefrontDataProvider
    {
        private readonly StorefrontManager _manager;

        public StorefrontManagerAdapter(StorefrontManager manager)
        {
            _manager = manager;
        }

        /// <inheritdoc />
        public IEnumerable<StorefrontInstance> GetStorefrontsForCompany(int companyId)
        {
            if (_manager == null)
                return Enumerable.Empty<StorefrontInstance>();

            var ownedGroupIds = new HashSet<string>();
            var allGroups = _manager.GetAllGroups();
            if (allGroups != null)
            {
                foreach (var group in allGroups)
                {
                    if (group != null && group.OwnerDeveloperId == companyId)
                    {
                        ownedGroupIds.Add(group.Id);
                    }
                }
            }

            var allStorefronts = _manager.GetAllStorefronts();
            if (allStorefronts == null)
                return Enumerable.Empty<StorefrontInstance>();

            var results = new List<StorefrontInstance>();
            foreach (var sf in allStorefronts)
            {
                if (sf != null && ownedGroupIds.Contains(sf.GroupId))
                {
                    results.Add(sf);
                }
            }

            return results;
        }
    }
}

