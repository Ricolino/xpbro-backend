namespace XpBro.Api.Dtos;

public sealed record UpdateBggUsernameRequest
{
    public string Username { get; init; } = string.Empty;
}
