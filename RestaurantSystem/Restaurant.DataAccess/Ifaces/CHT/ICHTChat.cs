using Restaurant.Domain.CHT;

namespace Restaurant.DataAccess.Ifaces.CHT;

public interface ICHTChat
{
    // Conversations
    IList<CHT_ConversationListDTO> GetAllConversations();
    CHT_Conversation? GetConversationByCustomer(string customerId);
    CHT_Conversation GetOrCreateConversation(string customerId, string customerName, string recordedBy);

    // Messages
    IList<CHT_MessageDTO> GetMessages(int conversationId);
    CHT_Message SendMessage(int conversationId, MessageSender sender,
        string senderUserId, string senderName, string body, string recordedBy);

    // Status
    void MarkReadByStaff(int conversationId);
    void MarkReadByCustomer(int conversationId);
}
