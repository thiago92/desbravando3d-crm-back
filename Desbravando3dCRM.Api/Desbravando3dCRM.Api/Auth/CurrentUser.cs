using Desbravando3dCRM.Domain.Entities;

namespace Desbravando3dCRM.Api.Auth;

// Apenas a validação da sessão preenche o vínculo desta requisição.
public sealed class CurrentUser
{
    private User? _user;
    public User Value
    {
        get => _user ?? throw new UnauthorizedAccessException();
        internal set => _user = value;
    }
}
