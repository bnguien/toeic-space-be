using Microsoft.EntityFrameworkCore;
using ToeicSpace.Content.Application.Common.Pagination;
using ToeicSpace.Content.Application.DTOs.Courses;
using ToeicSpace.Content.Application.Interfaces.Repositories;

namespace ToeicSpace.Content.Infrastructure.Persistence.Repositories;

public sealed class TeacherCourseReader(ContentDbContext db) : ITeacherCourseReader
{
    public async Task<PagedResult<TeacherCourseDto>> SearchAsync(string? search, Guid? teacherId,
        bool unassigned, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Courses.AsNoTracking();
        if (unassigned || teacherId.HasValue) query = query.Where(x => x.TeacherId == teacherId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Title.Contains(term) || x.Code.Contains(term));
        }
        var offset = (page - 1) * pageSize;
        var rows = await query.OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.Id)
            .Skip(offset).Take(pageSize).Select(x => new TeacherCourseDto(x.Id, x.Code, x.Title,
                x.Status, x.TeacherId, x.Version, x.UpdatedAt)).ToListAsync(ct);
        var total = rows.Count < pageSize && (offset == 0 || rows.Count > 0)
            ? offset + rows.Count : await query.CountAsync(ct);
        return new(rows, page, pageSize, total);
    }
}
