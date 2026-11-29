using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Memory;

namespace OrlaDesk.Api.Security;

internal sealed class SessionTicketStore : ITicketStore, IDisposable
{
    private const int MaxSessions = 2048;
    private const int MaxTicketBytes = 16 * 1024;
    private readonly MemoryCache _sessions = new(new MemoryCacheOptions { SizeLimit = MaxSessions });
    private readonly object _gate = new();

    public Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = Guid.NewGuid().ToString("N");
        var encoded = TicketSerializer.Default.Serialize(ticket);
        if (encoded.Length > MaxTicketBytes || ticket.Properties.ExpiresUtc is not DateTimeOffset expiresAt
            || expiresAt <= DateTimeOffset.UtcNow)
        {
            throw new SessionCapacityException();
        }

        lock (_gate)
        {
            if (_sessions.Count >= MaxSessions)
            {
                _sessions.Compact(0);
            }

            if (_sessions.Count >= MaxSessions)
            {
                throw new SessionCapacityException();
            }

            Save(key, new SessionEntry(encoded, expiresAt));
        }

        return Task.FromResult(key);
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        lock (_gate)
        {
            if (!_sessions.TryGetValue<SessionEntry>(key, out var current) || current is null)
            {
                return Task.CompletedTask;
            }

            var requested = ticket.Properties.ExpiresUtc;
            var expiration = requested.HasValue && requested.Value < current.ExpiresAt
                ? requested.Value
                : current.ExpiresAt;
            ticket.Properties.ExpiresUtc = expiration;
            var encoded = TicketSerializer.Default.Serialize(ticket);
            if (encoded.Length > MaxTicketBytes || expiration <= DateTimeOffset.UtcNow)
            {
                _sessions.Remove(key);
                return Task.CompletedTask;
            }

            Save(key, new SessionEntry(encoded, expiration));
        }

        return Task.CompletedTask;
    }

    public Task<AuthenticationTicket?> RetrieveAsync(string key) => Task.FromResult(
        _sessions.TryGetValue<SessionEntry>(key, out var entry) && entry is not null
            ? TicketSerializer.Default.Deserialize(entry.Encoded)
            : null);

    public Task RemoveAsync(string key)
    {
        lock (_gate)
        {
            _sessions.Remove(key);
        }

        return Task.CompletedTask;
    }

    public void Dispose() => _sessions.Dispose();

    private void Save(string key, SessionEntry entry) => _sessions.Set(key, entry,
        new MemoryCacheEntryOptions
        {
            AbsoluteExpiration = entry.ExpiresAt,
            Priority = CacheItemPriority.NeverRemove,
            Size = 1
        });

    private sealed record SessionEntry(byte[] Encoded, DateTimeOffset ExpiresAt);
}

internal sealed class SessionCapacityException : InvalidOperationException;
