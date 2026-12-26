namespace UT4MasterServer.Models.Settings;

/// <summary>
/// Presence and friend chat run on a separate ejabberd. The master only keeps its rosters in line with the friend
/// list (the master is the single source of truth) and tells clients where to connect. All values empty = off.
/// </summary>
public sealed class XmppSettings
{
	/// <summary>Base URL of the ejabberd admin API reachable from the master only, e.g. http://ut4-xmpp:5281/api</summary>
	public string AdminUrl { get; set; } = string.Empty;

	/// <summary>Service account name (never usable as chat client).</summary>
	public string AdminUser { get; set; } = "ut4sync";

	/// <summary>Secret of the service account. Comes from a secret, never from a file in the repository.</summary>
	public string AdminSecret { get; set; } = string.Empty;

	/// <summary>XMPP domain of the accounts (JID = accountId@Domain).</summary>
	public string Domain { get; set; } = string.Empty;

	/// <summary>Full public address clients use (wss://...). Hostname and path stay out of the client.</summary>
	public string WebSocketUrl { get; set; } = string.Empty;

	/// <summary>How often the rosters of connected users are compared with the friend list (repairs missed pushes).</summary>
	public int FullSyncMinutes { get; set; } = 10;

	public bool SyncEnabled => !string.IsNullOrWhiteSpace(AdminUrl) && !string.IsNullOrWhiteSpace(AdminSecret) && !string.IsNullOrWhiteSpace(Domain);
}
