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

    public static string WelcomeStart => IsFrench ? "C'est parti" : "Let's go";

    public static string WelcomeChoose => IsFrench
        ? "Touche l'affiche du film que tu préfères."
        : "Tap the poster of the movie you prefer.";

    public static string WelcomeNotSeen => IsFrench
        ? "Le film est écarté et ne revient plus. Tu peux le remettre depuis le classement."
        : "The movie is set aside and won't come back. You can bring it back from the ranking.";

    public static string WelcomeSkip => IsFrench
        ? "Trop dur de choisir ? Le duel ne compte pas."
        : "Too close to call? The duel doesn't count.";

    public static string WelcomeRanking => IsFrench
        ? "Ton classement se construit duel après duel."
        : "Your ranking builds up duel after duel.";

    public static string NoDuel => IsFrench
        ? "Il ne reste pas assez de films pour un duel. Touche un film écarté pour le remettre en jeu."
        : "There aren't enough movies left for a duel. Tap a movie you set aside to bring it back.";

    public static string ShowExcluded => IsFrench ? "Voir les films écartés" : "See movies set aside";

    public static string Retry => IsFrench ? "Réessayer" : "Try again";

    public static string SomethingWrong => IsFrench ? "Quelque chose n'a pas marché" : "Something went wrong";

    public static string Privacy => IsFrench ? "Confidentialité" : "Privacy";

    public static string PrivacyHint => IsFrench
        ? "Cinelo ne collecte rien : pas de compte, pas de publicité, pas de suivi. Tes profils, tes duels et ton classement restent sur ton téléphone et dans sa sauvegarde, si elle est activée."
        : "Cinelo collects nothing: no account, no ads, no tracking. Your profiles, duels and ranking stay on your phone and in its backup, if it is turned on.";

    public static string Contact => IsFrench ? "Signaler un problème" : "Report a problem";

    public static string UndoVote => IsFrench ? "Annuler ce vote" : "Undo this vote";
}
