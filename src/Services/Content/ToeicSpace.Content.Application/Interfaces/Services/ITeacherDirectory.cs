namespace ToeicSpace.Content.Application.Interfaces.Services;

public interface ITeacherDirectory
{
    Task<bool> CanAssignAsync(Guid? teacherId, CancellationToken ct);
}
