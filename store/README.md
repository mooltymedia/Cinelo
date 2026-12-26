# Magasins

Tout ce qu'il faut pour les fiches de l'App Store et de Google Play. Rien n'est encore publié.

| Élément | Où |
|---|---|
| Textes | [listing-fr.md](listing-fr.md) et [listing-en.md](listing-en.md) |
| Captures, icône et bannière | `images/`, créées par `build-images.ps1` |
| Page de confidentialité | [français](../docs/confidentialite.md), [anglais](../docs/privacy.md) |

## Réponses aux questionnaires

| Question | Réponse |
|---|---|
| Prix | Gratuit, sans achat |
| Catégorie | Divertissement |
| Données collectées (Apple) | Aucune |
| Sécurité des données (Google) | Aucune donnée collectée ni partagée |
| Publicité | Non |
| Chiffrement (Apple) | Aucun, déclaré dans `Info.plist` (`ITSAppUsesNonExemptEncryption`) |
| Violence, sexe, jeux d'argent, contenu des utilisateurs | Non |
| Adresse de confidentialité | `https://github.com/mooltymedia/Cinelo/blob/main/docs/confidentialite.md` et `.../docs/privacy.md` |

## Ce qui manque

- Les comptes Apple et Google, et la signature.
- Une adresse e-mail de contact publique : Google l'affiche, et la page d'assistance d'Apple doit mener à un vrai contact.
- La disponibilité du nom "Cinelo" dans l'App Store, visible seulement avec un compte.
- Google : un vrai téléphone Android sous Android 10 ou plus pour valider un compte personnel, puis 12 testeurs pendant 14 jours d'affilée.

## Refaire les images

1. Poser les captures brutes dans un dossier, sous les noms `iphone-fr-duel.png`, `android-en-ranking.png`, etc. (écrans `duel`, `ranking`, `movie`, `profiles`, `child`). Celles de l'iPhone sortent de la tâche GitHub `mobile-ios.yml` (`iphone\store`).
2. Lancer `store\build-images.ps1 -SourceDirectory <dossier>`. Il faut Microsoft Edge.
