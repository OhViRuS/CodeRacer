namespace CodeRacer.Server.Interfaces;

/// <summary>Hides swear words in chat text.</summary>
public interface IChatCensor
{
    /// <summary>Returns the text with every censored word replaced by asterisks.</summary>
    string Censor(string text);
}
