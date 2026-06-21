using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;
using StartupCleaner.Helpers;
using StartupCleaner.Models;

namespace StartupCleaner.Services;

public sealed class StartupRestoreResult
{
    public string Name { get; init; } = string.Empty;
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
}

public static class StartupRestoreService
{
    public static List<StartupRestoreResult> RestoreAllBackups()
    {
        var results = new List<StartupRestoreResult>();
        var backups = BackupService.LoadBackups();

        foreach (var (filePath, backup) in backups)
        {
            var result = RestoreSingleBackup(backup);
            results.Add(result);

            if (result.Success)
                BackupService.MarkBackupAsRestored(filePath);
        }

        return results;
    }

    private static StartupRestoreResult RestoreSingleBackup(RemovedStartupItemBackup backup)
    {
        try
        {
            switch (backup.Type)
            {
                case StartupItemType.RegistryRun:
                case StartupItemType.RegistryRunOnce:
                case StartupItemType.RegistryPolicyRun:
                case StartupItemType.RegistryRunServices:
                case StartupItemType.RegistryRunServicesOnce:
                    RestoreRegistryBackup(backup);
                    RestoreStartupApprovedBackupIfPresent(backup);
                    break;

                case StartupItemType.StartupFolderItem:
                    RestoreStartupFolderBackup(backup);
                    RestoreStartupApprovedBackupIfPresent(backup);
                    break;

                case StartupItemType.StartupApprovedRecord:
                    RestoreStartupApprovedBackupIfPresent(backup);
                    break;

                default:
                    return new StartupRestoreResult
                    {
                        Name = backup.Name,
                        Success = false,
                        Message = "Unsupported backup type."
                    };
            }

            return new StartupRestoreResult
            {
                Name = backup.Name,
                Success = true,
                Message = "Restored."
            };
        }
        catch (Exception ex)
        {
            return new StartupRestoreResult
            {
                Name = backup.Name,
                Success = false,
                Message = ex.Message
            };
        }
    }

    private static void RestoreRegistryBackup(RemovedStartupItemBackup backup)
    {
        if (backup.RegistryHive == "HKLM" && !WindowsAdminHelper.IsRunningAsAdministrator())
            throw new InvalidOperationException("This registry backup requires administrator permissions to restore.");

        if (string.IsNullOrWhiteSpace(backup.RegistryHive)
            || string.IsNullOrWhiteSpace(backup.RegistryPath)
            || string.IsNullOrWhiteSpace(backup.RegistryValueName))
        {
            throw new InvalidOperationException("Backup is missing registry restore data.");
        }

        var root = GetRegistryRoot(backup.RegistryHive);

        using var key = root.CreateSubKey(backup.RegistryPath, writable: true);
        if (key == null)
            throw new InvalidOperationException("Could not create or open registry key.");

        var valueKind = Enum.TryParse<RegistryValueKind>(backup.RegistryValueKind, out var kind)
            ? kind
            : RegistryValueKind.String;

        key.SetValue(backup.RegistryValueName, backup.Command, valueKind);
    }

    private static void RestoreStartupApprovedBackupIfPresent(RemovedStartupItemBackup backup)
    {
        if (string.IsNullOrWhiteSpace(backup.StartupApprovedHive)
            || string.IsNullOrWhiteSpace(backup.StartupApprovedPath)
            || string.IsNullOrWhiteSpace(backup.StartupApprovedValueName)
            || backup.StartupApprovedValueData == null)
        {
            return;
        }

        if (backup.StartupApprovedHive == "HKLM" && !WindowsAdminHelper.IsRunningAsAdministrator())
            throw new InvalidOperationException("This StartupApproved backup requires administrator permissions to restore.");

        var root = GetRegistryRoot(backup.StartupApprovedHive);
        using var key = root.CreateSubKey(backup.StartupApprovedPath, writable: true);
        if (key == null)
            throw new InvalidOperationException("Could not create or open StartupApproved registry key.");

        key.SetValue(backup.StartupApprovedValueName, backup.StartupApprovedValueData, RegistryValueKind.Binary);
    }

    private static void RestoreStartupFolderBackup(RemovedStartupItemBackup backup)
    {
        if (string.IsNullOrWhiteSpace(backup.OriginalFilePath)
            || string.IsNullOrWhiteSpace(backup.QuarantinedFilePath))
        {
            throw new InvalidOperationException("Backup is missing file restore data.");
        }

        var originalDirectory = Path.GetDirectoryName(backup.OriginalFilePath);
        if (string.IsNullOrWhiteSpace(originalDirectory))
            throw new InvalidOperationException("Original directory is invalid.");

        var isCommonStartup = originalDirectory.Contains("ProgramData", StringComparison.OrdinalIgnoreCase);
        if (isCommonStartup && !WindowsAdminHelper.IsRunningAsAdministrator())
            throw new InvalidOperationException("This Startup folder backup requires administrator permissions to restore.");

        if (!File.Exists(backup.QuarantinedFilePath))
            throw new FileNotFoundException("The quarantined file was not found.", backup.QuarantinedFilePath);

        Directory.CreateDirectory(originalDirectory);

        if (File.Exists(backup.OriginalFilePath))
            throw new IOException("A file with the same name already exists in the original Startup folder.");

        File.Move(backup.QuarantinedFilePath, backup.OriginalFilePath);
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
