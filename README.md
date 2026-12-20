# Cinelo

Cinelo classe les films d'une bibliothèque Emby par duels : deux affiches s'affichent, on choisit son film préféré, et un classement Elo se construit au fil des choix.

## Technologies

- .NET 11, WPF, C#
- MVVM avec [CommunityToolkit.Mvvm](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/)
- Injection de dépendances avec `Microsoft.Extensions.Hosting`
- SQLite pour la base locale
- [TMDb](https://www.themoviedb.org/) pour les affiches et les informations des films
- xUnit v3 pour les tests

## Structure

```
Cinelo.slnx
src/Cinelo/            Application WPF (vues, view models)
src/Cinelo.Core/       Logique métier (Elo, choix des duels, données)
tests/Cinelo.Tests/    Tests unitaires de Cinelo.Core
```

## Compiler et lancer

Ouvrir `Cinelo.slnx` dans Visual Studio, puis lancer le projet `Cinelo`.

En ligne de commande :

```powershell
dotnet build Cinelo.slnx
dotnet test Cinelo.slnx
dotnet run --project src/Cinelo
```

## Duels

Un clic sur une affiche désigne le film préféré. Au clavier, les flèches ← → mettent un film en avant (l'autre s'estompe), Entrée valide ce choix et Échap l'annule. "Je ne peux pas choisir" (flèche ↓) passe le duel sans toucher au classement, et "Annuler le dernier choix" (Ctrl+Z) défait le dernier duel puis le réaffiche.

Sous chaque affiche, "Pas vu" et "Sans intérêt" écartent le film : il ne sort plus en duel et quitte le classement, sans que ses duels passés soient effacés. "Annuler le dernier choix" défait aussi un écartement. Un film écarté se réintègre depuis le classement.

### Classement Elo

Chaque film part de 1500 points. Après un duel, chaque film gagne ou perd `K × (résultat − résultat attendu)`, où le résultat attendu vaut `1 / (1 + 10^((Elo adverse − Elo) / 400))`. Le facteur K dépend du nombre de duels déjà joués par le film :

| Duels joués | K |
|---|---|
| moins de 10 | 40 |
| de 10 à 29 | 20 |
| 30 et plus | 10 |

### Choix des paires

- Un film n'affronte jamais lui-même, et seuls les films présents dans le dossier et non écartés sont proposés.
- Les films vus dans les derniers duels (jusqu'à 10) sont mis de côté.
- Le premier film est tiré au hasard, avec plus de chances pour ceux qui ont eu peu de duels, trois fois plus pour ceux qui en ont moins de 10, et moins de chances pour ceux souvent passés.
- Son adversaire est tiré parmi les films qu'il n'a pas encore affrontés, de préférence avec un Elo proche (écart large tant que le film a moins de 10 duels, plus serré ensuite).
- Chaque film peut apparaître à gauche comme à droite.

### Classement

Le bouton "Classement" (Ctrl+L) liste les films triés par Elo, avec leur nombre de duels et leur taux de victoire. Deux films à égalité d'Elo partagent le même rang. Un film qui a moins de 10 duels est marqué "provisoire". Les films sans duel sont masqués, sauf si "Films sans duel" est coché. La recherche porte sur le titre, le titre original et le réalisateur.

Un clic droit sur un film l'écarte ("Pas encore vu", "Sans intérêt pour le classement") ou le réintègre. Les films écartés n'ont pas de rang et n'apparaissent que si "Films écartés" est coché, avec leur raison et un bouton "Réintégrer". En base, la raison est dans `movies.exclusion_reason` (`not_seen`, `not_interested` ou vide).

## Version portable

Le profil `src/Cinelo/Properties/PublishProfiles/Portable.pubxml` publie `Cinelo.exe` et `e_sqlite3.dll` (le moteur SQLite) dans `C:\Cinelo\app`, pour Windows x64.

.NET n'est pas embarqué : le PC doit avoir le runtime ".NET 11 Desktop Runtime" (installé avec le SDK ou Visual Studio, sinon sur https://dotnet.microsoft.com/download/dotnet/11.0). Sans lui, Windows propose de le télécharger au lancement. Ses mises à jour de sécurité passent par Windows Update.

- Visual Studio : clic droit sur le projet `Cinelo` > Publier > profil `Portable` > Publier.
- Ligne de commande :

```powershell
dotnet publish src/Cinelo -p:PublishProfile=Portable
```

La publication ne remplace que `Cinelo.exe` et `e_sqlite3.dll` (`DeleteExistingFiles` à `false`) : `config.json`, la base, les affiches, les sauvegardes et les journaux, tous à côté de l'exe, sont conservés. Pour changer de PC, il suffit de copier le dossier, si le runtime y est installé.

### Versions

Le numéro de version est défini à un seul endroit, `<Version>` dans `Directory.Build.props`, au format `majeur.mineur.correctif` (semver). Il apparaît dans le titre de la fenêtre, dans la fenêtre Paramètres et dans les propriétés de l'exe.

Pour sortir une version :

1. Monter `<Version>` dans `Directory.Build.props`, puis commiter et pousser.
2. Poser le tag `vX.Y.Z` sur ce commit et le pousser.
3. Publier avec le profil `Portable` dans un dossier vide, puis zipper `Cinelo.exe` et `e_sqlite3.dll` en `Cinelo-X.Y.Z-win-x64.zip`, rangé dans `C:\Cinelo\releases`, hors du dépôt. Le zip ne contient ni `config.json` ni la base : la clé TMDb n'y est jamais.

## Données

La base SQLite, les affiches et les journaux ne sont pas dans ce dépôt. L'application les crée elle-même dans son dossier de données :

```
cinelo.db     Base SQLite (films, duels)
backups\      Copie de la base avant chaque mise à jour de son schéma
posters\      Cache des affiches
logs\         Journaux
```

Au premier lancement, l'application crée un `config.json` à côté de l'exe :

```json
{
  "Cinelo": {
    "MoviesDirectory": "\\\\NAS\\Vidéos\\Films",
    "DataDirectory": "",
    "TmdbApiKey": ""
  }
}
```

`DataDirectory` vide signifie le dossier de l'exe : l'application publiée est donc portable. En développement, le profil de lancement (`src/Cinelo/Properties/launchSettings.json`) le remplace par `C:\Cinelo\data` avec la variable d'environnement `Cinelo__DataDirectory`.

### TMDb

Cinelo récupère sur TMDb, en français, le titre, l'année, la durée, les genres, le réalisateur, le résumé et l'affiche de chaque film qui a un `tmdbid` dans son nom de fichier. Les infos sont lues une seule fois ; une affiche est téléchargée de nouveau seulement si son fichier manque dans `posters\`. Un film sans `tmdbid` prend l'affiche locale `<nom du fichier>-poster.jpg` posée à côté de lui par Emby.

La clé se crée dans le compte themoviedb.org, rubrique Paramètres > API. Le jeton d'accès en lecture ("API Read Access Token") est recommandé ; l'ancienne clé d'API marche aussi. Elle se renseigne dans la fenêtre Paramètres (roue dentée en haut à droite, ouverte d'office tant que la clé manque), qui l'enregistre dans `TmdbApiKey` du `config.json` du dossier de données :

- Application publiée : le `config.json` à côté de l'exe.
- Développement : `C:\Cinelo\data\config.json`, hors du dépôt. L'application le crée au premier lancement ; ses valeurs remplacent celles du `config.json` de `bin`.

Cinelo utilise l'API TMDB mais n'est ni approuvé ni certifié par TMDB.

### Schéma

Le schéma est versionné avec `PRAGMA user_version`. Chaque évolution est un script `src/Cinelo.Core/Data/Migrations/NNNN_name.sql`, appliqué au démarrage dans une transaction, après une copie de la base dans `backups\`.
