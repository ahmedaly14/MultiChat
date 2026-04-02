using Microsoft.AspNetCore.SignalR;
using MultiChat.Models;
using MultiChat.Services;

namespace MultiChat.Hubs;

/// <summary>
/// SignalR hub that handles all real-time chat operations.
///
/// ──────────────────────────────────────────────────────────
/// Client → Hub (invoke)
/// ──────────────────────────────────────────────────────────
///   Register(username)               → RegisterResponse
///   SendPrivateMessage(recipientId, content)
///   SendGroupMessage(groupId, content)
///   CreateGroup(name, memberIds)     → ChatGroupDto
///   JoinGroup(groupId)
///   LeaveGroup(groupId)
///   GetPrivateHistory(userId)        → List<ChatMessage>
///   GetGroupHistory(groupId)         → List<ChatMessage>
///   GetOnlineUsers()                 → List<ChatUserDto>
///   Typing(recipientId?, groupId?)   → typing indicator
///   StopTyping(recipientId?, groupId?)
///
/// ──────────────────────────────────────────────────────────
/// Hub → Client (receive)
/// ──────────────────────────────────────────────────────────
///   Registered(RegisterResponse)
///   UserList(List<ChatUserDto>)
///   UserJoined(ChatUserDto)
///   UserLeft(userId, username)
///   ReceivePrivateMessage(ChatMessage)
///   ReceiveGroupMessage(ChatMessage)
///   GroupCreated(ChatGroupDto)
///   GroupUpdated(ChatGroupDto)
///   PrivateHistory(List<ChatMessage>)
///   GroupHistory(List<ChatMessage>)
///   UserTyping(senderId, senderName, recipientId?, groupId?)
///   UserStopTyping(senderId, recipientId?, groupId?)
///   Error(message)
/// </summary>
public class ChatHub : Hub
{
    private readonly ChatStore _store;
    private readonly ILogger<ChatHub> _logger;

    public ChatHub(ChatStore store, ILogger<ChatHub> logger)
    {
        _store  = store;
        _logger = logger;
    }

