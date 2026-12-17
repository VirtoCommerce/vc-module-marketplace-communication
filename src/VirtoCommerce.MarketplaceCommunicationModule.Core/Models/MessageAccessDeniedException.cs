using System;

namespace VirtoCommerce.MarketplaceCommunicationModule.Core.Models;

/// <summary>
/// A seller tried to change a message or conversation it has no access to. The marketplace communication API returns 403 Forbidden.
/// </summary>
public class MessageAccessDeniedException : Exception
{
    public MessageAccessDeniedException()
    {
    }

    public MessageAccessDeniedException(string message)
        : base(message)
    {
    }

    public MessageAccessDeniedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
