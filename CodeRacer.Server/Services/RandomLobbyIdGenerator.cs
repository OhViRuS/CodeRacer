using System.Security.Cryptography;
using CodeRacer.Server.Interfaces;

namespace CodeRacer.Server.Services;

/// <summary>
/// Random <see cref="LobbyIdLength"/>-character codes from a cryptographically secure source,
/// so lobby codes cannot be guessed from earlier ones.
/// </summary>
public sealed class RandomLobbyIdGenerator : ILobbyIdGenerator
{
    public const int LobbyIdLength = 6;

    // Leaves out characters that are easy to confuse: O and 0, I and 1.
    public const string IdCharacters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public string Generate()
    {
        Span<char> id = stackalloc char[LobbyIdLength];
        for (var i = 0; i < id.Length; i++)
        {
            id[i] = IdCharacters[RandomNumberGenerator.GetInt32(IdCharacters.Length)];
        }

        return new string(id);
    }
}
