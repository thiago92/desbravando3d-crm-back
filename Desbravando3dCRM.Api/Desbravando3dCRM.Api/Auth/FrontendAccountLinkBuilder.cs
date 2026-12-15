using Desbravando3dCRM.Application.Auth;

namespace Desbravando3dCRM.Api.Auth;

public sealed class FrontendAccountLinkBuilder(string? frontendBaseUrl) : IAccountLinkBuilder
{
    public bool IsConfigured => Uri.TryCreate(frontendBaseUrl, UriKind.Absolute, out var uri) &&
        uri.Scheme is "https" or "http";

    public string BuildPasswordLink(string token)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("AuthLinks:FrontendBaseUrl não configurado.");

        var baseUri = new Uri(frontendBaseUrl!.TrimEnd('/') + "/");
        return new Uri(baseUri, "redefinir-senha?token=" + Uri.EscapeDataString(token)).ToString();
    }
}
