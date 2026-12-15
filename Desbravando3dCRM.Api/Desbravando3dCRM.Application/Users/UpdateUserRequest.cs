namespace Desbravando3dCRM.Application.Users;

public sealed record UpdateUserRequest(string Name, string Email, IReadOnlyList<string> Permissions);
