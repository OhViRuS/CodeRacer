using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;

namespace CodeRacer.Server.Services;

/// <summary>
/// Decorator that counts saved race results around another <see cref="IRaceResultService"/>.
/// Every call is passed to the wrapped service unchanged, so <see cref="RaceResultService"/>
/// did not have to change to be measured.
/// </summary>
public sealed class RaceResultServiceMetricsDecorator(IRaceResultService inner, ICodeRacerMetrics metrics)
    : IRaceResultService
{
    private readonly IRaceResultService _inner = inner;
    private readonly ICodeRacerMetrics _metrics = metrics;

    public async Task<RaceResultDto?> SaveRaceResultAsync(
        Guid? userId,
        SaveRaceResultRequest request,
        CancellationToken cancellationToken)
    {
        var saved = await _inner.SaveRaceResultAsync(userId, request, cancellationToken);
        if (saved is not null)
        {
            _metrics.RaceResultSaved();
        }

        return saved;
    }

    public Task<RaceResultDto?> GetRaceResultByIdAsync(Guid resultId, Guid userId, CancellationToken cancellationToken) =>
        _inner.GetRaceResultByIdAsync(resultId, userId, cancellationToken);

    public Task<IReadOnlyList<RaceResultDto>> GetUserRaceResultsAsync(Guid userId, CancellationToken cancellationToken) =>
        _inner.GetUserRaceResultsAsync(userId, cancellationToken);

    public Task<IReadOnlyList<RaceResultDto>> GetRecentRaceResultsAsync(
        Guid userId,
        int count,
        CancellationToken cancellationToken) =>
        _inner.GetRecentRaceResultsAsync(userId, count, cancellationToken);

    public Task<IReadOnlyList<RaceResultDto>> GetRaceResultsByDateRangeAsync(
        Guid userId,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken) =>
        _inner.GetRaceResultsByDateRangeAsync(userId, from, to, cancellationToken);

    public Task<bool> DeleteRaceResultAsync(Guid resultId, Guid userId, CancellationToken cancellationToken) =>
        _inner.DeleteRaceResultAsync(resultId, userId, cancellationToken);
}
