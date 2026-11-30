namespace XpBro.Api.Services;

public interface ISteamOpenIdService
{
    bool IsConfigured { get; }

    SteamAuthorizationRequest CreateAuthorizationRequest(Guid userId);

    SteamAuthorizationState ValidateState(string state, string nonce);

    Task<string> CompleteAuthorization(
        IReadOnlyDictionary<string, string> openIdParameters,
        string state,
        CancellationToken cancellationToken);
}

public sealed record SteamAuthorizationRequest(string Url, string Nonce);

public sealed record SteamAuthorizationState(Guid UserId);
