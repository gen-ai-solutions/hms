using Hms.Application.Accounts;
using Hms.Application.Audit;
using Hms.Application.Booking;
using Hms.Application.Doctors;
using Hms.Application.Hospitals;
using Hms.Application.Patients;
using Hms.Application.Platform;
using Hms.Application.Setup;
using Hms.Application.Staff;
using Hms.Application.SystemStatus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hms.Application;

/// <summary>Registers the Application layer's services.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // The real clock. Tests swap in a fake TimeProvider.
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ISystemInfoService, SystemInfoService>();
        services.AddScoped<IPlatformHospitalService, PlatformHospitalService>();
        services.AddScoped<IHospitalProfileService, HospitalProfileService>();
        services.AddScoped<IManagementAccountService, ManagementAccountService>();
        services.AddScoped<IPatientRegistrationService, PatientRegistrationService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<IStaffService, StaffService>();
        services.AddScoped<IMyPatientsService, MyPatientsService>();
        services.AddScoped<PatientProfileUpdater>();
        services.AddScoped<IAuditQueryService, AuditQueryService>();
        services.AddScoped<DepartmentAccess>();
        services.AddScoped<IHospitalSetupService, HospitalSetupService>();
        services.AddScoped<IDoctorAdminService, DoctorAdminService>();
        services.AddScoped<ITimeOffService, TimeOffService>();
        services.AddScoped<IDoctorDirectoryService, DoctorDirectoryService>();
        services.AddScoped<BookingEngine>();
        services.AddScoped<IPatientBookingService, PatientBookingService>();
        services.AddScoped<IDeskService, DeskService>();
        services.AddScoped<Clinic.ClinicDay>();
        services.AddScoped<Clinic.IClinicDeskService, Clinic.ClinicDeskService>();
        services.AddScoped<Clinic.IDoctorDayService, Clinic.DoctorDayService>();
        services.AddScoped<Visits.IDoctorVisitService, Visits.DoctorVisitService>();
        services.AddScoped<Visits.IPatientVisitService, Visits.PatientVisitService>();
        services.AddScoped<Visits.IFollowUpService, Visits.FollowUpService>();
        services.AddScoped<Notifications.PatientMessages>();
        services.AddScoped<Notifications.IOutboxService, Notifications.OutboxService>();
        services.AddScoped<Reports.IHospitalReportService, Reports.HospitalReportService>();
        services.AddScoped<Reports.IPlatformReportService, Reports.PlatformReportService>();
        return services;
    }
}
