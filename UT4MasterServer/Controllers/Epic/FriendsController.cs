using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Nodes;
using UT4MasterServer.Authentication;
using UT4MasterServer.Models.Database;
using UT4MasterServer.Common;
using UT4MasterServer.Services.Scoped;
using UT4MasterServer.Services.Singleton;
using UT4MasterServer.Common.Helpers;

namespace UT4MasterServer.Controllers.Epic;

/// <summary>
/// friends-public-service-prod06.ol.epicgames.com
/// </summary>
[ApiController]
[Route("friends/api/public")]
[AuthorizeBearer]
[Produces("application/json")]
public sealed class FriendsController : JsonAPIController
{
	private readonly FriendService friendService;
	private readonly XmppRosterSyncService xmppSync;

	public FriendsController(ILogger<FriendsController> logger, FriendService friendService, XmppRosterSyncService xmppSync) : base(logger)
	{
		this.friendService = friendService;
		this.xmppSync = xmppSync;
	}

	/// <summary>
	/// Where the game connects for presence and friend chat. The complete address comes from here so the client
	/// carries no host name or path. Empty / enabled=false means: chat and presence stay off.
	/// </summary>
	[HttpGet("xmpp")]
	public IActionResult GetXmppInfo()
	{
		if (User.Identity is not EpicUserIdentity)
		{
			return Unauthorized();
		}
		var settings = xmppSync.Settings;
		bool enabled = !string.IsNullOrWhiteSpace(settings.WebSocketUrl) && !string.IsNullOrWhiteSpace(settings.Domain);
		var obj = new JsonObject();
		obj.Add("enabled", enabled);
		if (enabled)
		{
			obj.Add("url", settings.WebSocketUrl);
			obj.Add("domain", settings.Domain);
		}
		return Json(obj);
	}

	#region friends

	[HttpGet("friends/{id}")]
	public async Task<IActionResult> GetFriends(string id, [FromQuery] bool? includePending)
	{
		if (User.Identity is not EpicUserIdentity authenticatedUser)
		{
			return Unauthorized();
		}

		var eid = EpicID.FromString(id);

		if (eid != authenticatedUser.Session.AccountID)
		{
			return Json("[]", StatusCodes.Status401Unauthorized);
		}

		// TODO: Check permission: "Sorry your login does not posses the permission 'friends:{id_from_parameter} READ' needed to perform the requested operation"

		List<FriendRequest>? friends = await friendService.GetFriendsAsync(eid);

		var arr = new JsonArray();
		foreach (FriendRequest? friend in friends)
		{
			EpicID other = friend.Sender == eid ? friend.Receiver : friend.Sender;
			var status = friend.Status == FriendStatus.Accepted ? "ACCEPTED" : "PENDING";
			var direction = friend.Sender == eid ? "OUTBOUND" : "INBOUND";

			var obj = new JsonObject();
			obj.Add("accountId", other.ToString());
			obj.Add("status", status);
			obj.Add("direction", direction);
			obj.Add("created", friend.Created.ToStringISO());
			obj.Add("favorite", false);
			arr.Add(obj);
		}

		return Json(arr);
	}

	[HttpPost("friends/{id}/{friendID}")]
	public async Task<ActionResult> SendFriendRequest(string id, string friendID)
	{
		if (User.Identity is not EpicUserIdentity authenticatedUser)
		{
			return Unauthorized();
		}

		var eid = EpicID.FromString(id);

		if (eid != authenticatedUser.Session.AccountID)
		{
			return Json("[]", StatusCodes.Status401Unauthorized);
		}

		await friendService.SendFriendRequestAsync(eid, EpicID.FromString(friendID));

		return NoContent();
	}

	[HttpDelete("friends/{id}/{friendID}")]
	public async Task<ActionResult> RemoveFriend(string id, string friendID)
	{
		if (User.Identity is not EpicUserIdentity authenticatedUser)
		{
			return Unauthorized();
		}

		var eid = EpicID.FromString(id);

		if (eid != authenticatedUser.Session.AccountID)
		{
			return Json("[]", StatusCodes.Status401Unauthorized);
		}

		await friendService.CancelFriendRequestAsync(eid, EpicID.FromString(friendID));

		return NoContent();
	}

	[HttpDelete("friends/{id}")]
	public async Task<ActionResult> ClearFriends(string id)
	{
		if (User.Identity is not EpicUserIdentity authenticatedUser)
		{
			return Unauthorized();
		}

		var eid = EpicID.FromString(id);

		if (eid != authenticatedUser.Session.AccountID)
		{
			return Json("[]", StatusCodes.Status401Unauthorized);
		}

		await friendService.RemoveAllByAccountAsync(eid);

		return NoContent();
	}

	[HttpGet("list/{ns}/{id}/recentPlayers")]
	public IActionResult GetRecentPlayers(string ns, string id)
	{
		if (User.Identity is not EpicUserIdentity authenticatedUser)
		{
			return Unauthorized();
		}

		var eid = EpicID.FromString(id);

		if (eid != authenticatedUser.Session.AccountID)
		{
			return Json("[]", StatusCodes.Status401Unauthorized);
		}

		var obj = new JsonObject();
		obj.Add("recentplayers", new JsonArray());
		return Json(obj);
	}

	#endregion

	#region blocklist

	[HttpGet("blocklist/{id}")]
	public async Task<IActionResult> GetBlockedAccounts(string id)
	{
		if (User.Identity is not EpicUserIdentity authenticatedUser)
		{
			return Json("[]", StatusCodes.Status401Unauthorized);
		}

		var eid = EpicID.FromString(id);

		if (eid != authenticatedUser.Session.AccountID)
		{
			return Json("[]", StatusCodes.Status401Unauthorized);
		}

		// TODO: Check permission: "Sorry your login does not posses the permission 'blockList:{id_from_parameter} READ' needed to perform the requested operation"

		List<FriendRequest>? blockedUsers = await friendService.GetBlockedUsersAsync(eid);

		// UE4 FOnlineFriendsMcp::QueryBlockedPlayers expects an object with
		// blockedUsers array, not a bare array. Returning [] makes the client
		// log "QueryBlockedPlayers request failed. Invalid response payload=[]".
		var arr = new JsonArray();
		foreach (FriendRequest? blockedUser in blockedUsers)
		{
			arr.Add(blockedUser.Receiver.ToString());
		}
		var obj = new JsonObject();
		obj.Add("blockedUsers", arr);
		return Json(obj);
	}

	[HttpPost("blocklist/{id}/{friendID}")]
	public async Task<ActionResult> BlockAccount(string id, string friendID)
	{
		if (User.Identity is not EpicUserIdentity authenticatedUser)
		{
			return Unauthorized();
		}

		var eid = EpicID.FromString(id);

		if (eid != authenticatedUser.Session.AccountID)
		{
			return Json("[]", StatusCodes.Status401Unauthorized);
		}

		await friendService.BlockAccountAsync(eid, EpicID.FromString(friendID));

		return NoContent();
	}

	[HttpDelete("blocklist/{id}/{friendID}")]
	public async Task<ActionResult> UnblockAccount(string id, string friendID)
	{
		if (User.Identity is not EpicUserIdentity authenticatedUser)
		{
			return Unauthorized();
		}

		var eid = EpicID.FromString(id);

		if (eid != authenticatedUser.Session.AccountID)
		{
			return Json("[]", StatusCodes.Status401Unauthorized);
		}

		await friendService.UnblockAccountAsync(eid, EpicID.FromString(friendID));

		return NoContent();
	}

	#endregion
}
