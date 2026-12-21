using Hms.Domain.Appointments;
using Hms.Domain.Common;

namespace Hms.UnitTests.Domain;

public sealed class ClinicDayTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 4, 4, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Monday = new(2027, 1, 4);
    private static readonly Guid Desk = Guid.CreateVersion7();

    private static Appointment Booked(decimal fee = 2000, double inHours = 1) =>
        Appointment.Book(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Now.AddHours(inHours), Now.AddHours(inHours + 0.25),
            Monday, AppointmentSource.Online, null, fee, Desk, Now);

    [Fact]
    public void The_normal_day_goes_check_in_consultation_completed_with_times_kept()
    {
        var a = Booked();
        a.CheckIn(3, Desk, Now);
        Assert.Equal((AppointmentStatus.CheckedIn, 3, Now), (a.Status, a.TokenNumber!.Value, a.CheckedInAt!.Value));
        a.StartConsultation(Now.AddMinutes(20));
        a.Complete(Now.AddMinutes(32));
        Assert.Equal(AppointmentStatus.Completed, a.Status);
        Assert.Equal(Now.AddMinutes(20), a.ConsultationStartedAt);
        Assert.Equal(Now.AddMinutes(32), a.CompletedAt);
        Assert.Throws<BusinessRuleException>(() => a.StartConsultation(Now));
    }

    [Fact]
    public void Steps_cannot_be_skipped_or_repeated()
    {
        var a = Booked();
        Assert.Equal("invalid_status_change", Assert.Throws<BusinessRuleException>(() => a.StartConsultation(Now)).Code);
        Assert.Throws<BusinessRuleException>(() => a.Complete(Now));
        a.CheckIn(1, Desk, Now);
        Assert.Throws<BusinessRuleException>(() => a.CheckIn(2, Desk, Now));
    }

    [Fact]
    public void A_mistaken_check_in_can_be_undone_until_the_doctor_calls_the_patient()
    {
        var a = Booked();
        a.CheckIn(5, Desk, Now);
        a.UndoCheckIn();
        Assert.Equal(AppointmentStatus.Booked, a.Status);
        Assert.Null(a.TokenNumber);
        a.CheckIn(6, Desk, Now);
        a.StartConsultation(Now);
        Assert.Throws<BusinessRuleException>(a.UndoCheckIn);
    }

    [Fact]
    public void No_shows_only_after_the_appointment_time_has_ended_and_only_if_not_arrived()
    {
        var a = Booked(inHours: 1);
        Assert.Equal("too_early_for_no_show", Assert.Throws<BusinessRuleException>(() => a.MarkNoShow(Now.AddHours(1.1))).Code);
        a.MarkNoShow(Now.AddHours(1.25));
        Assert.Equal(AppointmentStatus.NoShow, a.Status);
        Assert.False(a.IsActive);

        var arrived = Booked();
        arrived.CheckIn(1, Desk, Now);
        Assert.Throws<BusinessRuleException>(() => arrived.MarkNoShow(Now.AddHours(5)));
    }

    [Fact]
    public void Walk_ins_start_checked_in_with_a_token_and_cannot_be_undone()
    {
        var w = Appointment.WalkIn(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Monday, 15, "Fever", 1500, 9, Desk, Now);
        Assert.Equal((AppointmentSource.WalkIn, AppointmentStatus.CheckedIn, 9), (w.Source, w.Status, w.TokenNumber!.Value));
        Assert.Equal(Now.AddMinutes(15), w.EndsAt);
        Assert.Equal("walk_in_undo", Assert.Throws<BusinessRuleException>(w.UndoCheckIn).Code);
    }

    [Fact]
    public void A_fee_is_settled_once_by_payment_or_waiver_with_a_reason()
    {
        var a = Booked();
        a.RecordPayment(PaymentMethod.Cash, "RCT-000001", Desk, Now);
        Assert.Equal((FeeStatus.Paid, "RCT-000001"), (a.FeeStatus, a.ReceiptNumber));
        Assert.Equal("fee_already_settled", Assert.Throws<BusinessRuleException>(() => a.RecordPayment(PaymentMethod.Card, "RCT-000002", Desk, Now)).Code);

        var b = Booked();
        Assert.Throws<ValidationException>(() => b.WaiveFee("  ", Desk, Now));
        b.WaiveFee("Hospital staff", Desk, Now);
        Assert.Equal((FeeStatus.Waived, "Hospital staff"), (b.FeeStatus, b.FeeNote));

        Assert.Equal("fee_already_settled", Assert.Throws<BusinessRuleException>(() => Booked(fee: 0).RecordPayment(PaymentMethod.Cash, "R", Desk, Now)).Code);

        var cancelled = Booked();
        cancelled.Cancel(Desk, "Called", Now);
        Assert.Equal("appointment_closed", Assert.Throws<BusinessRuleException>(() => cancelled.RecordPayment(PaymentMethod.Cash, "R", Desk, Now)).Code);
    }
}
