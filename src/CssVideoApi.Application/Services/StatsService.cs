using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Dtos;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Application.Services;

/// <summary>
/// Статистика сервиса: /api/stats — счётчики задач, кадров, байтов, глубина очереди.
/// </summary>
public sealed class StatsService(
    IRenderJobRepository jobs,
    IScenarioRepository scenarios,
    IRenderQueue queue,
    AppRuntimeInfo runtime,
    IClock clock)
{
    public async Task<StatsDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var jobList = await jobs.ListAsync(cancellationToken: cancellationToken);
        var scenarioList = await scenarios.ListAsync(cancellationToken);

        var byStatus = Enum.GetValues<RenderStatus>()
            .ToDictionary(s => s.ToString(), s => jobList.Count(j => j.Status == s));

        return new StatsDto
        {
            TotalJobs = jobList.Count,
            JobsByStatus = byStatus,
            ScenariosStored = scenarioList.Count,
            FramesRendered = jobList.Sum(j => j.FrameCount ?? 0),
            BytesProduced = jobList.Sum(j => j.OutputSizeBytes ?? 0),
            QueueDepth = queue.PendingCount,
            UptimeSeconds = Math.Round(runtime.UptimeSeconds(clock), 1),
        };
    }
}