    // ── Connection lifecycle ─────────────────────────────────────────
    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation("Connection: {ConnId}", Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? ex)
    {
        var user = _store.GetUserByConnection(Context.ConnectionId);
        if (user is not null)
        {
            _store.SetOffline(Context.ConnectionId);
            _logger.LogInformation("User left: {Username}", user.Username);

            // Leave all SignalR groups
            foreach (var g in _store.GetGroupsForUser(user.Id))
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, g.Id);

            // Notify everyone
            await Clients.Others.SendAsync("UserLeft", user.Id, user.Username);
            await BroadcastUserList();
        }
        await base.OnDisconnectedAsync(ex);
    }

    // ── Registration ─────────────────────────────────────────────────
    public async Task Register(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            await Clients.Caller.SendAsync("Error", "Username cannot be empty.");
            return;
        }
        if (username.Length > 24)
        {
            await Clients.Caller.SendAsync("Error", "Username too long (max 24 chars).");
            return;
        }

        // Check duplicate username among online users
        var existing = _store.GetOnlineUsers()
            .FirstOrDefault(u => u.Username.Equals(username.Trim(), StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            await Clients.Caller.SendAsync("Error", $"Username '{username}' is already taken.");
            return;
        }

        var user   = _store.RegisterUser(username, Context.ConnectionId);
        var groups = _store.GetGroupsForUser(user.Id);

        // Join SignalR groups the user belongs to
        foreach (var g in groups)
            await Groups.AddToGroupAsync(Context.ConnectionId, g.Id);

        var response = new RegisterResponse
        {
            Success = true,
            User    = ChatStore.ToDto(user),
            Users   = _store.GetAllUsers().Select(ChatStore.ToDto).ToList(),
            Groups  = groups.Select(ChatStore.ToGroupDto).ToList()
        };

        await Clients.Caller.SendAsync("Registered", response);

        // Notify others
        await Clients.Others.SendAsync("UserJoined", ChatStore.ToDto(user));
        await BroadcastUserList();

        _logger.LogInformation("Registered: {Username} ({Id})", user.Username, user.Id);
    }

    // ── Private messaging ────────────────────────────────────────────
    public async Task SendPrivateMessage(string recipientId, string content)
    {
        var sender = _store.GetUserByConnection(Context.ConnectionId);
        if (sender is null) { await Clients.Caller.SendAsync("Error", "Not registered."); return; }
        if (string.IsNullOrWhiteSpace(content)) return;

        var recipient = _store.GetUserById(recipientId);
        if (recipient is null) { await Clients.Caller.SendAsync("Error", "Recipient not found."); return; }

        var msg = new ChatMessage
        {
            SenderId    = sender.Id,
            SenderName  = sender.Username,
            AvatarColor = sender.AvatarColor,
            Content     = content.Trim()[..Math.Min(content.Length, 4000)],
            RecipientId = recipientId,
            Type        = MessageType.Text
        };

        _store.SavePrivateMessage(msg);

        // Send to recipient (if online) and back to sender
        await Clients.Caller.SendAsync("ReceivePrivateMessage", msg);
        if (recipient.IsOnline && recipient.ConnectionId != Context.ConnectionId)
            await Clients.Client(recipient.ConnectionId).SendAsync("ReceivePrivateMessage", msg);
    }

    // ── Group messaging ──────────────────────────────────────────────
    public async Task SendGroupMessage(string groupId, string content)
    {
        var sender = _store.GetUserByConnection(Context.ConnectionId);
        if (sender is null) { await Clients.Caller.SendAsync("Error", "Not registered."); return; }
        if (string.IsNullOrWhiteSpace(content)) return;

        var group = _store.GetGroup(groupId);
        if (group is null) { await Clients.Caller.SendAsync("Error", "Group not found."); return; }
        if (!group.MemberIds.Contains(sender.Id))
        { await Clients.Caller.SendAsync("Error", "You are not a member of this group."); return; }

        var msg = new ChatMessage
        {
            SenderId    = sender.Id,
            SenderName  = sender.Username,
            AvatarColor = sender.AvatarColor,
            Content     = content.Trim()[..Math.Min(content.Length, 4000)],
            GroupId     = groupId,
            Type        = MessageType.Text
        };

        _store.SaveGroupMessage(msg);

        // Broadcast to everyone in the SignalR group
        await Clients.Group(groupId).SendAsync("ReceiveGroupMessage", msg);
    }

    // ── Group management ─────────────────────────────────────────────
    public async Task CreateGroup(string name, List<string> memberIds)
    {
        var creator = _store.GetUserByConnection(Context.ConnectionId);
        if (creator is null) { await Clients.Caller.SendAsync("Error", "Not registered."); return; }
        if (string.IsNullOrWhiteSpace(name)) { await Clients.Caller.SendAsync("Error", "Group name required."); return; }
        if (name.Length > 40) { await Clients.Caller.SendAsync("Error", "Name too long (max 40)."); return; }

        var group = _store.CreateGroup(name, creator.Id, memberIds);
        var dto   = ChatStore.ToGroupDto(group);

        // Add all members to the SignalR group
        foreach (var uid in group.MemberIds)
        {
            var member = _store.GetUserById(uid);
            if (member?.IsOnline == true)
                await Groups.AddToGroupAsync(member.ConnectionId, group.Id);
        }

        // Post a system message
        var sysMsg = new ChatMessage
        {
            SenderId    = "system",
            SenderName  = "System",
            AvatarColor = "#666680",
            Content = $"{creator.Username} created the group '{ name }'.",
            GroupId     = group.Id,
            Type        = MessageType.System
        };
        _store.SaveGroupMessage(sysMsg);

        // Notify all members
        await Clients.Group(group.Id).SendAsync("GroupCreated", dto);
        await Clients.Group(group.Id).SendAsync("ReceiveGroupMessage", sysMsg);

        _logger.LogInformation("Group created: {Name} by {User}", name, creator.Username);
    }

    public async Task JoinGroup(string groupId)
    {
        var user  = _store.GetUserByConnection(Context.ConnectionId);
        var group = _store.GetGroup(groupId);
        if (user is null || group is null) return;

        _store.AddMember(groupId, user.Id);
        await Groups.AddToGroupAsync(Context.ConnectionId, groupId);

        var dto    = ChatStore.ToGroupDto(group);
        var sysMsg = new ChatMessage
        {
            SenderId    = "system",
            SenderName  = "System",
            AvatarColor = "#666680",
            Content     = $"{user.Username} joined the group.",
            GroupId     = groupId,
            Type        = MessageType.System
        };
        _store.SaveGroupMessage(sysMsg);

        await Clients.Group(groupId).SendAsync("GroupUpdated", dto);
        await Clients.Group(groupId).SendAsync("ReceiveGroupMessage", sysMsg);
    }

    public async Task LeaveGroup(string groupId)
    {
        var user  = _store.GetUserByConnection(Context.ConnectionId);
        var group = _store.GetGroup(groupId);
        if (user is null || group is null) return;

        _store.RemoveMember(groupId, user.Id);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupId);

        var dto    = ChatStore.ToGroupDto(group);
        var sysMsg = new ChatMessage
        {
            SenderId    = "system",
            SenderName  = "System",
            AvatarColor = "#666680",
            Content     = $"{user.Username} left the group.",
            GroupId     = groupId,
            Type        = MessageType.System
        };
        _store.SaveGroupMessage(sysMsg);

        await Clients.Caller.SendAsync("GroupUpdated", dto);
        await Clients.Group(groupId).SendAsync("GroupUpdated", dto);
        await Clients.Group(groupId).SendAsync("ReceiveGroupMessage", sysMsg);
    }

    // ── History ──────────────────────────────────────────────────────
    public async Task GetPrivateHistory(string otherUserId)
    {
        var user = _store.GetUserByConnection(Context.ConnectionId);
        if (user is null) return;
        var history = _store.GetPrivateHistory(user.Id, otherUserId);
        await Clients.Caller.SendAsync("PrivateHistory", otherUserId, history);
    }

    public async Task GetGroupHistory(string groupId)
    {
        var history = _store.GetGroupHistory(groupId);
        await Clients.Caller.SendAsync("GroupHistory", groupId, history);
    }

    public async Task GetOnlineUsers()
    {
        var users = _store.GetOnlineUsers().Select(ChatStore.ToDto).ToList();
        await Clients.Caller.SendAsync("UserList", users);
    }

    // ── Typing indicators ────────────────────────────────────────────
    public async Task Typing(string? recipientId, string? groupId)
    {
        var user = _store.GetUserByConnection(Context.ConnectionId);
        if (user is null) return;

        if (recipientId is not null)
        {
            var recipient = _store.GetUserById(recipientId);
            if (recipient?.IsOnline == true)
                await Clients.Client(recipient.ConnectionId)
                    .SendAsync("UserTyping", user.Id, user.Username, recipientId, (string?)null);
        }
        else if (groupId is not null)
        {
            await Clients.OthersInGroup(groupId)
                .SendAsync("UserTyping", user.Id, user.Username, (string?)null, groupId);
        }
    }

    public async Task StopTyping(string? recipientId, string? groupId)
    {
        var user = _store.GetUserByConnection(Context.ConnectionId);
        if (user is null) return;

        if (recipientId is not null)
        {
            var recipient = _store.GetUserById(recipientId);
            if (recipient?.IsOnline == true)
                await Clients.Client(recipient.ConnectionId)
                    .SendAsync("UserStopTyping", user.Id, recipientId, (string?)null);
        }
        else if (groupId is not null)
        {
            await Clients.OthersInGroup(groupId)
                .SendAsync("UserStopTyping", user.Id, (string?)null, groupId);
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────
    private async Task BroadcastUserList()
    {
        var users = _store.GetAllUsers().Select(ChatStore.ToDto).ToList();
        await Clients.All.SendAsync("UserList", users);
    }
}
