namespace ToeicSpace.Payment.Application.Interfaces.Services;

public interface ICourseTitleReader
{
    /// <summary>Titles keyed by course ID. Empty when the Content service cannot answer: titles are only decoration.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetTitlesAsync(IReadOnlyCollection<Guid> courseIds, CancellationToken ct);
}
