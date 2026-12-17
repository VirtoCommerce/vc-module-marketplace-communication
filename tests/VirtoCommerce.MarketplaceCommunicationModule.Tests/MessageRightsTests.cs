using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;
using VirtoCommerce.CommunicationModule.Core.Models;
using VirtoCommerce.CommunicationModule.Core.Models.Search;
using VirtoCommerce.CommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Models;
using VirtoCommerce.MarketplaceCommunicationModule.Data.Commands;
using VirtoCommerce.MarketplaceCommunicationModule.Data.Commands.CreateConversation;
using VirtoCommerce.MarketplaceCommunicationModule.Data.Queries;
using VirtoCommerce.MarketplaceCommunicationModule.Data.Queries.GetThread;
using VirtoCommerce.MarketplaceCommunicationModule.Data.Services;
using VirtoCommerce.MarketplaceCommunicationModule.Web.Controllers.Api;
using VirtoCommerce.MarketplaceCommunicationModule.Web.Filters;
using VirtoCommerce.MarketplaceVendorModule.Core.Domains;
using VirtoCommerce.MarketplaceVendorModule.Data.Services;
using VirtoCommerce.OrdersModule.Core.Model;
using Xunit;
using EntityType = VirtoCommerce.MarketplaceCommunicationModule.Core.ModuleConstants.EntityType;
using CoreModuleConstants = VirtoCommerce.CommunicationModule.Core.ModuleConstants;

namespace VirtoCommerce.MarketplaceCommunicationModule.Tests;

/// <summary>
/// A seller reads only conversations it takes part in and changes only its own messages.
/// Requests without a seller (operator or system) are not limited.
/// </summary>
[Trait("Category", "Unit")]
public class MessageRightsTests
{
    private const string SellerA = "seller-a";
    private const string SellerB = "seller-b";
    private const string SellerWithoutUser = "seller-without-user";
    private const string SellerAUser = "seller-a-user";
    private const string SellerBUser = "seller-b-user";
    private const string OperatorUser = "operator-user";
    private const string ConversationOfA = "conversation-of-a";
    private const string ConversationOfB = "conversation-of-b";
    private const string MessageByA = "message-by-a";
    private const string MessageByOperatorToA = "message-by-operator-to-a";
    private const string MessageByB = "message-by-b";

    private readonly Mock<ICommunicationUserService> _communicationUserService = new();
    private readonly Mock<IConversationCrudService> _conversationCrudService = new();
    private readonly Mock<IConversationService> _conversationService = new();
    private readonly Mock<IConversationSearchService> _conversationSearchService = new();
    private readonly Mock<IMessageCrudService> _messageCrudService = new();
    private readonly Mock<IMessageService> _messageService = new();
    private readonly Mock<IMessageSearchService> _messageSearchService = new();

