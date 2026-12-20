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

Un clic sur une affiche (ou les flèches ← →) désigne le film préféré. "Je ne peux pas choisir" (flèche ↓) passe le duel sans toucher au classement, et "Annuler le dernier choix" (Ctrl+Z) défait le dernier duel puis le réaffiche.

### Classement Elo

Chaque film part de 1500 points. Après un duel, chaque film gagne ou perd `K × (résultat − résultat attendu)`, où le résultat attendu vaut `1 / (1 + 10^((Elo adverse − Elo) / 400))`. Le facteur K dépend du nombre de duels déjà joués par le film :

| Duels joués | K |
|---|---|
| moins de 10 | 40 |
| de 10 à 29 | 20 |
| 30 et plus | 10 |

### Choix des paires

- Un film n'affronte jamais lui-même, et seuls les films présents dans le dossier sont proposés.
- Les films vus dans les derniers duels (jusqu'à 10) sont mis de côté.
- Le premier film est tiré au hasard, avec plus de chances pour ceux qui ont eu peu de duels, trois fois plus pour ceux qui en ont moins de 10, et moins de chances pour ceux souvent passés.
- Son adversaire est tiré parmi les films qu'il n'a pas encore affrontés, de préférence avec un Elo proche (écart large tant que le film a moins de 10 duels, plus serré ensuite).
- Chaque film peut apparaître à gauche comme à droite.

### Classement

Le bouton "Classement" (Ctrl+L) liste les films triés par Elo, avec leur nombre de duels et leur taux de victoire. Deux films à égalité d'Elo partagent le même rang. Un film qui a moins de 10 duels est marqué "provisoire". Les films sans duel sont masqués, sauf si "Films sans duel" est coché. La recherche porte sur le titre, le titre original et le réalisateur.

## Version portable

Le profil `src/Cinelo/Properties/PublishProfiles/Portable.pubxml` publie un seul `Cinelo.exe` (Windows x64, .NET embarqué, rien à installer) dans `C:\Cinelo\app`.

- Visual Studio : clic droit sur le projet `Cinelo` > Publier > profil `Portable` > Publier.
- Ligne de commande :

```powershell
dotnet publish src/Cinelo -p:PublishProfile=Portable
```

La publication ne remplace que `Cinelo.exe` (`DeleteExistingFiles` à `false`) : `config.json`, la base, les affiches, les sauvegardes et les journaux, tous à côté de l'exe, sont conservés. Pour changer de PC, il suffit de copier le dossier.

WPF contient une bibliothèque en code mixte C++/.NET (`DirectWriteForwarder.dll`) qui ne se charge pas depuis l'intérieur de l'exe. Le profil active donc `IncludeAllContentForSelfExtract` : au premier lancement, l'exe extrait ses bibliothèques dans `%TEMP%\.net\Cinelo` (environ 150 Mo), puis les réutilise. L'avertissement NETSDK1244, qui conseille le mode en mémoire, est désactivé pour cette raison. Les données restent dans le dossier de l'exe, jamais dans ce cache.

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
