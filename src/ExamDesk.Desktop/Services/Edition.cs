namespace ExamDesk.Desktop.Services;

/// <summary>
/// Which program this build is. Chosen at build time (-p:Edition=Demo|Full):
/// Demo — own local SQLite database with fictional data and demo accounts, no server;
/// Full — works only with the central school server (PostgreSQL), no demo data.
/// </summary>
public static class Edition
{
#if FULL_EDITION
    public const bool IsFull = true;
    public const string ProductName = "ExamDesk";
    /// <summary>Folder name for settings/logs, kept apart so both editions can be installed side by side.</summary>
    public const string DataFolder = "ExamDesk Full";
#else
    public const bool IsFull = false;
    public const string ProductName = "ExamDesk Demo";
    public const string DataFolder = "ExamDesk";
#endif
    public static bool IsDemo => !IsFull;
    public static ConnectionMode Mode => IsFull ? ConnectionMode.Server : ConnectionMode.Demo;
}
