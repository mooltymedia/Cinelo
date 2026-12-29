namespace MooltyMovie.Core.Cloud;

public sealed class CloudBackupState : ICloudBackupState
{
    public bool IsBackupPaused { get; set; }

    public bool IsBackupRefused { get; set; }
}
