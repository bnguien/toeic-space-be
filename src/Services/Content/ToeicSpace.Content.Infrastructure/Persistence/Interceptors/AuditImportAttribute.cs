namespace ToeicSpace.Content.Infrastructure.Persistence.Interceptors;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AuditImportAttribute(string category) : Attribute
{
    public string Category { get; } = category;
}
