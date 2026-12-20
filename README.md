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
