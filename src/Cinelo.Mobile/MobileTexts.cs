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

    public static string ResetTitle => IsFrench ? "Remettre le classement à zéro ?" : "Reset the ranking?";

    public static string ResetWarning => IsFrench
        ? "Tous les duels du profil {0} ({1}) vont être effacés, avec le score et le rang de chaque film. Les films écartés restent écartés.\n\nCe n'est pas réversible. Pour garder une copie, annule et exporte d'abord le profil."
        : "Every duel of the profile {0} ({1}) will be erased, along with each movie's score and rank. Movies set aside stay set aside.\n\nThis can't be undone. To keep a copy, cancel and export the profile first.";

    public static string ResetAccept => IsFrench ? "Tout effacer" : "Erase all";

    public static string SoundsHint => IsFrench
        ? "Pendant les duels, au volume du téléphone."
        : "During duels, at your phone's volume.";

    public static string Progress => IsFrench ? "Progression · {0}" : "Progress · {0}";

    public static string Transfer => IsFrench ? "D'un appareil à l'autre" : "Between devices";

    public static string TransferHint => IsFrench
        ? "Un fichier emporte le profil {0}, avec ses films, ses duels et son classement, vers un PC ou un autre téléphone."
        : "A file takes the profile {0}, with its movies, duels and ranking, to a PC or another phone.";

    public static string LinkHint => IsFrench
        ? "Joue sur tous tes appareils avec les mêmes profils et le même classement."
        : "Play on all your devices with the same profiles and the same ranking.";

    public static string ScanCode => IsFrench ? "Scanner un code" : "Scan a code";

    public static string ShowCode => IsFrench ? "Afficher un code" : "Show a code";

    public static string HaveCode => IsFrench ? "Scanner ou taper un code" : "Scan or type a code";

    public static string ManageDevices => IsFrench ? "Gérer" : "Manage";

    public static string AlreadyHere => IsFrench ? "J'ai déjà Cinelo sur un autre appareil" : "I already have Cinelo on another device";

    public static string JoinHelp => IsFrench
        ? "Sur l'autre appareil, ouvre Profils et affiche un code. Vise-le avec l'appareil photo, ou tape-le ici."
        : "On your other device, open Profiles and show a code. Point the camera at it, or type it here.";

    public static string InviteHelp => IsFrench
        ? "Sur l'autre téléphone, choisis \"J'ai déjà Cinelo sur un autre appareil\". Sur un PC, ouvre Profils, \"Relier un appareil\", puis \"J'ai déjà un code\"."
        : "On the other phone, choose \"I already have Cinelo on another device\". On a PC, open Profiles, \"Link a device\", then \"I already have a code\".";

    public static string CameraRefused => IsFrench
        ? "Cinelo n'a pas accès à l'appareil photo. Tape le code, ou autorise l'accès dans les réglages du téléphone."
        : "Cinelo can't use the camera. Type the code, or allow access in your phone's settings.";

    public static string OpenSystemSettings => IsFrench ? "Ouvrir les réglages" : "Open settings";

    public static string WhoPlays => IsFrench ? "Qui joue sur ce téléphone ?" : "Who plays on this phone?";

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

    public static string PrivacyPolicy => IsFrench ? "Lire la page complète" : "Read the full page";

    public static string PrivacyAddress => IsFrench
        ? "https://cinelo.mooltymedia.com/confidentialite"
        : "https://cinelo.mooltymedia.com/en/privacy";

    public static string PrivacyHint => IsFrench
        ? "Cinelo ne collecte rien : pas de compte, pas de publicité, pas de suivi. Tes profils, tes duels et ton classement restent sur ton téléphone et dans sa sauvegarde, si elle est activée. Si tu relies un PC, les affiches des films de son dossier sont demandées à TMDB, qui voit alors l'adresse IP de ton téléphone."
        : "Cinelo collects nothing: no account, no ads, no tracking. Your profiles, duels and ranking stay on your phone and in its backup, if it is turned on. If you link a PC, the posters of the movies in its folder are requested from TMDB, which then sees your phone's IP address.";

    public static string RestoreTitle => IsFrench ? "Ton classement est là" : "Your ranking is here";

    public static string RestoreMessage => IsFrench
        ? "iCloud a gardé {0} et {1}, sauvegardés le {2}."
        : "iCloud kept {0} and {1}, saved on {2}.";

    public static string RestoreReplaces => IsFrench
        ? "Le reprendre remplace ce que tu viens de faire ici ({0})."
        : "Bringing it back replaces what you just did here ({0}).";

    public static string RestoreAccept => IsFrench ? "Le reprendre" : "Bring it back";

    public static string RestoreDecline => IsFrench ? "Repartir de zéro" : "Start from scratch";

    public static string RestoreKeep => IsFrench ? "Garder ce que j'ai ici" : "Keep what I have here";

    public static string Profiles(int count) => TextFormat.Count(count, IsFrench ? "{0} profil" : "{0} profile", IsFrench ? "{0} profils" : "{0} profiles");

    public static string Backup => IsFrench ? "Sauvegarde iCloud" : "iCloud backup";

    public static string BackupHint => IsFrench
        ? "Tes profils et tes duels sont confiés à iCloud quand tu quittes Cinelo. Si iCloud est activé, tu les retrouves après une réinstallation."
        : "Your profiles and duels go to iCloud when you leave Cinelo. If iCloud is turned on, you get them back after reinstalling.";

    public static string BackupNever => IsFrench ? "Pas encore de sauvegarde." : "No backup yet.";

    public static string BackupDate => IsFrench ? "Dernière sauvegarde : {0}" : "Last backup: {0}";

    public static string BackupFull => IsFrench
        ? "Il n'y a plus de place pour la sauvegarde. Exporte tes profils depuis l'écran Profils."
        : "There is no room left for the backup. Export your profiles from the Profiles screen.";

    public static string BackupOther => IsFrench ? "Reprendre la sauvegarde du {0}" : "Bring back the backup from {0}";

    public static string Contact => IsFrench ? "Signaler un problème" : "Report a problem";

    public static string Date(DateTimeOffset value) =>
        value.ToLocalTime().ToString(IsFrench ? "d MMMM yyyy 'à' HH:mm" : "MMMM d, yyyy 'at' h:mm tt", TextFormat.Culture);

    public static string UndoVote => IsFrench ? "Annuler ce vote" : "Undo this vote";
}
