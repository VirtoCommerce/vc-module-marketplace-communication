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
public class SendReactionCommandHandler : ICommandHandler<SendReactionCommand, Message>
{
    private readonly ICommunicationUserService _communicationUserService;
    private readonly IMessageService _messageService;
    private readonly ISellerMessageAccessService _sellerMessageAccessService;

    [Obsolete("Use the constructor with ISellerMessageAccessService: without it, a seller can react to messages as another user or in conversations it does not take part in.")]
    public SendReactionCommandHandler(
        ICommunicationUserService communicationUserService,
        IMessageService messageService
        )
        : this(communicationUserService, messageService, null)
    {
    }

    public SendReactionCommandHandler(
        ICommunicationUserService communicationUserService,
        IMessageService messageService,
        ISellerMessageAccessService sellerMessageAccessService
        )
    {
        _communicationUserService = communicationUserService;
        _messageService = messageService;
        _sellerMessageAccessService = sellerMessageAccessService;
    }

    public virtual async Task<Message> Handle(SendReactionCommand request, CancellationToken cancellationToken)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (string.IsNullOrEmpty(request.MessageId))
        {
            throw new ArgumentNullException(nameof(request.MessageId));
        }

        var reactorId = request.ReactorId;

        if (string.IsNullOrEmpty(reactorId))
        {
            var reactor = await _communicationUserService.GetCommunicationUserByUserId(request.SellerId, CoreModuleConstants.CommunicationUserType.Organization);
            if (reactor == null)
            {
                throw new InvalidOperationException($"Communication user for Seller with id {request.SellerId} not found");
            }
            reactorId = reactor.Id;
        }

        // A seller reacts to messages only in conversations it takes part in, and only as itself
        if (_sellerMessageAccessService != null && !string.IsNullOrEmpty(request.SellerId) &&
            (reactorId != await _sellerMessageAccessService.GetSellerCommunicationUserIdAsync(request.SellerId) ||
             !await _sellerMessageAccessService.CanReadMessageAsync(request.SellerId, request.MessageId)))
        {
            throw new MessageAccessDeniedException("Unable to react to this message");
        }

        var message = await _messageService.SetMessageReaction(request.MessageId, reactorId, request.Reaction);

        return message;
    }
}
