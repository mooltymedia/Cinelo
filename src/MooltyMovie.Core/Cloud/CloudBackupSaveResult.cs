namespace MooltyMovie.Core.Cloud;

public enum CloudBackupSaveResult
{
    Saved,
    Unchanged,
    NothingToSave,
    TooLarge,
    Unsupported,
    Paused,
}
