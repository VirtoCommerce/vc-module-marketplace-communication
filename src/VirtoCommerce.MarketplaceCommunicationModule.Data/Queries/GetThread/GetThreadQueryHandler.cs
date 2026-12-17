using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VirtoCommerce.CommunicationModule.Core.Models;
using VirtoCommerce.CommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceVendorModule.Core.Common;

namespace VirtoCommerce.MarketplaceCommunicationModule.Data.Queries.GetThread;
public class GetThreadQueryHandler : IQueryHandler<GetThreadQuery, IList<Message>>
{
    private readonly IMessageService _messageService;
    private readonly ISellerMessageAccessService _sellerMessageAccessService;

    [Obsolete("Use the constructor with ISellerMessageAccessService: without it, a seller gets threads of conversations it does not take part in.")]
    public GetThreadQueryHandler(
        IMessageService messageService
        )
        : this(messageService, null)
    {
    }

    public GetThreadQueryHandler(
        IMessageService messageService,
        ISellerMessageAccessService sellerMessageAccessService
        )
    {
        _messageService = messageService;
        _sellerMessageAccessService = sellerMessageAccessService;
    }

    public virtual async Task<IList<Message>> Handle(GetThreadQuery request, CancellationToken cancellationToken)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (string.IsNullOrEmpty(request.ThreadId))
        {
            throw new ArgumentNullException(nameof(request.ThreadId));
        }

        var result = await _messageService.GetThread(request.ThreadId);

        // A seller gets only messages of conversations it takes part in
        if (_sellerMessageAccessService != null)
        {
            result = await _sellerMessageAccessService.FilterReadableMessagesAsync(request.SellerId, result);
        }

        return result;
    }
}
