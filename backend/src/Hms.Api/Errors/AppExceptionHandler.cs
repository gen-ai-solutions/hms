using Hms.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Hms.Api.Errors;

/// <summary>
/// Turns expected failures into the right status code and a problem-details body.
/// Anything not handled here falls through to the default handler: a generic 500 with no
/// exception text (the details go to the server log only).
/// </summary>
internal sealed class AppExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // Npgsql's execution strategy wraps errors it counts as transient (a deadlock between two
        // bookings racing for one slot, for example) in an InvalidOperationException.
        if (exception is InvalidOperationException { InnerException: DbUpdateException or PostgresException } wrapped)
        {
            exception = wrapped.InnerException!;
        }

        var problem = exception switch
        {
            ValidationException v => new ValidationProblemDetails(v.Errors.ToDictionary(e => e.Key, e => e.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = v.Message,
                Type = Problems.TypeBase + v.Code,
                Extensions = { ["code"] = v.Code },
            },
            UnauthorizedException e => Problems.Create(StatusCodes.Status401Unauthorized, e.Code, e.Message),
            NotFoundException e => Problems.Create(StatusCodes.Status404NotFound, e.Code, e.Message),
            ConflictException e => Problems.Create(StatusCodes.Status409Conflict, e.Code, e.Message),
            ForbiddenException e => Problems.Create(StatusCodes.Status403Forbidden, e.Code, e.Message),
            BusinessRuleException e => Problems.Create(StatusCodes.Status422UnprocessableEntity, e.Code, e.Message),
            DbUpdateConcurrencyException => Problems.Create(StatusCodes.Status409Conflict, "concurrent_update",
                "Someone else changed this record at the same time. Reload and try again."),
            // The no-double-booking exclusion constraints (see the AddAppointments migration).
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: "ex_appointments_patient_time" } } =>
                Problems.Create(StatusCodes.Status409Conflict, "patient_busy", "This patient already has an appointment at this time."),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation } } =>
                Problems.Create(StatusCodes.Status409Conflict, "slot_taken", "Someone has just booked this time. Choose another."),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure } }
                or PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure } =>
                Problems.Create(StatusCodes.Status409Conflict, "concurrent_update",
                    "Someone else was changing the same thing at the same moment. Please try again."),
            // One patient in consultation per doctor (see the AddClinicDay migration).
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_appointments_one_consultation_per_doctor" } } =>
                Problems.Create(StatusCodes.Status409Conflict, "finish_current_first", "Finish the patient you are seeing first."),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                Problems.Create(StatusCodes.Status409Conflict, "duplicate", "A record with these details already exists."),
            BadHttpRequestException => Problems.Create(StatusCodes.Status400BadRequest, "bad_request",
                "The request could not be read. Check the JSON body."),
            _ => null,
        };

        if (problem is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
