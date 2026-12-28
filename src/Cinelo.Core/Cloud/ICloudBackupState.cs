namespace Cinelo.Core.Cloud;

public interface ICloudBackupState
{
    bool IsBackupPaused { get; set; }

    bool IsBackupRefused { get; set; }
}
