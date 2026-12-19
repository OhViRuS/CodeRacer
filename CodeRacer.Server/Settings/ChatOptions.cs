namespace CodeRacer.Server.Settings;

/// <summary>Lobby chat settings bound from the "Chat" configuration section.</summary>
public class ChatOptions
{
    public const string SectionName = "Chat";

    /// <summary>
    /// Words hidden in the censored version of a message, in any letter case. A word ending in
    /// <c>*</c> also matches longer words that start with it, which covers endings
    /// (<c>kurv*</c> matches "kurva" and "kurvos"). A word starting with <c>~</c> is also found with spaces
    /// anywhere in it. Mark only words whose pieces never meet in normal text: "shit" is in "it's hit". Common disguises are found too, so "sh1t" needs no
    /// entry of its own.
    /// </summary>
    public string[] CensoredWords { get; set; } = [];
}
