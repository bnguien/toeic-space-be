using ToeicSpace.Payment.Application.DTOs.Transactions;

namespace ToeicSpace.Payment.Application.DTOs.Orders;

public sealed record AdminOrderDetailDto(AdminOrderDto Order, IReadOnlyList<AdminTransactionDto> Transactions);
