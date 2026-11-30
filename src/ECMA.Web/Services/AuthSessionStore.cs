using System.Collections.Concurrent;
using ECMA.Domain.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;

namespace ECMA.Web.Services;

public sealed class AuthSessionStore(IClock clock) : ITicketStore
{
    private readonly ConcurrentDictionary<string, Session> Sessions = new();
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(30);

    public string Start()
    {
        var id = Guid.NewGuid().ToString("N");
        return id;
    }

    public bool TryTouch(string? id)
    {
        if (id is null || !Sessions.TryGetValue(id, out var session)) return false;

        lock (session)
        {
            var observedNow = clock.UtcNow;
            var now = observedNow > session.LastActivity ? observedNow : session.LastActivity;
            if (now - session.LastActivity >= IdleTimeout)
            {
                Sessions.TryRemove(KeyValuePair.Create(id, session));
                return false;
            }

            session.LastActivity = now;
            return true;
        }
    }

    public void End(string? id)
    {
        if (id is not null) Sessions.TryRemove(id, out _);
    }

    public Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        // Opportunistic cleanup bounds expired sessions without a background worker.
        foreach (var pair in Sessions)
            lock (pair.Value)
                if (clock.UtcNow - pair.Value.LastActivity >= IdleTimeout) Sessions.TryRemove(pair);
        var id = ticket.Principal.FindFirstValue("session_id") ?? Start();
        Sessions[id] = new Session(clock.UtcNow, Clone(ticket));
        return Task.FromResult(id);
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        if (Sessions.TryGetValue(key, out var session))
            lock (session)
            {
                session.Ticket = Clone(ticket);
                session.Ticket.Properties.IssuedUtc = new DateTimeOffset(session.LastActivity);
                session.Ticket.Properties.ExpiresUtc = new DateTimeOffset(session.LastActivity + IdleTimeout);
            }
        return Task.CompletedTask;
    }

    public Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        if (!Sessions.TryGetValue(key, out var session)) return Task.FromResult<AuthenticationTicket?>(null);
        lock (session)
        {
            if (clock.UtcNow - session.LastActivity >= IdleTimeout)
            {
                Sessions.TryRemove(KeyValuePair.Create(key, session));
                return Task.FromResult<AuthenticationTicket?>(null);
            }
            var ticket = Clone(session.Ticket);
            ticket.Properties.ExpiresUtc = new DateTimeOffset(session.LastActivity + IdleTimeout);
            return Task.FromResult<AuthenticationTicket?>(ticket);
        }
    }

    public Task RemoveAsync(string key) { End(key); return Task.CompletedTask; }
    public void Clear() => Sessions.Clear();
    private static AuthenticationTicket Clone(AuthenticationTicket ticket) => TicketSerializer.Default.Deserialize(TicketSerializer.Default.Serialize(ticket))!;

    private sealed class Session(DateTime lastActivity, AuthenticationTicket ticket)
    {
        public DateTime LastActivity { get; set; } = lastActivity;
        public AuthenticationTicket Ticket { get; set; } = ticket;
    }
}
