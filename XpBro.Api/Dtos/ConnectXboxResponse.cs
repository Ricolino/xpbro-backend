namespace XpBro.Api.Dtos;

public sealed record ConnectXboxResponse
{
    public string AuthorizationUrl { get; init; } = string.Empty;
}
