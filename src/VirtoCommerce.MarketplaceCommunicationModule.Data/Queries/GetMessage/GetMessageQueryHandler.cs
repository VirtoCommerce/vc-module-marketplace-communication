using System;
using System.Threading;
using System.Threading.Tasks;
using VirtoCommerce.CommunicationModule.Core.Models;
using VirtoCommerce.CommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceVendorModule.Core.Common;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.MarketplaceCommunicationModule.Data.Queries;
public class GetMessageQueryHandler : IQueryHandler<GetMessageQuery, Message>
{
    private readonly IMessageCrudService _messageCrudService;
    private readonly ISellerMessageAccessService _sellerMessageAccessService;

    [Obsolete("Use the constructor with ISellerMessageAccessService: without it, a seller gets messages of conversations it does not take part in.")]
    public GetMessageQueryHandler(
        IMessageCrudService messageCrudService
        )
        : this(messageCrudService, null)
    {
    }

    public GetMessageQueryHandler(
        IMessageCrudService messageCrudService,
        ISellerMessageAccessService sellerMessageAccessService
        )
    {
        _messageCrudService = messageCrudService;
        _sellerMessageAccessService = sellerMessageAccessService;
    }

    public virtual async Task<Message> Handle(GetMessageQuery request, CancellationToken cancellationToken)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (string.IsNullOrEmpty(request.MessageId))
        {
            throw new ArgumentNullException(nameof(request.MessageId));
        }

        var result = await _messageCrudService.GetByIdAsync(request.MessageId);

        // A seller gets only messages of conversations it takes part in
        if (result != null && _sellerMessageAccessService != null &&
            !await _sellerMessageAccessService.CanReadConversationAsync(request.SellerId, result.ConversationId))
        {
            return null;
        }

        return result;
    }
}
