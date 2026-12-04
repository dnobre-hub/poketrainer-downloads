namespace G_Pokefarm;

internal static class PersonalVoteUrl
{
    internal static Uri? Validate(string? value) => value?.Length <= 2048 &&
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
        uri.Host is "idlehub.io" or "www.idlehub.io" && uri.UserInfo.Length == 0 && uri.IsDefaultPort ? uri : null;

    // IdleHub signs in through these official providers. No external native bridge
    // or system-browser handoff is granted to any of these pages.
    internal static Uri? ValidateNavigation(string? value) => value?.Length <= 8192 &&
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
        uri.Host is "idlehub.io" or "www.idlehub.io" or "accounts.google.com" or "discord.com" &&
        uri.UserInfo.Length == 0 && uri.IsDefaultPort ? uri : null;
}
