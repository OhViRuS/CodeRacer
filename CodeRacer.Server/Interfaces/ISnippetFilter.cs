namespace CodeRacer.Server.Interfaces;

/// <summary>Decides whether a formatted code block makes a good typing challenge.</summary>
public interface ISnippetFilter
{
    bool IsSuitable(string code);
}
