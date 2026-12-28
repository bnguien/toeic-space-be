using ToeicSpace.Payment.Application.DTOs.Transactions;
using ToeicSpace.Payment.Domain.Entities;

namespace ToeicSpace.Payment.Application.Mappings;

public static class AdminTransactionMappings
{
    private const string Mask = "••••";
    private const int VisibleCharacters = 4;

    public static AdminTransactionDto ToAdminDto(this PaymentTransaction transaction, string? orderCode)
        => new(transaction.Id, transaction.SePayId, transaction.OrderId, orderCode, transaction.PaymentReference,
            transaction.BankReferenceCode, transaction.TransferMemo, MaskAccount(transaction.AccountNumber),
            transaction.Amount, transaction.TransactionAt.AsUtc(), transaction.ReceivedAt.AsUtc(),
            transaction.Status.ToString());

    /// <summary>An account too short to hide anything is masked completely.</summary>
    private static string MaskAccount(string account) => account.Length switch
    {
        0 => string.Empty,
        <= VisibleCharacters => Mask,
        _ => Mask + account[^VisibleCharacters..]
    };
}
