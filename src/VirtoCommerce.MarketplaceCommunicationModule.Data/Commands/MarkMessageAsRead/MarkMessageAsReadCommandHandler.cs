using System;
using System.Threading;
using System.Threading.Tasks;
using VirtoCommerce.CommunicationModule.Core.Models;
using VirtoCommerce.CommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Models;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceVendorModule.Core.Common;
using CoreModuleConstants = VirtoCommerce.CommunicationModule.Core.ModuleConstants;

namespace VirtoCommerce.MarketplaceCommunicationModule.Data.Commands;
public class MarkMessageAsReadCommandHandler : ICommandHandler<MarkMessageAsReadCommand, Message>
{
    private readonly ICommunicationUserService _communicationUserService;
    private readonly IMessageService _messageService;
    private readonly ISellerMessageAccessService _sellerMessageAccessService;

    [Obsolete("Use the constructor with ISellerMessageAccessService: without it, a seller can change the read status of messages of other users.")]
    public MarkMessageAsReadCommandHandler(
        ICommunicationUserService communicationUserService,
        IMessageService messageService
        )
        : this(communicationUserService, messageService, null)
    {
    }

    public MarkMessageAsReadCommandHandler(
        ICommunicationUserService communicationUserService,
        IMessageService messageService,
        ISellerMessageAccessService sellerMessageAccessService
        )
    {
        _communicationUserService = communicationUserService;
        _messageService = messageService;
        _sellerMessageAccessService = sellerMessageAccessService;
    }
    public virtual async Task<Message> Handle(MarkMessageAsReadCommand request, CancellationToken cancellationToken)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (string.IsNullOrEmpty(request.MessageId))
        {
            throw new ArgumentNullException(nameof(request.MessageId));
        }

        var recipientId = request.RecipientId;

        if (string.IsNullOrEmpty(recipientId))
        {
            var recipient = await _communicationUserService.GetCommunicationUserByUserId(request.SellerId, CoreModuleConstants.CommunicationUserType.Organization);
            if (recipient == null)
            {
                throw new InvalidOperationException($"Communication user for Seller with id {request.SellerId} not found");
            }
            recipientId = recipient.Id;
        }

        // A seller marks messages only in conversations it takes part in, and only for itself
        if (_sellerMessageAccessService != null && !string.IsNullOrEmpty(request.SellerId) &&
            (recipientId != await _sellerMessageAccessService.GetSellerCommunicationUserIdAsync(request.SellerId) ||
             !await _sellerMessageAccessService.CanReadMessageAsync(request.SellerId, request.MessageId)))
        {
            throw new MessageAccessDeniedException("Unable to change the read status of this message");
        }

        var message = await _messageService.SetMessageReadStatus(request.MessageId, recipientId, request.NotRead);

        return message;
    }
}
