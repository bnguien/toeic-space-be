using ToeicSpace.Payment.Application.Models;
using ToeicSpace.Payment.Domain.Entities;

namespace ToeicSpace.Payment.Application.Interfaces.Repositories;

public interface IAdminTransactionReadRepository
{
    Task<AdminTransactionSearchResult> SearchAsync(AdminTransactionFilter filter, int page, int pageSize, CancellationToken ct);

    /// <summary>Every transfer linked to the order, newest first.</summary>
    Task<IReadOnlyList<PaymentTransaction>> ListByOrderAsync(Guid orderId, CancellationToken ct);
}
