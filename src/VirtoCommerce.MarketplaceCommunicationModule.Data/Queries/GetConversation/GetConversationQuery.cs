using VirtoCommerce.CommunicationModule.Core.Models;
using VirtoCommerce.MarketplaceVendorModule.Core.Common;
using VirtoCommerce.MarketplaceVendorModule.Core.Domains;

namespace VirtoCommerce.MarketplaceCommunicationModule.Data.Queries;
public class GetConversationQuery : IQuery<Conversation>, IHasSellerId
{
    public string SellerId { get; set; }

    public string SellerName { get; set; }

    public string ConversationId { get; set; }
    public string EntityId { get; set; }
    public string EntityType { get; set; }
}
