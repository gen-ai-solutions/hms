namespace Hms.Domain.Common;

/// <summary>
/// Base type for everything the system stores with its own identity
/// (a hospital, a patient, an appointment, ...).
/// </summary>
/// <remarks>
/// Ids are version 7 GUIDs. A v7 GUID starts with a timestamp, so new ids sort
/// after older ones. That keeps PostgreSQL's primary key index compact (new rows
/// land at the end of the index instead of at random places) while still letting
/// any part of the system create an id without asking the database first.
/// Two entities are equal when they are the same type and have the same id.
/// </remarks>
public abstract class Entity : IEquatable<Entity>
{
    protected Entity()
        : this(Guid.CreateVersion7())
    {
    }

    protected Entity(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("An entity id cannot be empty.", nameof(id));
        }

        Id = id;
    }

    /// <summary>The entity's unique, time-ordered id.</summary>
    public Guid Id { get; private init; }

    public bool Equals(Entity? other) =>
        other is not null && other.GetType() == GetType() && other.Id == Id;

    public override bool Equals(object? obj) => Equals(obj as Entity);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);

    public static bool operator ==(Entity? left, Entity? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(Entity? left, Entity? right) => !(left == right);
}
