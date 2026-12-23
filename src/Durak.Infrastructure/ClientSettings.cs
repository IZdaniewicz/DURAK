namespace Durak.Infrastructure;

public sealed record ClientSettings(bool UseMock, string BaseAddress)
{
    public Uri GetBaseUri()
    {
        if (!Uri.TryCreate(BaseAddress, UriKind.Absolute, out Uri? uri) ||
            uri.Scheme is not ("http" or "https") || uri.Query != "" || uri.Fragment != "")
            throw new Durak.Application.DurakApiException("Check BaseAddress in clientsettings.json.");

        return new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
    }
}
