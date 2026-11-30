namespace G_Pokefarm;

internal static class PersonalVoteUrl
{
    internal static Uri? Validate(string? value) => value?.Length <= 2048 &&
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
        uri.Host is "idlehub.io" or "www.idlehub.io" && uri.UserInfo.Length == 0 && uri.IsDefaultPort ? uri : null;
}
