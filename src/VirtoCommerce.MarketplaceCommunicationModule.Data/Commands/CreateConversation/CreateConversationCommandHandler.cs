using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VirtoCommerce.CommunicationModule.Core.Models;
using VirtoCommerce.CommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Models;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceVendorModule.Core.Common;
using VirtoCommerce.MarketplaceVendorModule.Data.Services;
using static VirtoCommerce.MarketplaceCommunicationModule.Core.ModuleConstants;
using CoreModuleConstants = VirtoCommerce.CommunicationModule.Core.ModuleConstants;

namespace VirtoCommerce.MarketplaceCommunicationModule.Data.Commands.CreateConversation;
public class CreateConversationCommandHandler : ICommandHandler<CreateConversationCommand, Conversation>
{
    private readonly ICommunicationUserService _communicationUserService;
    private readonly IConversationService _conversationService;
    private readonly ISellerProductCrudService _sellerProductService;
    private readonly IOfferCrudService _offerCrudService;
    private readonly ISellerOrderCrudService _sellerOrderCrudService;
    private readonly ISellerMessageAccessService _sellerMessageAccessService;

    [Obsolete("Use the constructor with ISellerMessageAccessService: without it, a seller can open conversations about other sellers' products, offers and orders.")]
    public CreateConversationCommandHandler(
        ICommunicationUserService communicationUserService,
        IConversationService conversationService,
        ISellerProductCrudService sellerProductService,
        IOfferCrudService offerCrudService,
        ISellerOrderCrudService sellerOrderCrudService
        )
        : this(communicationUserService, conversationService, sellerProductService, offerCrudService, sellerOrderCrudService, null)
    {
    }

    public CreateConversationCommandHandler(
        ICommunicationUserService communicationUserService,
        IConversationService conversationService,
        ISellerProductCrudService sellerProductService,
        IOfferCrudService offerCrudService,
        ISellerOrderCrudService sellerOrderCrudService,
        ISellerMessageAccessService sellerMessageAccessService
        )
    {
        _communicationUserService = communicationUserService;
        _conversationService = conversationService;
        _sellerProductService = sellerProductService;
        _offerCrudService = offerCrudService;
        _sellerOrderCrudService = sellerOrderCrudService;
        _sellerMessageAccessService = sellerMessageAccessService;
    }

    public virtual async Task<Conversation> Handle(CreateConversationCommand request, CancellationToken cancellationToken)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        // A seller opens conversations only about its own products, offers and orders: the conversation of an item
        // is found by the item alone, so another seller's item would open (or create) that seller's conversation
        if (_sellerMessageAccessService != null && !string.IsNullOrEmpty(request.SellerId) &&
            !string.IsNullOrEmpty(request.EntityId) && !string.IsNullOrEmpty(request.EntityType) &&
            await IsAnotherSellerEntityAsync(request.EntityId, request.EntityType, request.SellerId))
        {
            throw new MessageAccessDeniedException("Unable to open a conversation about another seller's item");
        }

        var sellerCommunicationUserId = string.Empty;
        if (!string.IsNullOrEmpty(request.SellerId))
        {
            sellerCommunicationUserId = (await _communicationUserService.GetOrCreateCommunicationUser(request.SellerId, CoreModuleConstants.CommunicationUserType.Organization))?.Id;
        }

        var userIds = request.UserIds.ToList();
        if (!string.IsNullOrEmpty(sellerCommunicationUserId))
        {
            userIds.Add(sellerCommunicationUserId);
        }

        userIds = userIds.Distinct().ToList();

        string conversationName = request.Name;
        string iconUrl = request.IconUrl;

        if (string.IsNullOrEmpty(conversationName) && !string.IsNullOrEmpty(request.EntityId) && !string.IsNullOrEmpty(request.EntityType))
        {
            (conversationName, iconUrl) = await GetConversationNameByEntity(request.EntityId, request.EntityType);
        }

        var result = await _conversationService.GetOrCreateConversation(userIds, conversationName, iconUrl, request.EntityId, request.EntityType);

        // An existing conversation is returned as it is: a seller gets only one it takes part in
        if (result != null && _sellerMessageAccessService != null &&
            !await _sellerMessageAccessService.CanReadConversationAsync(request.SellerId, result.Id))
        {
            throw new MessageAccessDeniedException("Unable to open a conversation the seller does not take part in");
        }

        return result;
    }

    /// <summary>
    /// Whether the product, offer or order belongs to another seller, or does not exist. Other entity types are not checked.
    /// </summary>
    protected virtual async Task<bool> IsAnotherSellerEntityAsync(string entityId, string entityType, string sellerId)
    {
        string ownerId;
        switch (entityType)
        {
            case EntityType.Product:
                ownerId = (await _sellerProductService.GetAsync([entityId])).FirstOrDefault()?.SellerId;
                break;
            case EntityType.Offer:
                ownerId = (await _offerCrudService.GetAsync([entityId])).FirstOrDefault()?.SellerId;
                break;
            case EntityType.Order:
                ownerId = (await _sellerOrderCrudService.GetByIdsAsync([entityId])).FirstOrDefault()?.SellerId;
                break;
            default:
                return false;
        }

        return ownerId != sellerId;
    }

    protected virtual async Task<(string, string)> GetConversationNameByEntity(string entityId, string entityType)
    {
        string conversationName = string.Empty;
        string iconUrl = null;

        switch (entityType)
        {
            case EntityType.Product:
                var product = (await _sellerProductService.GetAsync([entityId])).FirstOrDefault();
                conversationName = product?.Name;
                iconUrl = product?.ImgSrc;
                break;
            case EntityType.Offer:
                var offer = (await _offerCrudService.GetAsync([entityId])).FirstOrDefault();
                conversationName = offer?.Name;
                iconUrl = offer?.ImgSrc;
                break;
            case EntityType.Order:
                var order = (await _sellerOrderCrudService.GetByIdsAsync([entityId])).FirstOrDefault();
                conversationName = order?.CustomerOrder?.Number;
                iconUrl = order?.CustomerOrder?.Items?.FirstOrDefault()?.ImageUrl;
                break;
        }

        return (conversationName, iconUrl);
    }
}
