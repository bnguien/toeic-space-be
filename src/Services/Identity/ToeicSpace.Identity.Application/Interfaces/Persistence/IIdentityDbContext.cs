using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Domain.Entities;

namespace ToeicSpace.Identity.Application.Interfaces.Persistence;

/// <summary>
/// Identity queries and tracked admin changes. Save through the shared user unit of work.
/// </summary>
public interface IIdentityDbContext
{
    DbSet<User> Users { get; }
    DbSet<TeacherApplication> TeacherApplications { get; }
    DbSet<SystemSettings> SystemSettings { get; }

    DbSet<UserToken> UserTokens { get; }

    DbSet<UserOAuth> UserOAuthAccounts { get; }
}
