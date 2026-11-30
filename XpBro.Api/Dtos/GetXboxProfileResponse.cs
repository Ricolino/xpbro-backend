namespace XpBro.Api.Dtos;

public sealed record GetXboxProfileResponse
{
    public string Gamertag { get; init; } = string.Empty;

    public bool Configured { get; init; }

    public bool Connected { get; init; }
}
