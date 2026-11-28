namespace XpBro.Api.Dtos;

public sealed record GetBggProfileResponse
{
    public string Username { get; init; } = string.Empty;

    public bool Configured => !string.IsNullOrWhiteSpace(Username);
}
