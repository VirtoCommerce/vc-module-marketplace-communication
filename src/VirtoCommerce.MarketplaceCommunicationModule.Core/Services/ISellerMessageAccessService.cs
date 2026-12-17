using System.Collections.Generic;
using System.Threading.Tasks;
using VirtoCommerce.CommunicationModule.Core.Models;

namespace VirtoCommerce.MarketplaceCommunicationModule.Core.Services;

/// <summary>
/// Limits what a seller sees and changes in the messenger: a seller reads only conversations it takes part in,
/// and changes only its own messages. Requests without a seller (operator or system) are not limited:
/// every method allows them.
/// </summary>
public interface ISellerMessageAccessService
{
    /// <summary>
    /// The seller's communication user id, or null when the seller has none yet.
    /// </summary>
    Task<string> GetSellerCommunicationUserIdAsync(string sellerId);

    /// <summary>
    /// Whether the seller takes part in the conversation. False for a conversation that does not exist.
    /// </summary>
    Task<bool> CanReadConversationAsync(string sellerId, string conversationId);

    /// <summary>
    /// Whether the message belongs to a conversation the seller takes part in. False for a message that does not exist.
    /// </summary>
    Task<bool> CanReadMessageAsync(string sellerId, string messageId);

    /// <summary>
    /// The messages of the given list that the seller may read: those of conversations it takes part in.
    /// </summary>
    Task<IList<Message>> FilterReadableMessagesAsync(string sellerId, IList<Message> messages);

    /// <summary>
    /// Whether all the given messages that exist were sent by the seller.
    /// </summary>
    Task<bool> AreOwnMessagesAsync(string sellerId, IList<string> messageIds);
}
