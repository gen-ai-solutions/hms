namespace Hms.Domain.Hospitals;

/// <summary>Where a hospital stands on the platform.</summary>
public enum HospitalStatus
{
    /// <summary>Working normally.</summary>
    Active,

    /// <summary>Temporarily switched off by the platform owner (for example unpaid plan).
    /// Nobody at the hospital can log in or use it; its data is kept untouched.</summary>
    Paused,

    /// <summary>Taken off the platform. Its address stops working and cannot be reused;
    /// its records are kept for legal retention and are never deleted by the app.</summary>
    Removed,
}
