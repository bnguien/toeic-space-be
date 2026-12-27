using System.Globalization;
using System.Text;

namespace ToeicSpace.Identity.API.Assistant.Actions;

/// <summary>How values read on the confirmation card.</summary>
internal static class AdminActionText
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    private static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal)
    {
        ["Draft"] = "Bản nháp",
        ["Active"] = "Đang hoạt động",
        ["Paused"] = "Tạm dừng",
        ["Completed"] = "Đã kết thúc",
        ["Archived"] = "Đã lưu trữ",
        ["Published"] = "Đã xuất bản",
        ["Suspended"] = "Đang khoá",
        ["Inactive"] = "Chưa xác thực",
        ["Scheduled"] = "Đã lên lịch",
        ["Cancelled"] = "Đã huỷ",
        ["Online"] = "Trực tuyến",
        ["Offline"] = "Tại phòng học"
    };

    public static string Label(string? value) => value is null ? "—" : Labels.GetValueOrDefault(value, value);

    public static string Money(decimal value) => $"{value.ToString("#,##0", Vietnamese)}đ";

    public static string Date(DateOnly value) => value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    public static string Moment(DateTime utc)
        => AdminActionArguments.ToLocal(utc).ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture);

    public static string Iso(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Iso(DateTime utc)
        => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    public static string WithoutAccents(string text)
        => string.Concat(text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD)
            .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark));

    /// <summary>Enough of an email to tell two people apart; the full address stays inside TOEIC Space.</summary>
    public static string MaskEmail(string? email)
    {
        var at = email?.IndexOf('@') ?? -1;
        return at <= 0 ? "" : $"{email![..Math.Min(2, at)]}***{email[at..]}";
    }
}
