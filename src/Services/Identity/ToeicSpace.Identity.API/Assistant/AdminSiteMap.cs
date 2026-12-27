namespace ToeicSpace.Identity.API.Assistant;

/// <param name="About">What the admin can do there, so the assistant picks the right page.</param>
public sealed record AdminSitePage(string Title, string Path, string? About = null);

/// <summary>
/// The admin pages the assistant may link to. Only pages that work are listed: a link to an unfinished page is worse than
/// none. Paths are the routes of the admin site (adminNav.ts in the frontend).
/// </summary>
public static class AdminSiteMap
{
    public static readonly IReadOnlyList<AdminSitePage> Pages =
    [
        new("Tổng quan quản trị", "/admin", "số liệu chung của hệ thống"),
        new("Trợ lý AI", "/admin/assistant", "hỏi đáp số liệu, soạn thao tác"),
        new("Tổng quan giáo viên", "/admin/teachers"),
        new("Danh sách giáo viên", "/admin/teachers/list", "tìm, tạo, sửa, khoá tài khoản giáo viên"),
        new("Lịch dạy giáo viên", "/admin/teachers/schedule", "xem và xếp lịch buổi học"),
        new("Hoạt động giáo viên", "/admin/teachers/activities"),
        new("Phê duyệt giáo viên", "/admin/teachers/approval", "duyệt hoặc từ chối đơn đăng ký dạy"),
        new("Khoá học của giáo viên", "/admin/teachers/courses"),
        new("Tổng quan học viên", "/admin/students"),
        new("Danh sách học viên", "/admin/students/list", "tìm, tạo, sửa, khoá tài khoản học viên"),
        new("Hoạt động học", "/admin/students/activities"),
        new("Hiệu quả học tập", "/admin/students/performance"),
        new("Tổng quan khoá học", "/admin/courses"),
        new("Danh sách khoá học", "/admin/courses/list", "tạo, sửa, xuất bản khoá học, chỉnh học phí"),
        new("Chi tiết khoá học", "/admin/courses/list/{id}"),
        new("Khoá học lưu trữ", "/admin/courses/lifecycle"),
        new("Mã giảm giá", "/admin/courses/coupons", "tạo, sửa, bật tắt mã giảm giá"),
        new("Khuyến mãi", "/admin/courses/promotions", "chương trình giảm giá theo khoá học"),
        new("Tổng quan lớp học", "/admin/classes"),
        new("Danh sách lớp học", "/admin/classes/list", "tạo, sửa lớp, xếp giáo viên, ghi danh"),
        new("Chi tiết lớp học", "/admin/classes/list/{id}"),
        new("Báo cáo học tập", "/admin/classes/reports", "điểm và chuyên cần theo lớp"),
        new("Cơ sở và phòng học", "/admin/classes/facilities"),
        new("Lớp lưu trữ và đã xoá", "/admin/classes/lifecycle"),
        new("Tổng quan ngân hàng đề", "/admin/exams"),
        new("Đề thi", "/admin/exams/list", "xuất bản, lưu trữ đề và bộ luyện tập"),
        new("Nhóm câu hỏi", "/admin/exams/passages"),
        new("Part 1", "/admin/exams/part-1", "câu hỏi mô tả hình ảnh"),
        new("Part 2", "/admin/exams/part-2", "câu hỏi hỏi đáp"),
        new("Part 3", "/admin/exams/part-3", "câu hỏi hội thoại"),
        new("Part 4", "/admin/exams/part-4", "câu hỏi bài nói"),
        new("Part 5", "/admin/exams/part-5", "câu hỏi điền câu"),
        new("Part 6", "/admin/exams/part-6", "câu hỏi điền đoạn văn"),
        new("Part 7", "/admin/exams/part-7", "câu hỏi đọc hiểu"),
        new("Tất cả tài khoản", "/admin/system/users"),
        new("Quản trị viên", "/admin/system/admins"),
        new("Vai trò và quyền", "/admin/system/roles"),
        new("Thông báo", "/admin/system/notifications"),
        new("Nhật ký quản trị", "/admin/system/audit-log", "ai đã thay đổi gì, lúc nào"),
        new("Cài đặt hệ thống", "/admin/system/config"),
        new("Hồ sơ tài khoản", "/admin/users/{id}")
    ];
}
