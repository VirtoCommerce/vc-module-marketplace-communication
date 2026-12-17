using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VirtoCommerce.CommunicationModule.Core.Models;
using VirtoCommerce.CommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Services;
using VirtoCommerce.Platform.Core.Common;
using CoreModuleConstants = VirtoCommerce.CommunicationModule.Core.ModuleConstants;

namespace VirtoCommerce.MarketplaceCommunicationModule.Data.Services;

public class SellerMessageAccessService : ISellerMessageAccessService
{
    private readonly ICommunicationUserService _communicationUserService;
    private readonly IConversationCrudService _conversationCrudService;
    private readonly IMessageCrudService _messageCrudService;

    public SellerMessageAccessService(
        ICommunicationUserService communicationUserService,
        IConversationCrudService conversationCrudService,
        IMessageCrudService messageCrudService)
    {
        _communicationUserService = communicationUserService;
        _conversationCrudService = conversationCrudService;
        _messageCrudService = messageCrudService;
    }

    public virtual async Task<string> GetSellerCommunicationUserIdAsync(string sellerId)
    {
        if (string.IsNullOrEmpty(sellerId))
        {
            return null;
        }

        // Look up without creating: a seller with no communication user takes part in no conversation
        return (await _communicationUserService.GetCommunicationUserByUserId(sellerId, CoreModuleConstants.CommunicationUserType.Organization))?.Id;
    }

    public virtual async Task<bool> CanReadConversationAsync(string sellerId, string conversationId)
    {
        if (string.IsNullOrEmpty(sellerId))
        {
            return true;
        }

        return (await GetReadableConversationIdsAsync(sellerId, [conversationId])).Count > 0;
    }

    public virtual async Task<bool> CanReadMessageAsync(string sellerId, string messageId)
    {
        if (string.IsNullOrEmpty(sellerId))
        {
            return true;
        }

        if (string.IsNullOrEmpty(messageId))
        {
            return false;
        }

        var message = (await _messageCrudService.GetNoCloneAsync([messageId])).FirstOrDefault();

        return message != null && await CanReadConversationAsync(sellerId, message.ConversationId);
    }

    public virtual async Task<IList<Message>> FilterReadableMessagesAsync(string sellerId, IList<Message> messages)
    {
        if (string.IsNullOrEmpty(sellerId) || messages == null)
        {
            return messages;
        }

        var readableConversationIds = await GetReadableConversationIdsAsync(sellerId, messages.Select(x => x?.ConversationId).ToList());

        return messages.Where(x => x != null && readableConversationIds.Contains(x.ConversationId)).ToList();
    }

    public virtual async Task<bool> AreOwnMessagesAsync(string sellerId, IList<string> messageIds)
    {
        if (string.IsNullOrEmpty(sellerId))
        {
            return true;
        }

        var ids = (messageIds ?? []).Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
        if (ids.Count == 0)
        {
            return true;
        }

        var sellerUserId = await GetSellerCommunicationUserIdAsync(sellerId);
        var messages = await _messageCrudService.GetNoCloneAsync(ids);

        return messages.All(x => sellerUserId != null && x.SenderId == sellerUserId);
    }

    protected virtual async Task<HashSet<string>> GetReadableConversationIdsAsync(string sellerId, IList<string> conversationIds)
    {
        var result = new HashSet<string>();

        var ids = conversationIds.Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
        var sellerUserId = await GetSellerCommunicationUserIdAsync(sellerId);
        if (ids.Count == 0 || sellerUserId == null)
        {
            return result;
        }

        // Loaded by id, so that the conversation users are loaded too
        var conversations = await _conversationCrudService.GetNoCloneAsync(ids);
        result.UnionWith(conversations
            .Where(x => x.Users?.Any(u => u.UserId == sellerUserId) == true)
            .Select(x => x.Id));

        return result;
    }
}
