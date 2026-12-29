# Magasins

Tout ce qu'il faut pour les fiches de l'App Store, de Google Play et du Microsoft Store. La version Windows est en ligne dans le [Microsoft Store](https://apps.microsoft.com/detail/9ND0HBPFRFPK) depuis le 27 décembre 2026. La version iPhone est en test interne sur TestFlight, rien n'est soumis à l'App Store ni à Google Play.

| Élément | Où |
|---|---|
| Textes | [listing-fr.md](listing-fr.md) et [listing-en.md](listing-en.md) |
| Captures, icône et bannière | `images/`, créées par `build-images.ps1` |
| Google Play, étape par étape | [google-play.md](google-play.md) |
| iPhone, étape par étape | [app-store.md](app-store.md) |
| Page de confidentialité | [français](https://cinelo.mooltymedia.com/confidentialite), [anglais](https://cinelo.mooltymedia.com/en/privacy) |

## Réponses aux questionnaires

| Question | Réponse |
|---|---|
| Prix | Gratuit, sans achat |
| Catégorie | Divertissement |
| Données collectées (Apple) | "Identifiant de l'utilisateur" et "Identifiant de l'appareil", voir [app-store.md](app-store.md) |
| Sécurité des données (Google) | "ID utilisateur" et "Appareil ou autres ID", voir [google-play.md](google-play.md) |
| Publicité | Non |
| Chiffrement (Apple) | Aucun, déclaré dans `Info.plist` (`ITSAppUsesNonExemptEncryption`) |
| Partage entre utilisateurs, achats, position | Non |
| Contenu livré (292 affiches et titres) | Vraies affiches de TMDB, regardées le 28/12/2026 : armes, un peu de sang, images d'horreur, tabac, un couple en maillot enlacé ("La Piscine"). Dix films trop adultes ont été retirés le 29/12/2026, dont "Saw" et son membre coupé. Refaire les questionnaires avant d'envoyer cette version |
| Contenu en ligne, sur toutes les versions | Oui, avec un PC relié : les affiches des films de son dossier viennent de TMDB et peuvent montrer violence, nudité ou drogue. Ce n'est pas l'objet principal |
| Adresse de confidentialité | `https://cinelo.mooltymedia.com/confidentialite` et `https://cinelo.mooltymedia.com/en/privacy` |

## Ce qui manque

- Les comptes Apple et Google, et la signature.
- Une adresse e-mail de contact publique : Google l'affiche, et la page d'assistance d'Apple doit mener à un vrai contact.
- La disponibilité du nom "Cinelo" dans l'App Store, visible seulement avec un compte.
- Google : un vrai téléphone Android sous Android 10 ou plus pour valider un compte personnel, puis 12 testeurs pendant 14 jours d'affilée.

## Microsoft Store

La version du Store est le même programme que le setup, dans un paquet MSIX. Microsoft la signe et la met à jour. Les fichiers de GitHub ne changent pas et restent non signés.

Le compte Particulier existe, le nom "Cinelo" est réservé et l'éditeur affiché est MooltyMedia. L'identité donnée par Microsoft est dans le script. La 4.2.1 est en ligne.

1. Fabriquer le paquet :

```powershell
.\installer\store\build-store-package.ps1 -OutputDirectory D:\Releases
```

2. Envoyer le `.msix`, les images `windows-*` et les textes.

| Question | Réponse |
|---|---|
| Pourquoi `runFullTrust` ? | Cinelo est une application de bureau WPF classique. Elle lit le dossier de films choisi par l'utilisateur et enregistre ses données sur son PC. |
| Données personnelles | Aucune collectée. Répondre "Oui" pour pouvoir donner l'adresse de confidentialité. |
| Âge obtenu | 12 ans et plus dans le Store, "accord parental recommandé" en Europe (PEGI) |

La tâche GitHub `windows-store.yml` fabrique un paquet de test, l'installe sur un PC jetable, joue un duel, le met à jour, le désinstalle et passe le contrôle de Microsoft (Windows App Certification Kit).

## Refaire les images

1. Poser les captures brutes dans un dossier, sous les noms `iphone-fr-duel.png`, `android-en-ranking.png`, etc. (écrans `duel`, `ranking`, `movie`, `profiles`). Celles de l'iPhone sortent de la tâche GitHub `mobile-ios.yml` (`iphone\store`).
2. Lancer `store\build-images.ps1 -SourceDirectory <dossier>`. Il faut Microsoft Edge. Les images `windows-*` viennent des captures de `docs/images`.
