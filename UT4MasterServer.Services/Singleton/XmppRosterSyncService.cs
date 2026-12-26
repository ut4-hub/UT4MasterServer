using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UT4MasterServer.Common;
using UT4MasterServer.Models.Settings;

namespace UT4MasterServer.Services.Singleton;

/// <summary>
/// Keeps the ejabberd rosters equal to the master's friend list. A push never fails a friend action: every call
/// is fire-and-forget with a short time limit, and the regular comparison repairs what was missed.
/// Friends = both sides in each other's roster with subscription "both"; anything else is removed, which ends
/// presence and chat between the two at once (also for open sessions).
/// </summary>
public sealed class XmppRosterSyncService
{
	private static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(5) };

	private readonly XmppSettings settings;
	private readonly ILogger<XmppRosterSyncService> logger;
	private readonly ConcurrentDictionary<string, DateTime> lastReconcile = new();

	public XmppRosterSyncService(IOptions<XmppSettings> settings, ILogger<XmppRosterSyncService> logger)
	{
		this.settings = settings.Value;
		this.logger = logger;
	}

	public bool Enabled => settings.SyncEnabled;
	public XmppSettings Settings => settings;

	/// <summary>Add (friends=true) or remove the pair in both rosters. Does not wait and does not throw.</summary>
	public void PushPair(EpicID a, EpicID b, bool friends)
	{
		if (!Enabled || a == b)
		{
			return;
		}
		_ = Task.Run(async () =>
		{
			try
			{
				await SetPairAsync(a.ToString(), b.ToString(), friends);
			}
			catch (Exception ex)
			{
				logger.LogWarning("XMPP roster push failed ({Kind}); the periodic comparison will repair it.", ex.GetType().Name);
			}
		});
	}

	/// <summary>Make the roster of one account equal to the given set of friends.</summary>
	public async Task ReconcileAsync(EpicID account, IReadOnlyCollection<EpicID> friends)
	{
		if (!Enabled)
		{
			return;
		}
		string me = account.ToString();
		HashSet<string> wanted = friends.Select(f => f.ToString()).ToHashSet();

		string? body = await ApiAsync("get_roster", new { user = me, host = settings.Domain });
		var have = new HashSet<string>();
		if (body != null)
		{
			using JsonDocument doc = JsonDocument.Parse(body);
			if (doc.RootElement.ValueKind == JsonValueKind.Array)
			{
				foreach (JsonElement item in doc.RootElement.EnumerateArray())
				{
					string jid = item.TryGetProperty("jid", out JsonElement j) ? j.GetString() ?? "" : "";
					string subs = item.TryGetProperty("subscription", out JsonElement s) ? s.GetString() ?? "" : "";
					string id = jid.Split('@')[0];
					if (id.Length != 32)
					{
						continue;
					}
					if (wanted.Contains(id) && subs == "both")
					{
						have.Add(id);
					}
					else if (!wanted.Contains(id))
					{
						await SetPairAsync(me, id, false);
					}
				}
			}
		}
		foreach (string id in wanted.Where(w => !have.Contains(w)))
		{
			await SetPairAsync(me, id, true);
		}
	}

	/// <summary>Reconcile at most once per interval for one account (used when an account logs in to XMPP).</summary>
	public bool ShouldReconcile(EpicID account, TimeSpan minInterval)
	{
		DateTime now = DateTime.UtcNow;
		string key = account.ToString();
		DateTime prev = lastReconcile.GetOrAdd(key, DateTime.MinValue);
		if (now - prev < minInterval)
		{
			return false;
		}
		lastReconcile[key] = now;
		return true;
	}

	/// <summary>Account ids that have an open XMPP session right now.</summary>
	public async Task<List<EpicID>> ConnectedAccountsAsync()
	{
		var result = new List<EpicID>();
		string? body = Enabled ? await ApiAsync("connected_users", new { }) : null;
		if (body == null)
		{
			return result;
		}
		using JsonDocument doc = JsonDocument.Parse(body);
		if (doc.RootElement.ValueKind != JsonValueKind.Array)
		{
			return result;
		}
		foreach (JsonElement e in doc.RootElement.EnumerateArray())
		{
			string id = (e.GetString() ?? "").Split('@')[0];
			if (id.Length != 32)
			{
				continue;
			}
			try
			{
				EpicID eid = EpicID.FromString(id);
				if (!result.Contains(eid))
				{
					result.Add(eid);
				}
			}
			catch (Exception)
			{
				// not an account id: ignore
			}
		}
		return result;
	}

	private async Task SetPairAsync(string a, string b, bool friends)
	{
		foreach ((string x, string y) in new[] { (a, b), (b, a) })
		{
			if (friends)
			{
				await ApiAsync("add_rosteritem", new { localuser = x, localhost = settings.Domain, user = y, host = settings.Domain, nick = "", groups = new[] { "Friends" }, subs = "both" });
			}
			else
			{
				await ApiAsync("delete_rosteritem", new { localuser = x, localhost = settings.Domain, user = y, host = settings.Domain });
			}
		}
	}

	private async Task<string?> ApiAsync(string command, object args)
	{
		using var req = new HttpRequestMessage(HttpMethod.Post, settings.AdminUrl.TrimEnd('/') + "/" + command)
		{
			Content = new StringContent(JsonSerializer.Serialize(args), Encoding.UTF8, "application/json"),
		};
		string credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.AdminUser}@{settings.Domain}:{settings.AdminSecret}"));
		req.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
		using HttpResponseMessage resp = await http.SendAsync(req);
		if (!resp.IsSuccessStatusCode)
		{
			logger.LogWarning("XMPP admin call {Command} answered {Status}.", command, (int)resp.StatusCode);
			return null;
		}
		return await resp.Content.ReadAsStringAsync();
	}
}
