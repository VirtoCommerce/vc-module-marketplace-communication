using System;
using System.Threading;
using System.Threading.Tasks;
using VirtoCommerce.CommunicationModule.Core.Models;
using VirtoCommerce.CommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceVendorModule.Core.Common;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.MarketplaceCommunicationModule.Data.Queries;
public class GetConversationQueryHandler : IQueryHandler<GetConversationQuery, Conversation>
{
    private readonly IConversationService _conversationService;
    private readonly IConversationCrudService _conversationCrudService;
    private readonly ISellerMessageAccessService _sellerMessageAccessService;

    [Obsolete("Use the constructor with ISellerMessageAccessService: without it, a seller gets conversations it does not take part in.")]
    public GetConversationQueryHandler(
        IConversationService conversationService,
        IConversationCrudService conversationCrudService
        )
        : this(conversationService, conversationCrudService, null)
    {
    }

    public GetConversationQueryHandler(
        IConversationService conversationService,
        IConversationCrudService conversationCrudService,
        ISellerMessageAccessService sellerMessageAccessService
        )
    {
        _conversationService = conversationService;
        _conversationCrudService = conversationCrudService;
        _sellerMessageAccessService = sellerMessageAccessService;
    }

    public virtual async Task<Conversation> Handle(GetConversationQuery request, CancellationToken cancellationToken)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        Conversation result = null;

        if (!string.IsNullOrEmpty(request.ConversationId))
        {
            result = await _conversationCrudService.GetByIdAsync(request.ConversationId);
        }
        else if (!string.IsNullOrEmpty(request.EntityId) && !string.IsNullOrEmpty(request.EntityType))
        {
            result = await _conversationService.GetConversationByEntity(request.EntityId, request.EntityType);
        }

        // A seller gets only conversations it takes part in
        if (result != null && _sellerMessageAccessService != null &&
            !await _sellerMessageAccessService.CanReadConversationAsync(request.SellerId, result.Id))
        {
            return null;
        }

        return result;
    }
}
