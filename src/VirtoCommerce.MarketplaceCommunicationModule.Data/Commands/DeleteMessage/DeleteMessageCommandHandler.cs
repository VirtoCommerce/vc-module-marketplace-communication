using System;
using System.Threading;
using System.Threading.Tasks;
using VirtoCommerce.CommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Models;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceVendorModule.Core.Common;

namespace VirtoCommerce.MarketplaceCommunicationModule.Data.Commands;
public class DeleteMessageCommandHandler : ICommandHandler<DeleteMessageCommand>
{
    private readonly IMessageService _messageService;
    private readonly ISellerMessageAccessService _sellerMessageAccessService;

    [Obsolete("Use the constructor with ISellerMessageAccessService: without it, a seller can delete messages of other users.")]
    public DeleteMessageCommandHandler(
        IMessageService messageService
        )
        : this(messageService, null)
    {
    }

    public DeleteMessageCommandHandler(
        IMessageService messageService,
        ISellerMessageAccessService sellerMessageAccessService
        )
    {
        _messageService = messageService;
        _sellerMessageAccessService = sellerMessageAccessService;
    }

    public virtual async Task Handle(DeleteMessageCommand request, CancellationToken cancellationToken)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (request.MessageIds == null || request.MessageIds.Length == 0)
        {
            throw new ArgumentException(nameof(request.MessageIds));
        }

        // A seller deletes only its own messages, and nothing when one of them is not
        if (_sellerMessageAccessService != null &&
            !await _sellerMessageAccessService.AreOwnMessagesAsync(request.SellerId, request.MessageIds))
        {
            throw new MessageAccessDeniedException("Unable to delete a message of another user");
        }

        await _messageService.DeleteMessage(request.MessageIds, false);
    }
}
