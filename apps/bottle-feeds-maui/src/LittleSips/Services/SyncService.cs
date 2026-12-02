using LittleSips.Core;

namespace LittleSips.Services;

public sealed class SyncService(
    LocalDataStore dataStore,
    SupabaseGateway gateway,
    AuthSessionStore sessionStore)
{
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    public event EventHandler<AuthSession>? SessionRefreshed;

    public async Task<(AppData Data, AuthSession Session)> SyncAsync(
        AppData local,
        AuthSession session,
        CancellationToken cancellationToken = default)
    {
        await _syncLock.WaitAsync(cancellationToken);
        try
        {
            if (session.ExpiresAt <= DateTimeOffset.UtcNow.AddMinutes(1))
            {
                session = await gateway.RefreshAsync(session, cancellationToken);
                await sessionStore.SetAsync(session);
                SessionRefreshed?.Invoke(this, session);
            }

            var dataNamespace = $"user-{session.UserId:D}";
            var remote = await gateway.PullAsync(session, cancellationToken);
            var merged = DataMerger.Merge(local, remote);
            await dataStore.SaveAsync(dataNamespace, merged, markDirty: true);
            await gateway.PushAsync(session, merged, cancellationToken);
            await dataStore.MarkCleanAsync(dataNamespace);
            return (merged, session);
        }
        finally
        {
            _syncLock.Release();
        }
    }
}
