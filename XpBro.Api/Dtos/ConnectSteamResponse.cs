namespace XpBro.Api.Dtos;

public sealed record ConnectSteamResponse
{
    public string AuthorizationUrl { get; init; } = string.Empty;
}
