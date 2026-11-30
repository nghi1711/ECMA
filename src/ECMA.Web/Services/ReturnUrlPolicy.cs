namespace ECMA.Web.Services;

public static class ReturnUrlPolicy
{
    private static readonly HashSet<string> AllowedGetPaths = new(StringComparer.Ordinal)
    {
        "/", "/account/profile", "/account/change-password", "/my-registrations", "/events/manage", "/events/manage/create", "/admin/users"
    };

    public static string? Canonicalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl) || value.Contains('\\')) return null;

        string decoded = value;
        for (var i = 0; i < 4; i++)
        {
            string next;
            try { next = Uri.UnescapeDataString(decoded); }
            catch (UriFormatException) { return null; }
            if (next == decoded) break;
            decoded = next;
        }

        if (!decoded.StartsWith('/') || decoded.StartsWith("//") || decoded.Contains('\\') || decoded.Any(char.IsControl) ||
            !Uri.TryCreate("https://local" + decoded, UriKind.Absolute, out var uri) || uri.Host != "local" ||
            !AllowedGetPaths.Contains(uri.AbsolutePath) && !IsPublicEventDetails(uri.AbsolutePath) && !IsManagementPath(uri.AbsolutePath)) return null;

        return uri.PathAndQuery + uri.Fragment;
    }

    // Guest "register" on event details: /events/{id} with a lowercase GUID (FR-SRCH-02, SRS §4.1).
    private static bool IsPublicEventDetails(string path) =>
        path.StartsWith("/events/", StringComparison.Ordinal) && Guid.TryParseExact(path["/events/".Length..], "D", out var id) &&
        path == "/events/" + id.ToString("D");

    private static bool IsManagementPath(string path)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || parts[0] != "events" || parts[1] != "manage" || !Guid.TryParseExact(parts[2], "D", out var id) || parts[2] != id.ToString("D")) return false;
        return string.Join('/', parts.Skip(3)) is "" or "participants" or "check-in" or "edit-draft" or "edit-published" or "cancel" or "agenda/add";
    }
}
