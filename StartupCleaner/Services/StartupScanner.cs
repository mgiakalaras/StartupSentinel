using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using StartupCleaner.Models;

namespace StartupCleaner.Services;

public static class StartupScanner
{
    private const string StartupApprovedBasePath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";

    public static List<StartupItem> ScanAll()
    {
        var usedStartupApprovedRecords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var items = new List<StartupItem>();
        items.AddRange(ScanRegistryStartupItems(usedStartupApprovedRecords));
        items.AddRange(ScanStartupFolders(usedStartupApprovedRecords));
        items.AddRange(ScanStartupApprovedOnlyRecords(usedStartupApprovedRecords));
        items.AddRange(ScheduledTaskStartupScanner.ScanStartupTasks());

        return items
            .OrderBy(i => i.IsMicrosoftOrSystemItem)
            .ThenBy(i => StatusSortKey(i.Status))
            .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IEnumerable<StartupItem> ScanRegistryStartupItems(ISet<string> usedStartupApprovedRecords)
    {
        var targets = new[]
        {
            // Standard per-user startup entries.
            new RegistryTarget(Registry.CurrentUser, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Run", StartupItemType.RegistryRun, false, "Run"),
            new RegistryTarget(Registry.CurrentUser, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\RunOnce", StartupItemType.RegistryRunOnce, false, null),

            // Standard system-wide startup entries.
            new RegistryTarget(Registry.LocalMachine, "HKLM", @"Software\Microsoft\Windows\CurrentVersion\Run", StartupItemType.RegistryRun, true, "Run"),
            new RegistryTarget(Registry.LocalMachine, "HKLM", @"Software\Microsoft\Windows\CurrentVersion\RunOnce", StartupItemType.RegistryRunOnce, true, null),

            // 32-bit app startup entries on 64-bit Windows.
            new RegistryTarget(Registry.LocalMachine, "HKLM", @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", StartupItemType.RegistryRun, true, "Run32"),
            new RegistryTarget(Registry.LocalMachine, "HKLM", @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce", StartupItemType.RegistryRunOnce, true, null),

            // Less common but still valid policy-based startup entries.
            new RegistryTarget(Registry.CurrentUser, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", StartupItemType.RegistryPolicyRun, false, null),
            new RegistryTarget(Registry.LocalMachine, "HKLM", @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", StartupItemType.RegistryPolicyRun, true, null),

            // Legacy startup locations. These are rare on modern Windows, but worth showing if present.
            new RegistryTarget(Registry.CurrentUser, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\RunServices", StartupItemType.RegistryRunServices, false, null),
            new RegistryTarget(Registry.CurrentUser, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\RunServicesOnce", StartupItemType.RegistryRunServicesOnce, false, null),
            new RegistryTarget(Registry.LocalMachine, "HKLM", @"Software\Microsoft\Windows\CurrentVersion\RunServices", StartupItemType.RegistryRunServices, true, null),
            new RegistryTarget(Registry.LocalMachine, "HKLM", @"Software\Microsoft\Windows\CurrentVersion\RunServicesOnce", StartupItemType.RegistryRunServicesOnce, true, null)
        };

        foreach (var target in targets)
        {
            using var key = target.Root.OpenSubKey(target.Path, writable: false);
            if (key == null)
                continue;

            foreach (var valueName in key.GetValueNames())
            {
                var rawValue = key.GetValue(valueName);
                var command = ValueToString(rawValue);
                var kind = key.GetValueKind(valueName);
                var publisher = CommandInfoService.GetPublisherFromCommand(command);

                var item = new StartupItem
                {
                    Name = GetDisplayName(valueName, command),
                    Type = target.Type,
                    SourceLocation = $@"{target.Hive}\{target.Path}",
                    Command = command,
                    Publisher = publisher,
                    Status = "Enabled",
                    RequiresAdmin = target.RequiresAdmin,
                    IsMicrosoftOrSystemItem = CommandInfoService.IsProbablyMicrosoftOrSystemItem(valueName, command, publisher),
                    RegistryHive = target.Hive,
                    RegistryPath = target.Path,
                    RegistryValueName = valueName,
                    RegistryValueKind = kind
                };

                if (!string.IsNullOrWhiteSpace(target.StartupApprovedSubKeyName))
                {
                    ApplyStartupApprovedState(
                        item,
                        target.Root,
                        target.Hive,
                        $@"{StartupApprovedBasePath}\{target.StartupApprovedSubKeyName}",
                        valueName,
                        usedStartupApprovedRecords);
                }

                yield return item;
            }
        }
    }

    private static IEnumerable<StartupItem> ScanStartupFolders(ISet<string> usedStartupApprovedRecords)
    {
        foreach (var target in GetStartupFolderTargets())
        {
            if (string.IsNullOrWhiteSpace(target.FolderPath) || !Directory.Exists(target.FolderPath))
                continue;

            foreach (var file in Directory.EnumerateFiles(target.FolderPath))
            {
                var name = Path.GetFileName(file);
                var publisher = CommandInfoService.GetPublisherFromCommand(file);

                var item = new StartupItem
                {
                    Name = name,
                    Type = StartupItemType.StartupFolderItem,
                    SourceLocation = target.Label,
                    Command = file,
                    Publisher = publisher,
                    Status = "Enabled",
                    RequiresAdmin = target.RequiresAdmin,
                    IsMicrosoftOrSystemItem = CommandInfoService.IsProbablyMicrosoftOrSystemItem(name, file, publisher),
                    FilePath = file
                };

                ApplyStartupApprovedState(
                    item,
                    target.StartupApprovedRoot,
                    target.StartupApprovedHive,
                    $@"{StartupApprovedBasePath}\StartupFolder",
                    name,
                    usedStartupApprovedRecords);

                yield return item;
            }
        }
    }

    private static IEnumerable<StartupItem> ScanStartupApprovedOnlyRecords(ISet<string> usedStartupApprovedRecords)
    {
        var roots = new[]
        {
            new StartupApprovedRoot(Registry.CurrentUser, "HKCU", false),
            new StartupApprovedRoot(Registry.LocalMachine, "HKLM", true)
        };

        foreach (var root in roots)
        {
            using var baseKey = root.Root.OpenSubKey(StartupApprovedBasePath, writable: false);
            if (baseKey == null)
                continue;

            foreach (var subKeyName in baseKey.GetSubKeyNames())
            {
                var path = $@"{StartupApprovedBasePath}\{subKeyName}";
                using var subKey = root.Root.OpenSubKey(path, writable: false);
                if (subKey == null)
                    continue;

                foreach (var valueName in subKey.GetValueNames())
                {
                    var identity = MakeStartupApprovedIdentity(root.Hive, path, valueName);
                    if (usedStartupApprovedRecords.Contains(identity))
                        continue;

                    var data = subKey.GetValue(valueName) as byte[];
                    var status = DecodeStartupApprovedStatus(data);
                    var sourceLocation = $@"{root.Hive}\{path}";
                    var looksSystem = CommandInfoService.IsProbablyMicrosoftOrSystemItem(valueName, string.Empty, "Unknown");

                    yield return new StartupItem
                    {
                        Name = valueName,
                        Type = StartupItemType.StartupApprovedRecord,
                        SourceLocation = sourceLocation,
                        Command = $"Windows startup state record only ({subKeyName}). The original Run/Startup-folder entry was not found by the classic scanner.",
                        Publisher = "Unknown",
                        Status = status,
                        RequiresAdmin = root.RequiresAdmin,
                        IsMicrosoftOrSystemItem = looksSystem,
                        StartupApprovedHive = root.Hive,
                        StartupApprovedPath = path,
                        StartupApprovedValueName = valueName,
                        StartupApprovedValueData = data
                    };
                }
            }
        }
    }

    private static IEnumerable<StartupFolderTarget> GetStartupFolderTargets()
    {
        yield return new StartupFolderTarget(
            Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            "Current user Startup folder",
            false,
            Registry.CurrentUser,
            "HKCU");

        yield return new StartupFolderTarget(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup),
            "All users Startup folder",
            true,
            Registry.LocalMachine,
            "HKLM");
    }

    private static void ApplyStartupApprovedState(
        StartupItem item,
        RegistryKey root,
        string hive,
        string path,
        string valueName,
        ISet<string> usedStartupApprovedRecords)
    {
        using var key = root.OpenSubKey(path, writable: false);
        if (key == null)
            return;

        var data = key.GetValue(valueName) as byte[];
        if (data == null)
            return;

        item.Status = DecodeStartupApprovedStatus(data);
        item.StartupApprovedHive = hive;
        item.StartupApprovedPath = path;
        item.StartupApprovedValueName = valueName;
        item.StartupApprovedValueData = data;

        usedStartupApprovedRecords.Add(MakeStartupApprovedIdentity(hive, path, valueName));
    }

    private static string DecodeStartupApprovedStatus(byte[]? data)
    {
        if (data == null || data.Length == 0)
            return "Unknown";

        return data[0] switch
        {
            0x02 => "Enabled",
            0x03 => "Disabled",
            0x06 => "Enabled",
            0x07 => "Disabled",
            _ => $"Unknown (0x{data[0]:X2})"
        };
    }

    private static int StatusSortKey(string status)
    {
        if (status.StartsWith("Disabled", StringComparison.OrdinalIgnoreCase))
            return 0;

        if (status.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase))
            return 1;

        return 2;
    }

    private static string GetDisplayName(string registryValueName, string command)
    {
        var exePath = CommandInfoService.TryExtractExecutablePath(command);
        if (!string.IsNullOrWhiteSpace(exePath))
        {
            try
            {
                var fileName = Path.GetFileName(exePath);
                if (!string.IsNullOrWhiteSpace(fileName))
                    return fileName;
            }
            catch
            {
                // Fall back to the raw registry value name.
            }
        }

        return registryValueName;
    }

    private static string MakeStartupApprovedIdentity(string hive, string path, string valueName)
    {
        return $"{hive}\u001f{path}\u001f{valueName}";
    }

    private static string ValueToString(object? value)
    {
        return value switch
        {
            null => string.Empty,
            string s => s,
            string[] arr => string.Join(";", arr),
            _ => value.ToString() ?? string.Empty
        };
    }

    private sealed record RegistryTarget(
        RegistryKey Root,
        string Hive,
        string Path,
        StartupItemType Type,
        bool RequiresAdmin,
        string? StartupApprovedSubKeyName);

    private sealed record StartupFolderTarget(
        string FolderPath,
        string Label,
        bool RequiresAdmin,
        RegistryKey StartupApprovedRoot,
        string StartupApprovedHive);

    private sealed record StartupApprovedRoot(
        RegistryKey Root,
        string Hive,
        bool RequiresAdmin);
}
