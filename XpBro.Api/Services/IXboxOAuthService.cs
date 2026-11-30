namespace XpBro.Api.Services;

public interface IXboxOAuthService
{
    bool IsConfigured { get; }

    XboxAuthorizationRequest CreateAuthorizationRequest(Guid userId);

    XboxAuthorizationState ValidateState(string state, string nonce);

    Task<XboxProfileIdentity> CompleteAuthorization(
        string code,
        string codeVerifier,
        CancellationToken cancellationToken);
}

public sealed record XboxAuthorizationRequest(string Url, string Nonce);

public sealed record XboxAuthorizationState(Guid UserId, string CodeVerifier);

public sealed record XboxProfileIdentity(string Xuid, string Gamertag);
