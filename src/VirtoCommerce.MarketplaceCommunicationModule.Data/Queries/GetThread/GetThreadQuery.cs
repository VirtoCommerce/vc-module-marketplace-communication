using System.Collections.Generic;
using VirtoCommerce.CommunicationModule.Core.Models;
using VirtoCommerce.MarketplaceVendorModule.Core.Common;
using VirtoCommerce.MarketplaceVendorModule.Core.Domains;

namespace VirtoCommerce.MarketplaceCommunicationModule.Data.Queries.GetThread;
public class GetThreadQuery : IQuery<IList<Message>>, IHasSellerId
{
    public string SellerId { get; set; }

    public string SellerName { get; set; }

    public string ThreadId { get; set; }
}
