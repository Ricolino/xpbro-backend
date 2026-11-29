namespace XpBro.Api.Dtos;

public sealed record SaveSteamIdRequest
{
    public string SteamId { get; init; } = string.Empty;
}
