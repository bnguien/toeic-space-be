namespace ToeicSpace.Identity.Infrastructure.Persistence.Interceptors;

/// <summary>Opt administrative endpoints into account auditing, excluding self-service profile edits.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AuditUserChangesAttribute : Attribute;
