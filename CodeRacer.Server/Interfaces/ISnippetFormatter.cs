namespace CodeRacer.Server.Interfaces;

/// <summary>Turns a raw code block into the text the player will type.</summary>
public interface ISnippetFormatter
{
    string Format(string code);
}
