using ToeicSpace.Payment.Application.Models;
using ToeicSpace.Payment.Domain.Entities;

namespace ToeicSpace.Payment.Application.Interfaces.Repositories;

public interface IAdminOrderReadRepository
{
    Task<AdminOrderSearchResult> SearchAsync(AdminOrderFilter filter, int page, int pageSize, CancellationToken ct);
    Task<PurchaseOrder?> GetAsync(Guid id, CancellationToken ct);
}
