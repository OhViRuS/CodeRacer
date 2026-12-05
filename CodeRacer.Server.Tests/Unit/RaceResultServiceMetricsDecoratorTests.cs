using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Services;
using CodeRacer.Server.Tests.TestDoubles;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// The decorator counts a saved result only when the wrapped service saved one,
/// and passes every call and its answer through unchanged.
/// </summary>
public class RaceResultServiceMetricsDecoratorTests : IDisposable
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid ResultId = Guid.NewGuid();

    private readonly IRaceResultService _inner = Substitute.For<IRaceResultService>();
    private readonly MetricCollector<long> _resultsSaved;
    private readonly RaceResultServiceMetricsDecorator _service;

    private static CancellationToken Cancellation => CancellationToken.None;

    public RaceResultServiceMetricsDecoratorTests()
    {
        var meterFactory = TestMetrics.CreateMeterFactory();
        _resultsSaved = new MetricCollector<long>(meterFactory, CodeRacerMetrics.MeterName, "coderacer.race_results.saved");
        _service = new RaceResultServiceMetricsDecorator(_inner, new CodeRacerMetrics(meterFactory));
    }

    public void Dispose() => _resultsSaved.Dispose();

    [Fact]
    public async Task SaveRaceResult_Saved_ReturnsTheResultAndCountsIt()
    {
        var request = CreateRequest();
        var dto = CreateDto();
        _inner.SaveRaceResultAsync(UserId, request, Cancellation).Returns(dto);

        var saved = await _service.SaveRaceResultAsync(UserId, request, Cancellation);

        Assert.Same(dto, saved);
        var measurement = Assert.Single(_resultsSaved.GetMeasurementSnapshot());
        Assert.Equal(1, measurement.Value);
    }

    [Fact]
    public async Task SaveRaceResult_UnknownSnippet_CountsNothing()
    {
        var request = CreateRequest();
        _inner.SaveRaceResultAsync(UserId, request, Cancellation).Returns((RaceResultDto?)null);

        var saved = await _service.SaveRaceResultAsync(UserId, request, Cancellation);

        Assert.Null(saved);
        Assert.Empty(_resultsSaved.GetMeasurementSnapshot());
    }

    [Fact]
    public async Task ReadAndDeleteCalls_ArePassedThroughWithoutCounting()
    {
        var dto = CreateDto();
        IReadOnlyList<RaceResultDto> list = [dto];
        var from = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = from.AddDays(7);
        _inner.GetRaceResultByIdAsync(ResultId, UserId, Cancellation).Returns(dto);
        _inner.GetUserRaceResultsAsync(UserId, Cancellation).Returns(list);
        _inner.GetRecentRaceResultsAsync(UserId, 5, Cancellation).Returns(list);
        _inner.GetRaceResultsByDateRangeAsync(UserId, from, to, Cancellation).Returns(list);
        _inner.DeleteRaceResultAsync(ResultId, UserId, Cancellation).Returns(true);

        Assert.Same(dto, await _service.GetRaceResultByIdAsync(ResultId, UserId, Cancellation));
        Assert.Same(list, await _service.GetUserRaceResultsAsync(UserId, Cancellation));
        Assert.Same(list, await _service.GetRecentRaceResultsAsync(UserId, 5, Cancellation));
        Assert.Same(list, await _service.GetRaceResultsByDateRangeAsync(UserId, from, to, Cancellation));
        Assert.True(await _service.DeleteRaceResultAsync(ResultId, UserId, Cancellation));
        Assert.Empty(_resultsSaved.GetMeasurementSnapshot());
    }

    private static SaveRaceResultRequest CreateRequest() =>
        new(Guid.NewGuid(), TimeSpan.FromSeconds(30), TypingSpeed: 60, Accuracy: 95, Mistakes: 2);

    private static RaceResultDto CreateDto() =>
        new(ResultId, UserId, Guid.NewGuid(), TimeSpan.FromSeconds(30), 60, 95, 2, new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc));
}
