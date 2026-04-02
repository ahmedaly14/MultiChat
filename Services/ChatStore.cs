using System.Collections.Concurrent;
using MultiChat.Models;

namespace MultiChat.Services;

/// <summary>
/// Thread-safe in-memory store for users, groups and message history.
/// Replace the ConcurrentDictionaries with a real DB in production.
/// </summary>
public class ChatStore
{
    // keyed by user id
    private readonly ConcurrentDictionary<string, ChatUser> _users = new();
    // keyed by group id
    private readonly ConcurrentDictionary<string, ChatGroup> _groups = new();
    // message history:  "dm:{smallId}:{largeId}"  or  "group:{groupId}"
    private readonly ConcurrentDictionary<string, List<ChatMessage>> _history = new();
    private readonly object _historyLock = new();

    private static readonly string[] AvatarColors =
    {
        "#c87fff", "#4ade80", "#60a5fa", "#fb923c",
        "#f472b6", "#34d399", "#a78bfa", "#fbbf24",
        "#38bdf8", "#f87171"
    };

    // ── Users ────────────────────────────────────────────────────────
    public ChatUser RegisterUser(string username, string connectionId)
    {
        var color = AvatarColors[_users.Count % AvatarColors.Length];
        var user  = new ChatUser
        {
            Username     = username.Trim(),
            ConnectionId = connectionId,
            AvatarColor  = color,
            IsOnline     = true
        };
        _users[user.Id] = user;
        return user;
    }

    public ChatUser? GetUserByConnection(string connectionId) =>
        _users.Values.FirstOrDefault(u => u.ConnectionId == connectionId);

    public ChatUser? GetUserById(string id) =>
        _users.TryGetValue(id, out var u) ? u : null;

    public void SetOffline(string connectionId)
    {
        var user = GetUserByConnection(connectionId);
        if (user is not null) user.IsOnline = false;
    }

    public void SetOnline(string connectionId, string newConnectionId)
    {
        var user = _users.Values.FirstOrDefault(u => u.ConnectionId == connectionId);
        if (user is not null)
        {
            user.ConnectionId = newConnectionId;
            user.IsOnline = true;
        }
    }

    public IReadOnlyList<ChatUser> GetAllUsers() =>
        _users.Values.OrderBy(u => u.Username).ToList();

    public IReadOnlyList<ChatUser> GetOnlineUsers() =>
        _users.Values.Where(u => u.IsOnline).OrderBy(u => u.Username).ToList();

    // ── Groups ───────────────────────────────────────────────────────
    public ChatGroup CreateGroup(string name, string createdBy, List<string> memberIds)
    {
        var colors = new[] { "#6366f1", "#ec4899", "#14b8a6", "#f59e0b", "#10b981" };
        var group = new ChatGroup
        {
            Name        = name.Trim(),
            CreatedBy   = createdBy,
            MemberIds   = memberIds.Contains(createdBy)
                            ? memberIds.Distinct().ToList()
                            : memberIds.Distinct().Append(createdBy).ToList(),
            AvatarColor = colors[_groups.Count % colors.Length]
        };
        _groups[group.Id] = group;
        return group;
    }

    public ChatGroup? GetGroup(string id) =>
        _groups.TryGetValue(id, out var g) ? g : null;

    public void AddMember(string groupId, string userId)
    {
        if (_groups.TryGetValue(groupId, out var g) && !g.MemberIds.Contains(userId))
            g.MemberIds.Add(userId);
    }

    public void RemoveMember(string groupId, string userId)
    {
        if (_groups.TryGetValue(groupId, out var g))
            g.MemberIds.Remove(userId);
    }

    public IReadOnlyList<ChatGroup> GetGroupsForUser(string userId) =>
        _groups.Values.Where(g => g.MemberIds.Contains(userId)).ToList();

    public IReadOnlyList<ChatGroup> GetAllGroups() =>
        _groups.Values.OrderBy(g => g.Name).ToList();

    // ── History ──────────────────────────────────────────────────────
    private string DmKey(string a, string b) =>
        $"dm:{(string.Compare(a, b, StringComparison.Ordinal) < 0 ? a : b)}:{(string.Compare(a, b, StringComparison.Ordinal) < 0 ? b : a)}";

    public void SavePrivateMessage(ChatMessage msg)
    {
        var key = DmKey(msg.SenderId, msg.RecipientId!);
        lock (_historyLock)
        {
            if (!_history.ContainsKey(key)) _history[key] = new List<ChatMessage>();
            _history[key].Add(msg);
            if (_history[key].Count > 200) _history[key].RemoveAt(0);
        }
    }

    public void SaveGroupMessage(ChatMessage msg)
    {
        var key = $"group:{msg.GroupId}";
        lock (_historyLock)
        {
            if (!_history.ContainsKey(key)) _history[key] = new List<ChatMessage>();
            _history[key].Add(msg);
            if (_history[key].Count > 500) _history[key].RemoveAt(0);
        }
    }

    public List<ChatMessage> GetPrivateHistory(string userId, string otherId, int limit = 50)
    {
        var key = DmKey(userId, otherId);
        lock (_historyLock)
        {
            return _history.TryGetValue(key, out var msgs)
                ? msgs.TakeLast(limit).ToList()
                : new List<ChatMessage>();
        }
    }

    public List<ChatMessage> GetGroupHistory(string groupId, int limit = 100)
    {
        var key = $"group:{groupId}";
        lock (_historyLock)
        {
            return _history.TryGetValue(key, out var msgs)
                ? msgs.TakeLast(limit).ToList()
                : new List<ChatMessage>();
        }
    }

    // ── DTOs ─────────────────────────────────────────────────────────
    public static ChatUserDto ToDto(ChatUser u) => new()
    {
        Id          = u.Id,
        Username    = u.Username,
        AvatarColor = u.AvatarColor,
        IsOnline    = u.IsOnline
    };

    public static ChatGroupDto ToGroupDto(ChatGroup g) => new()
    {
        Id          = g.Id,
        Name        = g.Name,
        CreatedBy   = g.CreatedBy,
        MemberIds   = g.MemberIds,
        AvatarColor = g.AvatarColor,
        MemberCount = g.MemberIds.Count
    };
}
