using Hms.Domain.Common;

namespace Hms.UnitTests.Domain;

public sealed class EntityTests
{
    private sealed class Patient : Entity
    {
        public Patient() { }
        public Patient(Guid id) : base(id) { }
    }

    private sealed class Doctor : Entity
    {
        public Doctor(Guid id) : base(id) { }
    }

    [Fact]
    public void New_entity_gets_a_version_7_id()
    {
        var patient = new Patient();

        Assert.NotEqual(Guid.Empty, patient.Id);
        Assert.Equal(7, patient.Id.Version);
    }

    [Fact]
    public void Ids_created_later_sort_after_earlier_ones()
    {
        // v7 ids start with a millisecond timestamp; the pause guarantees a later one.
        var first = new Patient().Id;
        Thread.Sleep(2);
        var second = new Patient().Id;

        Assert.True(string.CompareOrdinal(first.ToString(), second.ToString()) < 0);
    }

    [Fact]
    public void Entities_with_same_type_and_id_are_equal()
    {
        var id = Guid.CreateVersion7();

        Assert.Equal(new Patient(id), new Patient(id));
        Assert.True(new Patient(id) == new Patient(id));
    }

    [Fact]
    public void Entities_of_different_types_are_never_equal_even_with_same_id()
    {
        var id = Guid.CreateVersion7();

        Assert.False(new Patient(id).Equals(new Doctor(id)));
    }

    [Fact]
    public void Empty_id_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new Patient(Guid.Empty));
    }
}
