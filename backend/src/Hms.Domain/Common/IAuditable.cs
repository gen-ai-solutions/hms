namespace Hms.Domain.Common;

/// <summary>
/// Marks records whose every create, change and delete is written to the audit log
/// automatically (who, what, when, before and after). Reading such a record is logged
/// explicitly by the code that shows it.
/// </summary>
public interface IAuditable
{
    Guid Id { get; }
}
