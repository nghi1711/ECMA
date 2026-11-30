using ECMA.Domain.Enums;
using EMCA.Application.Services;
using Microsoft.AspNetCore.WebUtilities;

namespace ECMA.Web.Services;

public sealed class ReturnUrlAuthorizer(PublicEventService publicEvents, EventService events, UserManagementService users, ECMA.Domain.Interfaces.IClock clock)
{
    public async Task<string?> AuthorizeAsync(string? raw, Guid actorId, string role, CancellationToken ct = default)
    {
        var url = ReturnUrlPolicy.Canonicalize(raw);
        if (url is null) return null;
        var uri = new Uri("https://local" + url);
        var query = QueryHelpers.ParseQuery(uri.Query);
        if (query.Any(x => x.Value.Count != 1)) return null;
        string? Value(string key) => query.TryGetValue(key, out var values) ? values[0] : null;
        if (!QueryParameters.TryPage(Value("page"), out var page)) return null;
        if (uri.AbsolutePath == "/")
            return (await publicEvents.SearchAsync(new(Value("keyword"), Value("type"), Value("from"), Value("to"), Value("page")), ct)).IsSuccess ? url : null;
        if (uri.AbsolutePath == "/my-registrations" || uri.AbsolutePath.StartsWith("/account/", StringComparison.Ordinal)) return url;
        if (uri.AbsolutePath == "/admin/users")
            return (await users.ListAsync(actorId, Value("keyword"), Value("role"), Value("status"), page, ct)).IsSuccess ? url : null;
        if (!Enum.TryParse<UserRole>(role, out var parsedRole)) return null;
        if (uri.AbsolutePath == "/events/manage")
            return (await events.ListAsync(new(actorId, parsedRole), new(Value("keyword"), Value("type"), Value("status"), page), ct)).IsSuccess ? url : null;
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 2 && Guid.TryParse(segments[1], out var publicId))
            return (await publicEvents.GetAsync(actorId, publicId, ct)).IsSuccess ? url : null;
        if (uri.AbsolutePath == "/events/manage/create") return role is "Admin" or "Organizer" ? url : null;
        if (segments.Length >= 3 && Guid.TryParse(segments[2], out var eventId))
        {
            var item = await events.GetAsync(new(actorId, parsedRole), eventId, ct);
            if (item.IsFailure || !item.Value!.CanManage) return null;
            var suffix = string.Join('/', segments.Skip(3));
            return suffix switch
            {
                "" or "participants" or "check-in" => url,
                "edit-draft" or "agenda/add" when item.Value.Status == EffectiveEventStatus.Draft => url,
                "edit-published" or "cancel" when item.Value.Status == EffectiveEventStatus.Published && clock.UtcNow < item.Value.StartAt => url,
                _ => null
            };
        }
        return null;
    }
}