    public MessageRightsTests()
    {
        var users = new Dictionary<string, string> { [SellerA] = SellerAUser, [SellerB] = SellerBUser };
        _communicationUserService
            .Setup(x => x.GetCommunicationUserByUserId(It.IsAny<string>(), CoreModuleConstants.CommunicationUserType.Organization))
            .ReturnsAsync((string userId, string _) => users.TryGetValue(userId, out var id) ? new CommunicationUser { Id = id } : null);
        _communicationUserService
            .Setup(x => x.GetOrCreateCommunicationUser(It.IsAny<string>(), CoreModuleConstants.CommunicationUserType.Organization))
            .ReturnsAsync((string userId, string _) => new CommunicationUser { Id = users.GetValueOrDefault(userId, userId + "-user") });

        var conversations = new[]
        {
            Conversation(ConversationOfA, SellerAUser, OperatorUser),
            Conversation(ConversationOfB, SellerBUser, OperatorUser),
        };
        _conversationCrudService
            .Setup(x => x.GetAsync(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync((IList<string> ids, string _, bool _) => conversations.Where(x => ids.Contains(x.Id)).ToList());
        // Found by entity without its users, as the Communication module does
        _conversationService
            .Setup(x => x.GetConversationByEntity("entity-of-b", "Offer"))
            .ReturnsAsync(new Conversation { Id = ConversationOfB });

        var messages = new[]
        {
            new Message { Id = MessageByA, ConversationId = ConversationOfA, SenderId = SellerAUser },
            new Message { Id = MessageByOperatorToA, ConversationId = ConversationOfA, SenderId = OperatorUser },
            new Message { Id = MessageByB, ConversationId = ConversationOfB, SenderId = SellerBUser },
        };
        _messageCrudService
            .Setup(x => x.GetAsync(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync((IList<string> ids, string _, bool _) => messages.Where(x => ids.Contains(x.Id)).ToList());
        _messageService.Setup(x => x.GetThread(It.IsAny<string>())).ReturnsAsync(messages.ToList());
        _messageSearchService
            .Setup(x => x.SearchAsync(It.IsAny<SearchMessageCriteria>(), It.IsAny<bool>()))
            .ReturnsAsync(new SearchMessageResult { TotalCount = 1, Results = [messages[0]] });
        _conversationSearchService
            .Setup(x => x.SearchAsync(It.IsAny<SearchConversationCriteria>(), It.IsAny<bool>()))
            .ReturnsAsync(new SearchConversationResult());
    }

    [Theory]
    [InlineData(SellerA, ConversationOfA, true)]
    [InlineData(SellerA, ConversationOfB, false)]
    [InlineData(SellerA, "missing-conversation", false)]
    [InlineData(SellerA, null, false)]
    [InlineData(SellerWithoutUser, ConversationOfA, false)]
    [InlineData(null, ConversationOfB, true)]
    [InlineData(null, null, true)]
    public async Task CanReadConversation_OnlyConversationsTheSellerTakesPartIn(string sellerId, string conversationId, bool expected)
    {
        // Arrange
        var service = AccessService();

        // Act
        var result = await service.CanReadConversationAsync(sellerId, conversationId);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(SellerA, new[] { MessageByA }, true)]
    [InlineData(SellerA, new[] { MessageByOperatorToA }, false)]
    [InlineData(SellerA, new[] { MessageByA, MessageByB }, false)]
    [InlineData(SellerWithoutUser, new[] { MessageByA }, false)]
    [InlineData(null, new[] { MessageByA, MessageByB }, true)]
    public async Task AreOwnMessages_OnlyMessagesTheSellerSent(string sellerId, string[] messageIds, bool expected)
    {
        // Arrange
        var service = AccessService();

        // Act
        var result = await service.AreOwnMessagesAsync(sellerId, messageIds);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(SellerA, MessageByOperatorToA, true)]
    [InlineData(SellerA, MessageByB, false)]
    [InlineData(null, MessageByB, true)]
    public async Task GetMessage_OnlyMessagesOfConversationsTheSellerTakesPartIn(string sellerId, string messageId, bool found)
    {
        // Arrange
        var handler = new GetMessageQueryHandler(_messageCrudService.Object, AccessService());
        var query = new GetMessageQuery { MessageId = messageId, SellerId = sellerId };

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        Assert.Equal(found, result != null);
    }

    [Fact]
    public async Task GetThread_Seller_GetsOnlyMessagesOfItsConversations()
    {
        // Arrange
        var handler = new GetThreadQueryHandler(_messageService.Object, AccessService());
        var query = new GetThreadQuery { ThreadId = MessageByA, SellerId = SellerA };

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        Assert.Equal([MessageByA, MessageByOperatorToA], result.Select(x => x.Id));
    }

    [Theory]
    [InlineData(SellerA, false)]
    [InlineData(SellerB, true)]
    [InlineData(null, true)]
    public async Task GetConversationByEntity_OnlyConversationsTheSellerTakesPartIn(string sellerId, bool found)
    {
        // Arrange
        var handler = new GetConversationQueryHandler(_conversationService.Object, _conversationCrudService.Object, AccessService());
        var query = new GetConversationQuery { EntityId = "entity-of-b", EntityType = "Offer", SellerId = sellerId };

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        Assert.Equal(found, result != null);
    }

    [Theory]
    [InlineData(SellerA, ConversationOfB, false)]
    [InlineData(SellerA, null, false)]
    [InlineData(SellerA, ConversationOfA, true)]
    [InlineData(null, null, true)]
    public async Task SearchMessages_SellerSearchesOnlyInItsConversations(string sellerId, string conversationId, bool searched)
    {
        // Arrange
        var handler = new SearchMessagesQueryHandler(_messageSearchService.Object, _conversationService.Object, _communicationUserService.Object, AccessService());
        var query = new SearchMessagesQuery { ConversationId = conversationId, SellerId = sellerId, Take = 10 };

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        Assert.Equal(searched ? 1 : 0, result.TotalCount);
        _messageSearchService.Verify(x => x.SearchAsync(It.IsAny<SearchMessageCriteria>(), It.IsAny<bool>()), searched ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task SearchConversations_Seller_SearchesOnlyByItsOwnUser()
    {
        // Arrange
        var handler = new SearchConversationsQueryHandler(_communicationUserService.Object, _conversationSearchService.Object);
        var query = new SearchConversationsQuery { UserIds = [SellerBUser, OperatorUser], SellerId = SellerA };

        // Act
        await handler.Handle(query, CancellationToken.None);

        // Assert
        _conversationSearchService.Verify(x => x.SearchAsync(It.Is<SearchConversationCriteria>(c => c.UserIds.SequenceEqual(new[] { SellerAUser })), It.IsAny<bool>()));
    }

    [Fact]
    public async Task SearchConversations_Operator_KeepsTheUsersOfTheRequest()
    {
        // Arrange
        var handler = new SearchConversationsQueryHandler(_communicationUserService.Object, _conversationSearchService.Object);
        var query = new SearchConversationsQuery { UserIds = [OperatorUser] };

        // Act
        await handler.Handle(query, CancellationToken.None);

        // Assert
        _conversationSearchService.Verify(x => x.SearchAsync(It.Is<SearchConversationCriteria>(c => c.UserIds.SequenceEqual(new[] { OperatorUser })), It.IsAny<bool>()));
    }

    [Theory]
    [InlineData(SellerA, MessageByOperatorToA)]
    [InlineData(SellerA, MessageByB)]
    public async Task UpdateMessage_OfAnotherUser_IsDeniedAndNotSaved(string sellerId, string messageId)
    {
        // Arrange
        var handler = new UpdateMessageCommandHandler(_messageCrudService.Object, _messageService.Object, AccessService());
        var command = new UpdateMessageCommand { MessageId = messageId, Content = "changed", SellerId = sellerId };

        // Act
        var exception = await Record.ExceptionAsync(() => handler.Handle(command, CancellationToken.None));

        // Assert
        Assert.IsType<MessageAccessDeniedException>(exception);
        _messageService.Verify(x => x.UpdateMessage(It.IsAny<Message>()), Times.Never);
    }

    [Theory]
    [InlineData(SellerA, MessageByA)]
    [InlineData(null, MessageByB)]
    public async Task UpdateMessage_OwnMessageOrOperator_IsSaved(string sellerId, string messageId)
    {
        // Arrange
        var handler = new UpdateMessageCommandHandler(_messageCrudService.Object, _messageService.Object, AccessService());
        var command = new UpdateMessageCommand { MessageId = messageId, Content = "changed", SellerId = sellerId };

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        _messageService.Verify(x => x.UpdateMessage(It.Is<Message>(m => m.Id == messageId && m.Content == "changed")), Times.Once);
    }

    [Fact]
    public async Task DeleteMessages_WithOneOfAnotherUser_DeletesNothing()
    {
        // Arrange
        var handler = new DeleteMessageCommandHandler(_messageService.Object, AccessService());
        var command = new DeleteMessageCommand { MessageIds = [MessageByA, MessageByOperatorToA], SellerId = SellerA };

        // Act
        var exception = await Record.ExceptionAsync(() => handler.Handle(command, CancellationToken.None));

        // Assert
        Assert.IsType<MessageAccessDeniedException>(exception);
        _messageService.Verify(x => x.DeleteMessage(It.IsAny<IList<string>>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task DeleteMessages_Own_AreDeleted()
    {
        // Arrange
        var handler = new DeleteMessageCommandHandler(_messageService.Object, AccessService());
        var command = new DeleteMessageCommand { MessageIds = [MessageByA], SellerId = SellerA };

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        _messageService.Verify(x => x.DeleteMessage(It.Is<IList<string>>(ids => ids.SequenceEqual(new[] { MessageByA })), false), Times.Once);
    }

    [Theory]
    [InlineData(MessageByB, null)]
    [InlineData(MessageByOperatorToA, OperatorUser)]
    public async Task MarkAsRead_InAnotherConversationOrForAnotherUser_IsDenied(string messageId, string recipientId)
    {
        // Arrange
        var handler = new MarkMessageAsReadCommandHandler(_communicationUserService.Object, _messageService.Object, AccessService());
        var command = new MarkMessageAsReadCommand { MessageId = messageId, RecipientId = recipientId, SellerId = SellerA };

        // Act
        var exception = await Record.ExceptionAsync(() => handler.Handle(command, CancellationToken.None));

        // Assert
        Assert.IsType<MessageAccessDeniedException>(exception);
        _messageService.Verify(x => x.SetMessageReadStatus(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()), Times.Never);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(SellerAUser)]
    public async Task MarkAsRead_InOwnConversationForItself_IsSaved(string recipientId)
    {
        // Arrange
        var handler = new MarkMessageAsReadCommandHandler(_communicationUserService.Object, _messageService.Object, AccessService());
        var command = new MarkMessageAsReadCommand { MessageId = MessageByOperatorToA, RecipientId = recipientId, SellerId = SellerA };

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        _messageService.Verify(x => x.SetMessageReadStatus(MessageByOperatorToA, SellerAUser, false), Times.Once);
    }

    [Theory]
    [InlineData(MessageByB, null)]
    [InlineData(MessageByOperatorToA, OperatorUser)]
    public async Task SendReaction_InAnotherConversationOrAsAnotherUser_IsDenied(string messageId, string reactorId)
    {
        // Arrange
        var handler = new SendReactionCommandHandler(_communicationUserService.Object, _messageService.Object, AccessService());
        var command = new SendReactionCommand { MessageId = messageId, ReactorId = reactorId, Reaction = "+1", SellerId = SellerA };

        // Act
        var exception = await Record.ExceptionAsync(() => handler.Handle(command, CancellationToken.None));

        // Assert
        Assert.IsType<MessageAccessDeniedException>(exception);
        _messageService.Verify(x => x.SetMessageReaction(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task SendReaction_Operator_IsNotLimited()
    {
        // Arrange
        var handler = new SendReactionCommandHandler(_communicationUserService.Object, _messageService.Object, AccessService());
        var command = new SendReactionCommand { MessageId = MessageByB, ReactorId = OperatorUser, Reaction = "+1" };

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        _messageService.Verify(x => x.SetMessageReaction(MessageByB, OperatorUser, "+1"), Times.Once);
    }

    [Theory]
    [InlineData(SellerA, EntityType.Product, "product-of-b", false)]
    [InlineData(SellerA, EntityType.Offer, "offer-of-b", false)]
    [InlineData(SellerA, EntityType.Order, "order-of-b", false)]
    [InlineData(SellerA, EntityType.Offer, "missing-offer", false)]
    [InlineData(SellerB, EntityType.Product, "product-of-b", true)]
    [InlineData(SellerB, EntityType.Offer, "offer-of-b", true)]
    [InlineData(SellerB, EntityType.Order, "order-of-b", true)]
    [InlineData(null, EntityType.Order, "order-of-b", true)]
    public async Task CreateConversation_AboutAnItem_OnlyTheItemSellerOrOperator(string sellerId, string entityType, string entityId, bool allowed)
    {
        // Arrange
        var handler = CreateConversationHandler(Conversation(ConversationOfB, SellerBUser, OperatorUser));
        var command = new CreateConversationCommand { UserIds = [OperatorUser], EntityId = entityId, EntityType = entityType, SellerId = sellerId };

        // Act
        var exception = await Record.ExceptionAsync(() => handler.Handle(command, CancellationToken.None));

        // Assert
        if (allowed)
        {
            Assert.Null(exception);
        }
        else
        {
            Assert.IsType<MessageAccessDeniedException>(exception);
            _conversationService.Verify(x => x.GetOrCreateConversation(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }
    }

    [Fact]
    public async Task CreateConversation_ExistingConversationWithoutTheSeller_IsDenied()
    {
        // Arrange: an entity type that is not checked, whose conversation seller A does not take part in
        var handler = CreateConversationHandler(Conversation(ConversationOfB, SellerBUser, OperatorUser));
        var command = new CreateConversationCommand { UserIds = [OperatorUser], EntityId = "quote-of-b", EntityType = "QuoteRequest", SellerId = SellerA };

        // Act
        var exception = await Record.ExceptionAsync(() => handler.Handle(command, CancellationToken.None));

        // Assert
        Assert.IsType<MessageAccessDeniedException>(exception);
    }

    [Fact]
    public void ExceptionFilter_AccessDenied_Returns403()
    {
        // Arrange
        var filter = new CommunicationApiExceptionFilter();
        var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(),
            new ControllerActionDescriptor { ControllerTypeInfo = typeof(VcmpMessageController).GetTypeInfo() });
        var context = new ExceptionContext(actionContext, []) { Exception = new MessageAccessDeniedException("Unable to edit a message of another user") };

        // Act
        filter.OnException(context);

        // Assert
        var result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
        Assert.True(context.ExceptionHandled);
    }

    private CreateConversationCommandHandler CreateConversationHandler(Conversation existing)
    {
        // Seller B has one product, one offer and one order
        var products = new Mock<ISellerProductCrudService>();
        products.Setup(x => x.GetAsync(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync((IList<string> ids, string _, bool _) => ids.Contains("product-of-b") ? [new SellerProduct { Id = "product-of-b", SellerId = SellerB }] : []);
        var offers = new Mock<IOfferCrudService>();
        offers.Setup(x => x.GetAsync(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync((IList<string> ids, string _, bool _) => ids.Contains("offer-of-b") ? [new Offer { Id = "offer-of-b", SellerId = SellerB }] : []);
        var orders = new Mock<ISellerOrderCrudService>();
        orders.Setup(x => x.GetByIdsAsync(It.IsAny<string[]>()))
            .ReturnsAsync((string[] ids) => ids.Contains("order-of-b") ? [SellerOrder.FromOrder(new CustomerOrder { Id = "order-of-b", EmployeeId = SellerB })] : []);
        _conversationService
            .Setup(x => x.GetOrCreateConversation(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(existing);

        return new CreateConversationCommandHandler(_communicationUserService.Object, _conversationService.Object,
            products.Object, offers.Object, orders.Object, AccessService());
    }

    private SellerMessageAccessService AccessService() =>
        new(_communicationUserService.Object, _conversationCrudService.Object, _messageCrudService.Object);

    private static Conversation Conversation(string id, params string[] userIds) =>
        new() { Id = id, Users = userIds.Select(x => new ConversationUser { ConversationId = id, UserId = x }).ToList() };
}
