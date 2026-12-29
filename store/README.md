# Magasins

Tout ce qu'il faut pour les fiches de l'App Store, de Google Play et du Microsoft Store. La fiche du [Microsoft Store](https://apps.microsoft.com/detail/9ND0HBPFRFPK) existe, sans version à télécharger tant que la 1.2.0 n'est pas sortie. La version iPhone est en test interne sur TestFlight, rien n'est soumis à l'App Store ni à Google Play.

| Élément | Où |
|---|---|
| Textes | [listing-fr.md](listing-fr.md) et [listing-en.md](listing-en.md) |
| Captures, icône et bannière | `images/`, créées par `build-images.ps1` |
| Google Play, étape par étape | [google-play.md](google-play.md) |
| iPhone, étape par étape | [app-store.md](app-store.md) |
| Page de confidentialité | [français](https://mooltymovie.mooltymedia.com/confidentialite), [anglais](https://mooltymovie.mooltymedia.com/en/privacy) |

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
| Contenu livré (507 films, jusqu'à deux affiches chacun) | Vraies affiches de TMDB, regardées le 28/12/2026 : armes, un peu de sang, images d'horreur, tabac, un couple en maillot enlacé ("La Piscine"). Dix films trop adultes ont été retirés le 29/12/2026, dont "Saw" et son membre coupé. 215 films ont été ajoutés ensuite, affiches regardées le 29/12/2026. Refaire les questionnaires avant d'envoyer cette version |
| Contenu en ligne, sur toutes les versions | Aucun : les affiches sont dans l'application |
| Adresse de confidentialité | `https://mooltymovie.mooltymedia.com/confidentialite` et `https://mooltymovie.mooltymedia.com/en/privacy` |

## Ce qui manque

- Les comptes Apple et Google, et la signature.
- Une adresse e-mail de contact publique : Google l'affiche, et la page d'assistance d'Apple doit mener à un vrai contact.
- La disponibilité du nom "MooltyMovie" dans l'App Store, visible seulement avec un compte.
- Google : un vrai téléphone Android sous Android 10 ou plus pour valider un compte personnel, puis 12 testeurs pendant 14 jours d'affilée.

## Microsoft Store

La version du Store est le même programme que le setup, dans un paquet MSIX. Microsoft la signe et la met à jour. Les fichiers de GitHub ne changent pas et restent non signés.

Le compte Particulier existe, le nom "MooltyMovie" est réservé et l'éditeur affiché est MooltyMedia. L'identité donnée par Microsoft est dans le script. La 4.2.1, sous l'ancien nom Cinelo, n'est plus proposée.

1. Fabriquer le paquet :

```powershell
.\installer\store\build-store-package.ps1 -OutputDirectory D:\Releases
```

2. Envoyer le `.msix`, les images `windows-*` et les textes.

| Question | Réponse |
|---|---|
| Pourquoi `runFullTrust` ? | MooltyMovie est une application de bureau WPF classique. Elle enregistre ses données sur le PC et en garde une copie dans les Documents. |
| Données personnelles | Oui : scores des films sans nom, avec un identifiant tiré au hasard, seulement avec l'accord du joueur ; identifiants techniques si on relie des appareils. |
| Âge obtenu | 12 ans et plus dans le Store, "accord parental recommandé" en Europe (PEGI) |

La tâche GitHub `windows-store.yml` fabrique un paquet de test, l'installe sur un PC jetable, joue un duel, le met à jour, le désinstalle et passe le contrôle de Microsoft (Windows App Certification Kit).

## Refaire les images

1. Poser les captures brutes dans un dossier, sous les noms `iphone-fr-duel.png`, `android-en-ranking.png`, etc. (écrans `duel`, `ranking`, `movie`, `profiles`). Celles de l'iPhone sortent de la tâche GitHub `mobile-ios.yml` (`iphone\store`).
2. Lancer `store\build-images.ps1 -SourceDirectory <dossier>`. Il faut Microsoft Edge. Les images `windows-*` viennent des captures de `docs/images`, ou du dossier s'il contient `windows-es-duel.png` et `windows-es-ranking.png`. Ajouter `-Languages fr, en, es, pt, de, it` pour les six langues.
