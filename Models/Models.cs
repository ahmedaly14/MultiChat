namespace MultiChat.Models;

// ── Users ────────────────────────────────────────────────────────────
public class ChatUser
{
    public string Id          { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Username    { get; set; } = string.Empty;
    public string AvatarColor { get; set; } = string.Empty; // CSS hex
    public string ConnectionId{ get; set; } = string.Empty;
    public bool   IsOnline    { get; set; } = true;
    public DateTime JoinedAt  { get; set; } = DateTime.UtcNow;
}

public class ChatUserDto   // safe to broadcast (no ConnectionId)
{
    public string Id          { get; set; } = string.Empty;
    public string Username    { get; set; } = string.Empty;
    public string AvatarColor { get; set; } = string.Empty;
    public bool   IsOnline    { get; set; }
}

// ── Groups ───────────────────────────────────────────────────────────
public class ChatGroup
{
    public string       Id          { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string       Name        { get; set; } = string.Empty;
    public string       CreatedBy   { get; set; } = string.Empty; // user id
    public List<string> MemberIds   { get; set; } = new();        // user ids
    public DateTime     CreatedAt   { get; set; } = DateTime.UtcNow;
    public string       AvatarColor { get; set; } = "#6366f1";
}

public class ChatGroupDto
{
    public string       Id          { get; set; } = string.Empty;
    public string       Name        { get; set; } = string.Empty;
    public string       CreatedBy   { get; set; } = string.Empty;
    public List<string> MemberIds   { get; set; } = new();
    public string       AvatarColor { get; set; } = string.Empty;
    public int          MemberCount { get; set; }
}

// ── Messages ─────────────────────────────────────────────────────────
public class ChatMessage
{
    public string   Id          { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string   SenderId    { get; set; } = string.Empty;
    public string   SenderName  { get; set; } = string.Empty;
    public string   AvatarColor { get; set; } = string.Empty;
    public string   Content     { get; set; } = string.Empty;
    public DateTime Timestamp   { get; set; } = DateTime.UtcNow;
    public MessageType Type     { get; set; } = MessageType.Text;
    // For private messages
    public string?  RecipientId { get; set; }
    // For group messages
    public string?  GroupId     { get; set; }
}

public enum MessageType { Text, System, File }

// ── Hub requests ─────────────────────────────────────────────────────
public record RegisterRequest(string Username);
public record PrivateMessageRequest(string RecipientId, string Content);
public record GroupMessageRequest(string GroupId, string Content);
public record CreateGroupRequest(string Name, List<string> MemberIds);
public record JoinGroupRequest(string GroupId);

// ── Hub responses ────────────────────────────────────────────────────
public class RegisterResponse
{
    public bool        Success  { get; set; }
    public string?     Error    { get; set; }
    public ChatUserDto? User    { get; set; }
    public List<ChatUserDto>  Users  { get; set; } = new();
    public List<ChatGroupDto> Groups { get; set; } = new();
    public List<ChatMessage>  History{ get; set; } = new();
}

// ── REST ─────────────────────────────────────────────────────────────
public class CreateGroupApiRequest
{
    public string Name    { get; set; } = string.Empty;
    public List<string> MemberIds { get; set; } = new();
    public string CreatedBy { get; set; } = string.Empty;
}
