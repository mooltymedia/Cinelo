using MooltyMovie.Core.Localization;

namespace MooltyMovie.Mobile;

public static class MobileTexts
{
    public static string NotSeen => Strings.Mobile_NotSeen;

    public static string LastVote => Strings.Mobile_LastVote;

    public static string NoExcludedMovie => Strings.Mobile_NoExcludedMovie;

    public static string ProfilesHint => Strings.Mobile_ProfilesHint;

    public static string EditProfile => Strings.Mobile_EditProfile;

    public static string Delete => Strings.Mobile_Delete;

    public static string ResetTitle => Strings.Mobile_ResetTitle;

    public static string ResetWarning => Strings.Mobile_ResetWarning;

    public static string ResetAccept => Strings.Mobile_ResetAccept;

    public static string SoundsHint => Strings.Mobile_SoundsHint;

    public static string Progress => Strings.Mobile_Progress;

    public static string LinkHint => Strings.Mobile_LinkHint;

    public static string ScanCode => Strings.Mobile_ScanCode;

    public static string ShowCode => Strings.Mobile_ShowCode;

    public static string HaveCode => Strings.Mobile_HaveCode;

    public static string ManageDevices => Strings.Mobile_ManageDevices;

    public static string AlreadyHere => Strings.Mobile_AlreadyHere;

    public static string JoinHelp => Strings.Mobile_JoinHelp;

    public static string InviteHelp => Strings.Mobile_InviteHelp;

    public static string CameraRefused => Strings.Mobile_CameraRefused;

    public static string OpenSystemSettings => Strings.Mobile_OpenSystemSettings;

    public static string WhoPlays => Strings.Mobile_WhoPlays;

    public static string WelcomeStart => Strings.Mobile_WelcomeStart;

    public static string WelcomeChoose => Strings.Mobile_WelcomeChoose;

    public static string WelcomeNotSeen => Strings.Mobile_WelcomeNotSeen;

    public static string WelcomeSkip => Strings.Mobile_WelcomeSkip;

    public static string WelcomeRanking => Strings.Mobile_WelcomeRanking;

    public static string NoDuel => Strings.Mobile_NoDuel;

    public static string ShowExcluded => Strings.Mobile_ShowExcluded;

    public static string Retry => Strings.Mobile_Retry;

    public static string SomethingWrong => Strings.Mobile_SomethingWrong;

    public static string Privacy => Strings.Mobile_Privacy;

    public static string PrivacyPolicy => Strings.Mobile_PrivacyPolicy;

    public static string PrivacyAddress => TextFormat.Language.Code == AppLanguages.French
        ? "https://mooltymovie.mooltymedia.com/confidentialite"
        : "https://mooltymovie.mooltymedia.com/en/privacy";

    public static string PrivacyHint => Strings.Mobile_PrivacyHint;

    public static string RestoreTitle => Strings.Mobile_RestoreTitle;

    public static string LockedTitle => Strings.Mobile_LockedTitle;

    public static string LockedMessage => Strings.Mobile_LockedMessage;

    public static string RestoreMessage => Strings.Mobile_RestoreMessage;

    public static string RestoreReplaces => Strings.Mobile_RestoreReplaces;

    public static string RestoreAccept => Strings.Mobile_RestoreAccept;

    public static string RestoreDecline => Strings.Mobile_RestoreDecline;

    public static string RestoreKeep => Strings.Mobile_RestoreKeep;

    public static string Profiles(int count) => TextFormat.Count(count, Strings.Count_Profiles_One, Strings.Count_Profiles_Other);

    public static string Backup => Strings.Mobile_Backup;

    public static string BackupHint => Strings.Mobile_BackupHint;

    public static string BackupNever => Strings.Mobile_BackupNever;

    public static string BackupDate => Strings.Mobile_BackupDate;

    public static string BackupFull => Strings.Mobile_BackupFull;

    public static string BackupOther => Strings.Mobile_BackupOther;

    public static string BackupErase => Strings.Mobile_BackupErase;

    public static string BackupEraseMessage => Strings.Mobile_BackupEraseMessage;

    public static string BackupEraseAccept => Strings.Mobile_BackupEraseAccept;

    public static string BackupPaused => Strings.Mobile_BackupPaused;

    public static string BackupResume => Strings.Mobile_BackupResume;

    public static string Contact => Strings.Mobile_Contact;

    public static string Date(DateTimeOffset value) =>
        value.ToLocalTime().ToString(Strings.Mobile_DateFormat, TextFormat.Culture);

    public static string UndoVote => Strings.Mobile_UndoVote;
}
