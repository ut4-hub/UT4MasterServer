using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UT4MasterServer.Common;
using UT4MasterServer.Models.Database;
using UT4MasterServer.Services.Scoped;
using UT4MasterServer.Services.Singleton;

namespace UT4MasterServer.Services.Hosted;

/// <summary>
/// Regular full comparison: for everybody who has an open XMPP session, the roster must equal the accepted friends.
/// This repairs pushes that were missed (chat server down, master restarted, ...).
/// </summary>
public sealed class XmppFullSyncService : BackgroundService
{
	private readonly IServiceProvider services;
	private readonly XmppRosterSyncService sync;
	private readonly ILogger<XmppFullSyncService> logger;

	public XmppFullSyncService(IServiceProvider services, XmppRosterSyncService sync, ILogger<XmppFullSyncService> logger)
	{
		this.services = services;
		this.sync = sync;
		this.logger = logger;
	}

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		if (!sync.Enabled)
		{
			return;
		}
		TimeSpan period = TimeSpan.FromMinutes(Math.Max(1, sync.Settings.FullSyncMinutes));
		while (!stoppingToken.IsCancellationRequested)
		{
			try
			{
				await Task.Delay(period, stoppingToken);
				await RunOnceAsync();
			}
			catch (OperationCanceledException)
			{
				return;
			}
			catch (Exception ex)
			{
				logger.LogWarning("XMPP full comparison failed ({Kind}).", ex.GetType().Name);
			}
		}
	}

	public async Task RunOnceAsync()
	{
		foreach (EpicID account in await sync.ConnectedAccountsAsync())
		{
			using IServiceScope scope = services.CreateScope();
			var friends = scope.ServiceProvider.GetRequiredService<FriendService>();
			await sync.ReconcileAsync(account, await friends.GetAcceptedFriendIdsAsync(account));
		}
	}
}
