using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.CHT;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain.CHT;

namespace Restaurant.DataAccess.Managers.CHT;

public class CHTChatManager : BaseDataManager, ICHTChat
{
    public CHTChatManager(IDbContextFactory<RestaurantDbConModel> contextFactory)
        : base(contextFactory) { }

    #region Conversations

    public IList<CHT_ConversationListDTO> GetAllConversations()
    {
        try
        {
            using var db = NewContext();
            return db.CHT_Conversations
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderByDescending(c => c.LastMessageAt)
                .Select(c => new CHT_ConversationListDTO
                {
                    Id                 = c.Id,
                    CustomerId         = c.CustomerId,
                    CustomerName       = c.CustomerName,
                    UnreadByStaff      = c.UnreadByStaff,
                    UnreadByCustomer   = c.UnreadByCustomer,
                    LastMessageAt      = c.LastMessageAt,
                    LastMessagePreview = c.LastMessagePreview
                }).ToList();
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public CHT_Conversation? GetConversationByCustomer(string customerId)
    {
        try
        {
            using var db = NewContext();
            return db.CHT_Conversations
                .FirstOrDefault(c => c.CustomerId == customerId && c.IsActive);
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public CHT_Conversation GetOrCreateConversation(string customerId, string customerName, string recordedBy)
    {
        try
        {
            using var db = NewContext();
            var existing = db.CHT_Conversations
                .FirstOrDefault(c => c.CustomerId == customerId && c.IsActive);

            if (existing is not null) return existing;

            var conv = new CHT_Conversation
            {
                CustomerId         = customerId,
                CustomerName       = customerName,
                LastMessageAt      = DateTime.Now,
                LastMessagePreview = string.Empty,
                IsActive           = true,
                RecordedBy         = recordedBy,
                RecordedOn         = DateTime.Now
            };
            db.CHT_Conversations.Add(conv);
            db.SaveChanges();
            return conv;
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    #endregion

    #region Messages

    public IList<CHT_MessageDTO> GetMessages(int conversationId)
    {
        try
        {
            using var db = NewContext();
            return db.CHT_Messages
                .AsNoTracking()
                .Where(m => m.ConversationId == conversationId && m.IsActive)
                .OrderBy(m => m.RecordedOn)
                .Select(m => new CHT_MessageDTO
                {
                    Id             = m.Id,
                    ConversationId = m.ConversationId,
                    Sender         = m.Sender,
                    SenderName     = m.SenderName,
                    Body           = m.Body,
                    Status         = m.Status,
                    RecordedOn     = m.RecordedOn
                }).ToList();
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public CHT_Message SendMessage(int conversationId, MessageSender sender,
        string senderUserId, string senderName, string body, string recordedBy)
    {
        try
        {
            using var db = NewContext();

            var msg = new CHT_Message
            {
                ConversationId = conversationId,
                Sender         = sender,
                SenderUserId   = senderUserId,
                SenderName     = senderName,
                Body           = body,
                Status         = MessageStatus.Sent,
                IsActive       = true,
                RecordedBy     = recordedBy,
                RecordedOn     = DateTime.Now
            };
            db.CHT_Messages.Add(msg);

            // Update conversation summary
            var conv = db.CHT_Conversations.Find(conversationId);
            if (conv is not null)
            {
                conv.LastMessageAt      = msg.RecordedOn;
                conv.LastMessagePreview = body.Length > 80 ? body[..80] + "…" : body;

                if (sender == MessageSender.Customer)
                    conv.UnreadByStaff++;
                else
                    conv.UnreadByCustomer++;
            }

            db.SaveChanges();
            return msg;
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    #endregion

    #region Status

    public void MarkReadByStaff(int conversationId)
    {
        try
        {
            using var db = NewContext();
            db.CHT_Messages
                .Where(m => m.ConversationId == conversationId
                         && m.Sender == MessageSender.Customer
                         && m.Status == MessageStatus.Sent)
                .ExecuteUpdate(s => s.SetProperty(m => m.Status, MessageStatus.Received));

            var conv = db.CHT_Conversations.Find(conversationId);
            if (conv is not null)
            {
                conv.UnreadByStaff = 0;
                db.SaveChanges();
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public void MarkReadByCustomer(int conversationId)
    {
        try
        {
            using var db = NewContext();
            db.CHT_Messages
                .Where(m => m.ConversationId == conversationId
                         && m.Sender == MessageSender.Staff
                         && m.Status == MessageStatus.Sent)
                .ExecuteUpdate(s => s.SetProperty(m => m.Status, MessageStatus.Received));

            var conv = db.CHT_Conversations.Find(conversationId);
            if (conv is not null)
            {
                conv.UnreadByCustomer = 0;
                db.SaveChanges();
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    #endregion
}
