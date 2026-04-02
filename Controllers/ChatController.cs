using Microsoft.AspNetCore.Mvc;
using MultiChat.Models;
using MultiChat.Services;

namespace MultiChat.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class ChatController : ControllerBase
{
    private readonly ChatStore _store;
    public ChatController(ChatStore store) => _store = store;

    /// <summary>Get all online users</summary>
    [HttpGet("users/online")]
    [ProducesResponseType(typeof(List<ChatUserDto>), 200)]
    public IActionResult GetOnlineUsers() =>
        Ok(_store.GetOnlineUsers().Select(ChatStore.ToDto));

    /// <summary>Get all registered users</summary>
    [HttpGet("users")]
    [ProducesResponseType(typeof(List<ChatUserDto>), 200)]
    public IActionResult GetAllUsers() =>
        Ok(_store.GetAllUsers().Select(ChatStore.ToDto));

    /// <summary>Get all groups</summary>
    [HttpGet("groups")]
    [ProducesResponseType(typeof(List<ChatGroupDto>), 200)]
    public IActionResult GetGroups() =>
        Ok(_store.GetAllGroups().Select(ChatStore.ToGroupDto));

    /// <summary>Get groups for a specific user</summary>
    [HttpGet("users/{userId}/groups")]
    [ProducesResponseType(typeof(List<ChatGroupDto>), 200)]
    public IActionResult GetUserGroups(string userId) =>
        Ok(_store.GetGroupsForUser(userId).Select(ChatStore.ToGroupDto));

    /// <summary>Get private message history between two users</summary>
    [HttpGet("history/private/{userId}/{otherId}")]
    [ProducesResponseType(typeof(List<ChatMessage>), 200)]
    public IActionResult GetPrivateHistory(string userId, string otherId) =>
        Ok(_store.GetPrivateHistory(userId, otherId));

    /// <summary>Get group message history</summary>
    [HttpGet("history/group/{groupId}")]
    [ProducesResponseType(typeof(List<ChatMessage>), 200)]
    public IActionResult GetGroupHistory(string groupId) =>
        Ok(_store.GetGroupHistory(groupId));

    /// <summary>Health check</summary>
    [HttpGet("health")]
    public IActionResult Health() => Ok(new
    {
        status = "healthy",
        onlineUsers = _store.GetOnlineUsers().Count,
        totalGroups = _store.GetAllGroups().Count,
        timestamp = DateTime.UtcNow
    });
}
