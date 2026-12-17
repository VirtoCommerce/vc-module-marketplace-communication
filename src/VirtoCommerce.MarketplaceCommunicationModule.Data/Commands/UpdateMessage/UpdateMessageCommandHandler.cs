using System;
using System.Threading;
using System.Threading.Tasks;
using VirtoCommerce.CommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Models;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceVendorModule.Core.Common;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.MarketplaceCommunicationModule.Data.Commands;
public class UpdateMessageCommandHandler : ICommandHandler<UpdateMessageCommand>
{
    private readonly IMessageCrudService _messageCrudService;
    private readonly IMessageService _messageService;
    private readonly ISellerMessageAccessService _sellerMessageAccessService;

    [Obsolete("Use the constructor with ISellerMessageAccessService: without it, a seller can edit messages of other users.")]
    public UpdateMessageCommandHandler(
        IMessageCrudService messageCrudService,
        IMessageService messageService
        )
        : this(messageCrudService, messageService, null)
    {
    }

    public UpdateMessageCommandHandler(
        IMessageCrudService messageCrudService,
        IMessageService messageService,
        ISellerMessageAccessService sellerMessageAccessService
        )
    {
        _messageCrudService = messageCrudService;
        _messageService = messageService;
        _sellerMessageAccessService = sellerMessageAccessService;
    }

    public virtual async Task Handle(UpdateMessageCommand request, CancellationToken cancellationToken)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (string.IsNullOrEmpty(request.MessageId))
        {
            throw new ArgumentNullException(nameof(request.MessageId));
        }

        var message = await _messageCrudService.GetByIdAsync(request.MessageId);

        if (message == null)
        {
            throw new InvalidOperationException($"Message with id {request.MessageId} not found");
        }

        // A seller edits only its own messages
        if (_sellerMessageAccessService != null &&
            !await _sellerMessageAccessService.AreOwnMessagesAsync(request.SellerId, [message.Id]))
        {
            throw new MessageAccessDeniedException("Unable to edit a message of another user");
        }

        message.Content = request.Content;
        if (request.Attachments != null)
        {
            message.Attachments = request.Attachments;
        }

        await _messageService.UpdateMessage(message);
    }
}
