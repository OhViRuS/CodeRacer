using System.Diagnostics.Metrics;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Services;

/// <summary>
/// CodeRacer's own live metrics, published on the <see cref="MeterName"/> meter. They are recorded by the
/// metrics decorators around the lobby manager and the race result service, so those classes stay unchanged.
/// They are exported at /metrics (Prometheus format) next to the built-in ASP.NET Core, SignalR and
/// EF Core metrics, and can also be watched with <c>dotnet-counters monitor -n CodeRacer.Server --counters CodeRacer</c>.
/// Registered as a singleton; the meter comes from <see cref="IMeterFactory"/>, so tests can collect
/// the values with a MetricCollector.
/// </summary>
public sealed class CodeRacerMetrics : ICodeRacerMetrics
{
    public const string MeterName = "CodeRacer";

    private const string LanguageTag = "language";

    private readonly UpDownCounter<int> _activeLobbies;
    private readonly Counter<long> _racesStarted;
    private readonly Counter<long> _racesFinished;
    private readonly Counter<long> _raceResultsSaved;

    public CodeRacerMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);

        _activeLobbies = meter.CreateUpDownCounter<int>(
            "coderacer.lobbies.active",
            unit: "{lobby}",
            description: "Multiplayer lobbies that are currently open.");

        _racesStarted = meter.CreateCounter<long>(
            "coderacer.races.started",
            unit: "{race}",
            description: "Multiplayer races started, by programming language.");

        _racesFinished = meter.CreateCounter<long>(
            "coderacer.races.finished",
            unit: "{race}",
            description: "Multiplayer races in which every remaining player finished.");

        _raceResultsSaved = meter.CreateCounter<long>(
            "coderacer.race_results.saved",
            unit: "{result}",
            description: "Race results saved.");
    }

    public void LobbyOpened() => _activeLobbies.Add(1);

    public void LobbyClosed() => _activeLobbies.Add(-1);

    public void RaceStarted(ProgrammingLanguage language) =>
        _racesStarted.Add(1, new KeyValuePair<string, object?>(LanguageTag, language.ToString()));

    public void RaceFinished() => _racesFinished.Add(1);

    public void RaceResultSaved() => _raceResultsSaved.Add(1);
}
