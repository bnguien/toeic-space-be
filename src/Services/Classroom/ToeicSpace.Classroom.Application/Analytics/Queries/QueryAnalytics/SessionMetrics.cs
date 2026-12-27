using ToeicSpace.Classroom.Application.Analytics.Common;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Analytics.Queries.QueryAnalytics;

/// <summary>Metrics over class sessions and their attendance. Dates are Vietnam days, like the timetable.</summary>
public static class SessionMetrics
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public static readonly IReadOnlyDictionary<string, string> StatusLabels = new Dictionary<string, string>
    {
        [nameof(SessionStatus.Scheduled)] = "sắp diễn ra",
        [nameof(SessionStatus.Completed)] = "đã dạy",
        [nameof(SessionStatus.Cancelled)] = "đã huỷ"
    };

    public static async Task<IReadOnlyList<AnalyticsGroup>> ComputeAsync(
        IClassroomAnalyticsReader reader,
        AnalyticsRequest request,
        CancellationToken cancellationToken)
    {
        var sessions = AnalyticsExecution.EnsureWithinLimit(
            await reader.GetSessionsAsync(Filter(request), cancellationToken));

        return AnalyticsGrouping.Aggregate(sessions, request.Dimensions,
            (dimension, fact) => dimension switch
            {
                AnalyticsDimensions.Status => fact.Status,
                AnalyticsDimensions.Class => fact.ClassId,
                _ => AnalyticsGrouping.TimeBucket(dimension, fact.StartAt + VietnamOffset)
            },
            group => (group.Count, group.Count, 0));
    }

    public static async Task<IReadOnlyList<AnalyticsGroup>> ComputeAbsenceAsync(
        IClassroomAnalyticsReader reader,
        AnalyticsRequest request,
        CancellationToken cancellationToken)
    {
        var records = AnalyticsExecution.EnsureWithinLimit(
            await reader.GetAttendanceAsync(Filter(request), cancellationToken));

        return AnalyticsGrouping.Aggregate(records, request.Dimensions,
            (dimension, fact) => dimension == AnalyticsDimensions.Class
                ? fact.ClassId
                : AnalyticsGrouping.TimeBucket(dimension, fact.SessionStartAt + VietnamOffset),
            group => (
                AnalyticsGrouping.Ratio(group.Count(IsAbsent), group.Count),
                group.Count,
                group.Select(fact => fact.StudentId).Distinct().Count()));
    }

    private static bool IsAbsent(AttendanceFact fact)
        => fact.Status is AttendanceStatus.Absent or AttendanceStatus.Excused;

    private static SessionFactFilter Filter(AnalyticsRequest request)
        => new(
            request.Range!.FromUtc - VietnamOffset,
            request.Range.ToUtcExclusive - VietnamOffset,
            request.ClassId);
}
