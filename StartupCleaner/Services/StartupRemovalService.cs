using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using StartupCleaner.Helpers;
using StartupCleaner.Models;

namespace StartupCleaner.Services;

public sealed class StartupRemovalResult
{
    public StartupItem Item { get; init; } = new();
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
}

public static class StartupRemovalService
{
    public static StartupRemovalResult Remove(StartupItem item)
    {
        if (!item.IsRemovalSupported)
        {
            return new StartupRemovalResult
            {
                Item = item,
                Success = false,
                Message = "This item type is currently read-only."
            };
        }

        if (item.RequiresAdmin && !WindowsAdminHelper.IsRunningAsAdministrator())
        {
            return new StartupRemovalResult
            {
                Item = item,
                Success = false,
                Message = "Requires administrator permissions. Restart the app as administrator."
            };
        }

        try
        {
            if (IsRegistryStartupItem(item.Type))
                return RemoveRegistryStartupItem(item);

            return item.Type switch
            {
                StartupItemType.StartupFolderItem => RemoveStartupFolderItem(item),
                StartupItemType.StartupApprovedRecord => RemoveStartupApprovedOnlyRecord(item),
                _ => new StartupRemovalResult { Item = item, Success = false, Message = "Unsupported startup item type." }
            };
        }
        catch (Exception ex)
        {
            return new StartupRemovalResult
            {
                Item = item,
                Success = false,
                Message = ex.Message
            };
        }
    }

    private static bool IsRegistryStartupItem(StartupItemType type)
    {
        return type is StartupItemType.RegistryRun
            or StartupItemType.RegistryRunOnce
            or StartupItemType.RegistryPolicyRun
            or StartupItemType.RegistryRunServices
            or StartupItemType.RegistryRunServicesOnce;
    }

    private static StartupRemovalResult RemoveRegistryStartupItem(StartupItem item)
    {
        if (string.IsNullOrWhiteSpace(item.RegistryHive)
            || string.IsNullOrWhiteSpace(item.RegistryPath)
            || string.IsNullOrWhiteSpace(item.RegistryValueName))
        {
            return new StartupRemovalResult { Item = item, Success = false, Message = "Missing registry metadata." };
        }

        BackupService.CreateBackup(item);

        var root = GetRegistryRoot(item.RegistryHive);
        using var key = root.OpenSubKey(item.RegistryPath, writable: true);

        if (key == null)
            return new StartupRemovalResult { Item = item, Success = false, Message = "Registry key was not found." };

        if (!key.GetValueNames().Contains(item.RegistryValueName))
            return new StartupRemovalResult { Item = item, Success = false, Message = "Registry value was not found." };

        key.DeleteValue(item.RegistryValueName);
        DeleteStartupApprovedValueIfPresent(item);

        return new StartupRemovalResult { Item = item, Success = true, Message = "Removed registry startup entry and related Task Manager state record." };
    }

    private static StartupRemovalResult RemoveStartupFolderItem(StartupItem item)
    {
        if (string.IsNullOrWhiteSpace(item.FilePath) || !File.Exists(item.FilePath))
            return new StartupRemovalResult { Item = item, Success = false, Message = "Startup folder item was not found." };

        var quarantinePath = BackupService.GetUniqueQuarantinePath(item.FilePath);
        BackupService.CreateBackup(item, quarantinePath);

        File.Move(item.FilePath, quarantinePath);
        DeleteStartupApprovedValueIfPresent(item);

        return new StartupRemovalResult { Item = item, Success = true, Message = "Moved startup folder item to quarantine and removed related Task Manager state record." };
    }

    private static StartupRemovalResult RemoveStartupApprovedOnlyRecord(StartupItem item)
    {
        if (string.IsNullOrWhiteSpace(item.StartupApprovedHive)
            || string.IsNullOrWhiteSpace(item.StartupApprovedPath)
            || string.IsNullOrWhiteSpace(item.StartupApprovedValueName))
        {
            return new StartupRemovalResult { Item = item, Success = false, Message = "Missing StartupApproved metadata." };
        }

        BackupService.CreateBackup(item);
        DeleteStartupApprovedValue(item.StartupApprovedHive, item.StartupApprovedPath, item.StartupApprovedValueName);

        return new StartupRemovalResult { Item = item, Success = true, Message = "Removed orphan/disabled Task Manager startup state record." };
    }

    private static void DeleteStartupApprovedValueIfPresent(StartupItem item)
    {
        if (string.IsNullOrWhiteSpace(item.StartupApprovedHive)
            || string.IsNullOrWhiteSpace(item.StartupApprovedPath)
            || string.IsNullOrWhiteSpace(item.StartupApprovedValueName))
        {
            return;
        }

        DeleteStartupApprovedValue(item.StartupApprovedHive, item.StartupApprovedPath, item.StartupApprovedValueName);
    }

    private static void DeleteStartupApprovedValue(string hive, string path, string valueName)
    {
        var root = GetRegistryRoot(hive);
        using var key = root.OpenSubKey(path, writable: true);

        if (key == null)
            return;

        if (key.GetValueNames().Contains(valueName))
            key.DeleteValue(valueName);
    }

    private static RegistryKey GetRegistryRoot(string hive)
    {
        return hive.ToUpperInvariant() switch
        {
            "HKCU" => Registry.CurrentUser,
            "HKLM" => Registry.LocalMachine,
            _ => throw new NotSupportedException($"Unsupported registry hive: {hive}")
        };
    }
}
