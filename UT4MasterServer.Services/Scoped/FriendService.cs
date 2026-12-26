using MongoDB.Driver;
using UT4MasterServer.Models.Database;
using UT4MasterServer.Common;
using UT4MasterServer.Services.Singleton;

namespace UT4MasterServer.Services.Scoped;

public sealed class FriendService
{
	private readonly IMongoCollection<FriendRequest> friendCollection;
	private readonly XmppRosterSyncService xmppSync;

	public FriendService(DatabaseContext dbContext, XmppRosterSyncService xmppSync)
	{
		friendCollection = dbContext.Database.GetCollection<FriendRequest>("friends");
		this.xmppSync = xmppSync;
	}

	public async Task<List<EpicID>> GetAcceptedFriendIdsAsync(EpicID accountID)
	{
		List<FriendRequest> all = await GetFriendsAsync(accountID);
		return all.Where(f => f.Status == FriendStatus.Accepted).Select(f => f.Sender == accountID ? f.Receiver : f.Sender).ToList();
	}

	public async Task<bool> SendFriendRequestAsync(EpicID from, EpicID to)
	{
		// Never relate an account to itself.
		if (from == to)
		{
			return false;
		}

		// If the receiver has blocked the sender, the request is dropped without a record (and without
		// telling the sender): the blocked account must not show up in the receiver's request list.
		if (await friendCollection.Find(x => x.Sender == to && x.Receiver == from && x.Status == FriendStatus.Blocked).AnyAsync())
		{
			return true;
		}

		// Already friends or already asked: nothing to add (prevents duplicate rows).
		if (await friendCollection.Find(x => (x.Sender == from && x.Receiver == to && x.Status != FriendStatus.Blocked) || (x.Sender == to && x.Receiver == from && x.Status == FriendStatus.Accepted)).AnyAsync())
		{
			return true;
		}

		var friendRequestAccepted = false;

		// check if there is already inbound request
		IAsyncCursor<FriendRequest>? cursor = await friendCollection.FindAsync(x => x.Sender == to && x.Receiver == from && x.Status == FriendStatus.Pending);
		FriendRequest? friend = await cursor.FirstOrDefaultAsync();
		if (friend != null && friend.Status == FriendStatus.Pending)
		{
			// "to" already sent "from" a friend request, accept it
			await friendCollection.UpdateOneAsync(
				x => x.Sender == to && x.Receiver == from,
				Builders<FriendRequest>.Update.Set(f => f.Status, FriendStatus.Accepted));
			friendRequestAccepted = true;
			xmppSync.PushPair(from, to, true);
		}

		// remove outgoing block if it exists
		await friendCollection.DeleteOneAsync(
			x => x.Sender == from && x.Receiver == to && x.Status == FriendStatus.Blocked);

		if (!friendRequestAccepted)
		{
			// if there was no inbound request initially, create a pending outgoing request
			friend = new FriendRequest
			{
				Sender = from,
				Receiver = to,
				Status = FriendStatus.Pending
			};

			await friendCollection.InsertOneAsync(friend);
		}
		return true;
	}

	public async Task<bool> CancelFriendRequestAsync(EpicID accountID, EpicID acceptsFrom)
	{
		DeleteResult? result = await friendCollection.DeleteOneAsync(x =>
			(x.Sender == accountID && x.Receiver == acceptsFrom ||
			 x.Sender == acceptsFrom && x.Receiver == accountID) &&
			x.Status != FriendStatus.Blocked);
		xmppSync.PushPair(accountID, acceptsFrom, false);

		return result.IsAcknowledged; // TODO: is this correct return to confirm whether friend was removed?
	}

	public async Task<bool> BlockAccountAsync(EpicID accountID, EpicID blockedAccount)
	{
		// remove any kind of connection
		await friendCollection.DeleteOneAsync(x =>
			x.Sender == accountID && x.Receiver == blockedAccount ||
			x.Sender == blockedAccount && x.Receiver == accountID
		);

		xmppSync.PushPair(accountID, blockedAccount, false);

		// create block request
		var friend = new FriendRequest
		{
			Sender = accountID,
			Receiver = blockedAccount,
			Status = FriendStatus.Blocked
		};

		await friendCollection.InsertOneAsync(friend);
		return true;
	}

	public async Task<bool> UnblockAccountAsync(EpicID accountID, EpicID unblockedAccount)
	{
		DeleteResult? result = await friendCollection.DeleteOneAsync(x =>
			x.Sender == accountID &&
			x.Receiver == unblockedAccount &&
			x.Status == FriendStatus.Blocked);

		return result.IsAcknowledged; // TODO: is this correct return to confirm whether friend was removed?
	}

	public async Task<List<FriendRequest>> GetFriendsAsync(EpicID accountID)
	{
		// get both pending and accepted friend requests
		IAsyncCursor<FriendRequest>? cursor = await friendCollection.FindAsync(x =>
			(x.Sender == accountID || x.Receiver == accountID) &&
			x.Status != FriendStatus.Blocked);
		return await cursor.ToListAsync();
	}

	public async Task<List<FriendRequest>> GetBlockedUsersAsync(EpicID accountID)
	{
		IAsyncCursor<FriendRequest>? cursor = await friendCollection.FindAsync(x =>
			x.Sender == accountID &&
			x.Status == FriendStatus.Blocked);
		return await cursor.ToListAsync();
	}

	public async Task RemoveAllByAccountAsync(EpicID accountID)
	{
		foreach (EpicID other in await GetAcceptedFriendIdsAsync(accountID))
		{
			xmppSync.PushPair(accountID, other, false);
		}
		await friendCollection.DeleteManyAsync(x => x.Sender == accountID || x.Receiver == accountID);
	}
}
