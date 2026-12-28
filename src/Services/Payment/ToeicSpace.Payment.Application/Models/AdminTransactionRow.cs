using ToeicSpace.Payment.Domain.Entities;

namespace ToeicSpace.Payment.Application.Models;

public sealed record AdminTransactionRow(PaymentTransaction Transaction, string? OrderCode);
