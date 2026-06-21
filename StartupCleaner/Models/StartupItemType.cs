namespace StartupCleaner.Models;

public enum StartupItemType
{
    RegistryRun,
    RegistryRunOnce,
    RegistryPolicyRun,
    RegistryRunServices,
    RegistryRunServicesOnce,
    StartupFolderItem,
    StartupApprovedRecord,
    ScheduledTask
}
