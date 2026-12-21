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

/// <summary>
/// A record holding clinical content (notes, diagnoses, prescriptions). The audit log
/// keeps who changed it, when and which fields, but never the values, because
/// management reads the audit log and must not see clinical notes.
/// </summary>
public interface IClinicalRecord : IAuditable;
