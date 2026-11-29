namespace XpBro.Api.Dtos;

public sealed record TestSteamConnectionResponse
{
    public bool Success { get; set; }

    public bool UserExists { get; set; }

    public bool ProfileAccessible { get; set; }

    public bool ApiReachable { get; set; }

    public int GamesCount { get; set; }

    public int ImportedGamesCount { get; set; }

    public string PersonaName { get; set; } = string.Empty;

    public string AvatarUrl { get; set; } = string.Empty;

    public string ProfileUrl { get; set; } = string.Empty;

    public int Visibility { get; set; }
}
