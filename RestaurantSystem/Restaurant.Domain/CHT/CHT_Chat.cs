namespace Restaurant.Domain.CHT;

public enum MessageSender { Customer = 1, Staff = 2 }
public enum MessageStatus { Sent = 1, Received = 2 }

/// <summary>One conversation per customer with the restaurant.</summary>
public class CHT_Conversation : IRecordedEntity
{
    public int Id { get; set; }

    /// <summary>Identity UserId of the customer.</summary>
    public string CustomerId { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;

    public int UnreadByStaff { get; set; }
    public int UnreadByCustomer { get; set; }

    public DateTime LastMessageAt { get; set; }
    public string LastMessagePreview { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }

    public ICollection<CHT_Message> Messages { get; set; } = new List<CHT_Message>();
}

/// <summary>A single chat message in a conversation.</summary>
public class CHT_Message : IRecordedEntity
{
    public int Id { get; set; }
    public int ConversationId { get; set; }

    public MessageSender Sender { get; set; }

    /// <summary>UserId of the sender (customer or staff).</summary>
    public string SenderUserId { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;
    public MessageStatus Status { get; set; } = MessageStatus.Sent;

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }

    public CHT_Conversation? Conversation { get; set; }
}

// ── DTOs ─────────────────────────────────────────────────────────────────────

public class CHT_ConversationListDTO
{
    public int Id { get; set; }
    public string CustomerId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public int UnreadByStaff { get; set; }
    public int UnreadByCustomer { get; set; }
    public DateTime LastMessageAt { get; set; }
    public string LastMessagePreview { get; set; } = string.Empty;
}

public class CHT_MessageDTO
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public MessageSender Sender { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public MessageStatus Status { get; set; }
    public DateTime RecordedOn { get; set; }
}
