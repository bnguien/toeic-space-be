namespace ToeicSpace.Payment.Application.DTOs.Transactions;

/// <summary>A bank transfer as admins see it. The account number is masked down to its last four characters.</summary>
public sealed record AdminTransactionDto(Guid Id, long SePayId, Guid? OrderId, string? OrderCode,
    string? PaymentReference, string? BankReferenceCode, string? TransferMemo, string AccountNumber, decimal Amount,
    DateTime TransactionAt, DateTime ReceivedAt, string Status);
