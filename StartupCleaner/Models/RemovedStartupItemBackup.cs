using System;

namespace StartupCleaner.Models;

public sealed class RemovedStartupItemBackup
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime RemovedAtUtc { get; set; } = DateTime.UtcNow;

    public string Name { get; set; } = string.Empty;
    public StartupItemType Type { get; set; }
    public string SourceLocation { get; set; } = string.Empty;
    public string Command { get; set; } = string.Empty;
    public string Publisher { get; set; } = "Unknown";
    public string Status { get; set; } = string.Empty;

    // Registry restore data for real startup registrations.
    public string? RegistryHive { get; set; }
    public string? RegistryPath { get; set; }
    public string? RegistryValueName { get; set; }
    public string? RegistryValueKind { get; set; }

    // StartupApproved restore data for Task Manager / Settings startup state.
    public string? StartupApprovedHive { get; set; }
    public string? StartupApprovedPath { get; set; }
    public string? StartupApprovedValueName { get; set; }
    public byte[]? StartupApprovedValueData { get; set; }

    // Startup folder restore data.
    public string? OriginalFilePath { get; set; }
    public string? QuarantinedFilePath { get; set; }
}
