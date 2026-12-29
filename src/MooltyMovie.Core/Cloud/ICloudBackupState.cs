namespace MooltyMovie.Core.Cloud;

public interface ICloudBackupState
{
    bool IsBackupPaused { get; set; }

    bool IsBackupRefused { get; set; }
}
