using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.Win32;

namespace StartupCleaner.Models;

public sealed class StartupItem : INotifyPropertyChanged
{
    private bool _isSelected;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public string Name { get; set; } = string.Empty;
    public StartupItemType Type { get; set; }
    public string SourceLocation { get; set; } = string.Empty;
    public string Command { get; set; } = string.Empty;
    public string Publisher { get; set; } = "Unknown";
    public string Status { get; set; } = "Enabled";
    public bool RequiresAdmin { get; set; }
    public bool IsMicrosoftOrSystemItem { get; set; }
    public bool IsRemovalSupported { get; set; } = true;

    // Registry-specific fields for real startup registrations.
    public string? RegistryHive { get; set; }
    public string? RegistryPath { get; set; }
    public string? RegistryValueName { get; set; }
    public RegistryValueKind? RegistryValueKind { get; set; }

    // Windows Task Manager / Settings startup state records.
    // These are stored under Explorer\StartupApproved and are what keep many
    // disabled entries visible in the Startup apps list.
    public string? StartupApprovedHive { get; set; }
    public string? StartupApprovedPath { get; set; }
    public string? StartupApprovedValueName { get; set; }
    public byte[]? StartupApprovedValueData { get; set; }

    // Startup-folder-specific fields.
    public string? FilePath { get; set; }

    // Scheduled task discovery fields. v0.1.6 scans these read-only first.
    public string? ScheduledTaskPath { get; set; }
    public string? ScheduledTaskFolderPath { get; set; }
    public string? ScheduledTaskName { get; set; }
    public string? ScheduledTaskTriggerSummary { get; set; }

    public string RequiresAdminText => RequiresAdmin ? "Yes" : "No";
    public string SystemItemText => IsMicrosoftOrSystemItem ? "Yes" : "No";
    public string RemovalSupportedText => IsRemovalSupported ? "Yes" : "Read-only";
    public string CleanupKindText => Type switch
    {
        StartupItemType.StartupApprovedRecord => "State record only",
        StartupItemType.ScheduledTask => "Scheduled task",
        _ => "Startup registration"
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
