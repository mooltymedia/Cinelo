using Cinelo.Core.Localization;

namespace Cinelo.Mobile;

public static class MobileTexts
{
    private static bool IsFrench => TextFormat.Language.Code == AppLanguages.French;

    public static string NotSeen => IsFrench ? "Pas vu" : "Not seen";

    public static string LastVote => IsFrench ? "Dernier vote" : "Last vote";

    public static string NoExcludedMovie => IsFrench
        ? "Aucun film écarté. Touche un film pour l'écarter."
        : "No movie set aside. Tap a movie to set it aside.";

    public static string ProfilesHint => IsFrench
        ? "Chaque profil a ses propres duels et son classement. Touche un profil pour jouer avec."
        : "Each profile has its own duels and ranking. Tap a profile to play with it.";

    public static string EditProfile => IsFrench ? "Modifier le profil" : "Edit profile";

    public static string Continue => IsFrench ? "Continuer" : "Continue";

    public static string Delete => IsFrench ? "Supprimer" : "Delete";

    public static string SoundsHint => IsFrench
        ? "Pendant les duels, au volume du téléphone."
        : "During duels, at your phone's volume.";

    public static string Progress => IsFrench ? "Progression · {0}" : "Progress · {0}";

    public static string Transfer => IsFrench ? "D'un appareil à l'autre" : "Between devices";

    public static string TransferHint => IsFrench
        ? "Un fichier emporte le profil {0}, avec ses films, ses duels et son classement, vers un PC ou un autre téléphone."
        : "A file takes the profile {0}, with its movies, duels and ranking, to a PC or another phone.";

    public static string PleaseWait => IsFrench ? "Un instant..." : "One moment...";

    public static string Import => IsFrench ? "Importer" : "Import";

    public static string Replace => IsFrench ? "Remplacer" : "Replace";

    public static string UndoVote => IsFrench ? "Annuler ce vote" : "Undo this vote";
}
