namespace CodeRacer.Server.Models;

/// <summary>A plain-text email to send.</summary>
public sealed record EmailMessage(string To, string Subject, string Body);
