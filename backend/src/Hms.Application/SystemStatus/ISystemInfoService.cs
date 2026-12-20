namespace Hms.Application.SystemStatus;

/// <summary>Reports basic facts about the running system.</summary>
public interface ISystemInfoService
{
    SystemInfo GetSystemInfo();
}
