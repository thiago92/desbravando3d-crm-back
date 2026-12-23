using System.Security.Cryptography;
using System.Text;
using Desbravando3dCRM.Application.Auth;
using Desbravando3dCRM.Domain.Entities;
using Desbravando3dCRM.Domain.Interfaces;

namespace Desbravando3dCRM.Application.Services;

public sealed class AccountLinksService(IUserRepository userRepository, IAccountTokenRepository accountTokenRepository,
    IPasswordHasher passwords, IAccountEmailSender email, IAccountLinkBuilder links)
{
    public bool IsConfigured => email.IsConfigured && links.IsConfigured;

    public async Task<UserResponse> InviteAsync(User actor, InviteUserRequest request,
        CancellationToken cancellationToken = default)
    {
        RequireConfigured();
        ArgumentNullException.ThrowIfNull(request);
        var now = DateTime.UtcNow;
        var user = request.IsAdmin
            ? User.InviteAdmin(actor.CompanyId, request.Name, request.Email, now)
            : User.Invite(actor.CompanyId, request.Name, request.Email, request.Permissions, now);

        if (await userRepository.GetByEmailAsync(user.Email, cancellationToken) is not null)
            throw new ArgumentException("Este e-mail já está cadastrado.", nameof(request));

        await userRepository.AddAsync(user, actor, cancellationToken);
        await SendActionLinkAsync(user, AccountTokenPurpose.Invite, cancellationToken);
        return UserResponse.From(user);
    }

    public async Task<bool> ResendInviteAsync(Guid companyId, Guid userId, CancellationToken cancellationToken = default)
    {
        RequireConfigured();
        var user = await userRepository.GetCompanyUserAsync(companyId, userId, cancellationToken);
        if (user is null || !user.IsActive || user.PasswordHash is not null)
            return false;

        await SendActionLinkAsync(user, AccountTokenPurpose.Invite, cancellationToken);
        return true;
    }

    public async Task RequestPasswordResetAsync(string emailAddress,
        CancellationToken cancellationToken = default)
    {
        RequireConfigured();
        if (string.IsNullOrWhiteSpace(emailAddress)) return;
        var user = await userRepository.GetByEmailAsync(emailAddress.Trim().ToLowerInvariant(), cancellationToken);
        if (user is null || !user.IsActive || user.PasswordHash is null) return;
        await SendActionLinkAsync(user, AccountTokenPurpose.Reset, cancellationToken);
    }

    public async Task<bool> SetPasswordAsync(SetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Token) || request.Token.Length is < 20 or > 128 ||
            string.IsNullOrWhiteSpace(request.Password) || request.Password.Length is < 12 or > 1024)
            return false;

        var tokenHash = HashToken(request.Token);
        var now = DateTime.UtcNow;
        foreach (var purpose in new[] { AccountTokenPurpose.Invite, AccountTokenPurpose.Reset })
        {
            var user = await accountTokenRepository.FindUserAsync(purpose, tokenHash, now, cancellationToken);
            if (user is null || !user.IsActive) continue;

            user.SetPasswordHash(passwords.Hash(user, request.Password), now);
            return await accountTokenRepository.ConsumeAndSetPasswordAsync(
                purpose, tokenHash, user, now, cancellationToken);
        }

        return false;
    }

    private async Task SendActionLinkAsync(User user, string purpose, CancellationToken cancellationToken)
    {
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var hash = HashToken(rawToken);
        var expires = DateTime.UtcNow.AddHours(purpose == AccountTokenPurpose.Invite ? 24 : 1);
        await accountTokenRepository.CreateAsync(user.Id, user.SessionVersion, purpose, hash, expires, cancellationToken);

        var url = links.BuildPasswordLink(rawToken);
        var isInvite = purpose == AccountTokenPurpose.Invite;
        var subject = isInvite ? "Convite para o CRM Desbravando3D" : "Redefinir senha do CRM Desbravando3D";
        var body = isInvite
            ? $"Olá, {user.Name}. Para criar sua senha e acessar o CRM, abra este link (válido por 24 horas): {url}"
            : $"Olá, {user.Name}. Para redefinir sua senha, abra este link (válido por 1 hora): {url}. Se você não solicitou isso, ignore esta mensagem.";
        try
        {
            await email.SendAsync(user.Email, subject, body, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new EmailDeliveryException(user.Id, ex);
        }
    }

    private void RequireConfigured()
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Envio de e-mail ou URL do frontend não configurados.");
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
