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

    public static string UndoVote => IsFrench ? "Annuler ce vote" : "Undo this vote";
}
