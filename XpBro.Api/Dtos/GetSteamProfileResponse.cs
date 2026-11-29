namespace XpBro.Api.Dtos;

public sealed record GetSteamProfileResponse
{
    public string SteamId { get; init; } = string.Empty;

    public string PersonaName { get; init; } = string.Empty;

    public string ProfileUrl { get; init; } = string.Empty;

    public string Avatar { get; init; } = string.Empty;

    public string AvatarMedium { get; init; } = string.Empty;

    public string AvatarFull { get; init; } = string.Empty;

    public int Visibility { get; init; }

    public bool Configured => !string.IsNullOrWhiteSpace(SteamId);
}
