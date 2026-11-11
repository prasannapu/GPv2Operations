using Microsoft.AspNetCore.Identity;

namespace IncidentIntelligence.Api.Authentication;

public interface ILocalAuthenticationService
{
    bool ValidateCredentials(string username, string password);
    string Username { get; }
}

public sealed class LocalAuthenticationService : ILocalAuthenticationService
{
    private readonly string _username;
    private readonly string _passwordHash;
    private readonly PasswordHasher<string> _passwordHasher = new();

    public LocalAuthenticationService(string username, string password)
    {
        _username = username;
        _passwordHash = _passwordHasher.HashPassword(username, password);
    }

    public string Username => _username;

    public bool ValidateCredentials(string username, string password)
    {
        var passwordIsValid = _passwordHasher.VerifyHashedPassword(
            _username, _passwordHash, password) != PasswordVerificationResult.Failed;
        return passwordIsValid && string.Equals(username.Trim(), _username, StringComparison.OrdinalIgnoreCase);
    }
}
