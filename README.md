# Cinelo

Cinelo classe des films par duels : deux affiches s'affichent, on choisit son film préféré, et un classement Elo se construit au fil des choix. Il propose une liste de 302 films connus, sans réglage ni internet, et peut aussi classer les films d'un dossier (bibliothèque Emby).

## Technologies

- .NET 11, WPF, C#
- MVVM avec [CommunityToolkit.Mvvm](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/)
- Injection de dépendances avec `Microsoft.Extensions.Hosting`
- SQLite pour la base locale
- [Wikidata](https://www.wikidata.org/) (CC0) pour la liste des films connus
- [TMDb](https://www.themoviedb.org/), facultatif, pour les affiches officielles et les informations des films du dossier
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

Un clic sur une affiche désigne le film préféré ; au survol, l'autre affiche s'estompe. Au clavier, les flèches ← → mettent un film en avant de la même façon, Entrée valide ce choix et Échap l'annule. Avec l'option "Choix rapide" des Paramètres, les flèches choisissent tout de suite, sans Entrée. Au centre, sous "VS", "Passer" (flèche ↓) passe le duel sans toucher au classement.

Par défaut, l'interface est animée. Le film mis en avant grandit légèrement avec un halo doré qui respire, l'autre recule. Au choix, le gagnant explose en lumière (flash, gerbe d'étincelles, reflet sur l'affiche) et, dans le coin de chaque affiche, une flèche verte s'envole ou une flèche rouge chute avec le nombre de places gagnées ou perdues. Le perdant bascule et s'efface, puis le duel suivant entre en scène et le "VS" rebondit. Dans la bande "Dernier duel", les rangs et l'Elo défilent jusqu'à leur nouvelle valeur, et les places gagnées ou perdues s'illuminent en vert ou en rouge. Un duel est important quand les deux films sont dans le même haut de classement : top 10, 20, 50 ou 100. Pour que cela reste rare, un palier ne compte que s'il représente au plus un quart des films classés du profil : top 10 à partir de 40 films classés, top 20 à partir de 80, top 50 à partir de 200, top 100 à partir de 400. Le duel s'ouvre alors comme une avant-première : l'écran s'assombrit, des projecteurs fouillent la salle et se rejoignent sur un grand titre doré "Choc du top 100", avec le rang des deux films en dessous ("5e contre 88e"). Le titre file ensuite se ranger dans le bandeau au-dessus du "VS" et une aura dorée s'allume derrière le "VS". Les projecteurs se posent alors sur les deux affiches et y restent jusqu'au vote : la lumière du perdant s'éteint, celle du gagnant s'intensifie. Plus le niveau est haut, plus la scène est riche et longue : bandes noires de cinéma et quelques flashs de photographes à partir du top 50, deux projecteurs de plus à partir du top 20, et le "Duel au sommet" pour le top 10. Choisir un film pendant la scène l'interrompt. Le bandeau reste affiché pendant tout le duel, même sans animation. Pour revenir à une interface sans animation, décoche "Animations" dans la section Ambiance des Paramètres.

Les sons accompagnent le choix d'un film, "Passer", "Écarter", "Annuler" et l'ouverture des duels importants, avec une musique de bande-annonce propre à chaque niveau (motif de piano qui monte, orchestre sur le titre, tension en attendant le vote, résolution au choix). Ils sont activés par défaut et se coupent pendant les duels avec le bouton haut-parleur ou la touche M, ou avec la case "Sons" de la même section, indépendamment des animations. Aucun fichier audio n'est embarqué : `src/Cinelo.Core/Sounds` les calcule au démarrage et [NAudio](https://github.com/naudio/NAudio) les joue.

Après chaque choix, une bande discrète "Dernier duel" rappelle sous les affiches le nouveau rang du gagnant et du perdant (combien de places ils ont gagnées ou perdues, ou une étiquette "Nouveau" pour un film qui entre au classement) leur Elo avec sa variation, et leur bilan de victoires et de défaites. Son bouton "Annuler" (Ctrl+Z) défait ce duel et le réaffiche. Pendant le duel, rien n'est affiché par défaut pour ne pas influencer le choix ; l'option "Afficher le rang et les stats des films pendant les duels" des Paramètres ajoute à la fiche de chaque film les mêmes tuiles Rang, Elo et Bilan, et s'applique dès l'enregistrement, au duel en cours. Avec cette option, le film qui a le plus de chances de gagner le duel d'après l'Elo des deux films porte en haut de son affiche un badge doré "Favori" avec ce pourcentage, même si le duel est serré, et sa fiche passe en or (rien n'est estimé tant qu'aucun des deux films n'a joué, ni à 50 % contre 50 %). Un film qui a joué sans jamais perdre est cerclé d'un liseré bleu glacier lumineux, avec un onglet "Invaincu" et son nombre de victoires au-dessus de l'affiche ; sa tuile "Bilan" devient "Invaincu" en bleu. Le rang des trois premiers prend la couleur de leur médaille.

Sous chaque fiche, "Écarter ce film" retire un film pas vu ou sans intérêt : il ne sort plus en duel et quitte le classement, sans que ses duels passés soient effacés. L'autre film reste à sa place et reçoit un nouvel adversaire, qu'on peut écarter à son tour. Le bouton "Annuler" de la bande du bas défait aussi un écartement. Un film écarté se réintègre depuis le classement.

### Profils

Chaque profil a ses propres duels, son classement Elo, sa barre de progression et ses films écartés : les films et leurs affiches sont communs, le reste ne se mélange pas. Le bouton du profil, en haut à droite à côté de "Classement", affiche l'avatar et le nom du profil en cours et ouvre la liste des profils ; Cinelo rouvre le dernier utilisé. "Gérer les profils..." ajoute, renomme ou supprime un profil (la suppression efface ses duels, après confirmation) et choisit son type : "Tous les films", "Enfant" ou "Cinéma d'auteur". Chaque ligne affiche le nombre de duels du profil. Renommer un profil garde son classement : pour une autre personne, il faut "Ajouter un profil". Passer en "Enfant" ou en "Cinéma d'auteur" un profil qui a déjà des duels demande une confirmation.

Un profil enfant ne propose, en duel comme dans son classement, que les films dont les genres TMDb contiennent "Animation" ou "Familial". Dans le classement d'un profil "Tous les films", le menu d'un film (clic droit ou ⋯) propose "Proposer aux profils enfants" ou "Ne pas proposer aux profils enfants" pour corriger un genre trompeur ; le film affiche alors "pour les enfants" dans sa ligne. En base, movies.for_children vaut 1 ou 0 pour ces corrections et reste vide quand le genre décide.

Un profil cinéma d'auteur garde les films "Histoire" et "Documentaire", les drames sans action, science-fiction, horreur, fantastique ni animation, les films d'avant 1970 (sauf dessins animés et films familiaux), ainsi que des listes de réalisateurs, d'œuvres littéraires et de films cultes très connus (Titanic, Avatar, Gladiator...). Quelques drames grand public, comme les suites de Rocky, sont retirés. La règle et ses listes sont dans `src/Cinelo.Core/Movies/ArthouseMovies.cs`. Le même menu du classement corrige un film au cas par cas ; movies.for_arthouse suit le même principe que for_children.

### Films proposés

Chaque profil choisit d'où viennent ses films : "Mon dossier", "Films connus" ou "Les deux" (`profiles.source` : `library`, `catalog` ou `both`). Une nouvelle installation démarre sur "Films connus" ; un profil créé avant la 3.0.0 reste sur "Mon dossier". Changer ce choix n'efface aucun duel : les films masqués reviennent avec leur classement si on le remet.

La liste des films connus est embarquée : `src/Cinelo.Core/Catalog/catalog.json`, 302 films dont 101 pour la France, chacun avec son identifiant Wikidata et son numéro TMDb. Elle n'entre dans la base que si au moins un profil l'utilise. Un film du dossier est reconnu par son numéro TMDb, sinon par son titre et son année : il garde alors sa fiche, son affiche et ses duels. Pour les films sans fichier, les profils "Enfant" et "Cinéma d'auteur" suivent les thèmes de la liste ; le menu du classement permet toujours de corriger au cas par cas.

### Affiches

Les affiches officielles ne peuvent pas être distribuées avec l'application. Les films connus ont donc une affiche propre à Cinelo : une image `src/Cinelo/Assets/Posters/<identifiant Wikidata>.jpg` (600 x 900) si elle existe, sinon une affiche provisoire tracée par `CatalogArtworkRenderer`. Avec une clé TMDb et l'option "Affiches officielles pour les films connus", l'affiche officielle est téléchargée et prend sa place ; celle de Cinelo revient si elle manque ou si l'option est décochée. Un film du dossier qui n'est pas dans la liste garde toujours son affiche officielle ou locale.

### Classement Elo

Chaque film part de 1500 points. Après un duel, chaque film gagne ou perd `K × (résultat − résultat attendu)`, où le résultat attendu vaut `1 / (1 + 10^((Elo adverse − Elo) / 400))`. Le facteur K dépend du nombre de duels déjà joués par le film :

| Duels joués | K |
|---|---|
| moins de 10 | 40 |
| de 10 à 29 | 20 |
| 30 et plus | 10 |

### Choix des paires

- Un film n'affronte jamais lui-même, et seuls les films disponibles pour le profil (fichier présent dans le dossier, ou film de la liste) et non écartés sont proposés.
- Les films vus dans les derniers duels (jusqu'à 10) sont mis de côté.
- Tant qu'il reste des films sans aucun duel, le premier film est tiré parmi eux : chaque duel fait entrer au moins un nouveau film au classement. Son adversaire, lui, peut être déjà classé.
- Parmi les films possibles, le premier est tiré au hasard, avec plus de chances pour ceux qui ont eu peu de duels, trois fois plus pour ceux qui en ont moins de 10, et moins de chances pour ceux souvent passés.
- Son adversaire est tiré parmi les films qu'il n'a pas encore affrontés, de préférence avec un Elo proche (écart large tant que le film a moins de 10 duels, plus serré ensuite).
- Chaque film peut apparaître à gauche comme à droite.

### Classement

Le bouton "Classement" (Ctrl+L) liste les films triés par Elo, avec leur nombre de duels et leur taux de victoire. Deux films à égalité d'Elo partagent le même rang. Les trois premiers portent une médaille d'or, d'argent et de bronze sur une ligne teintée de leur couleur. Dans l'onglet "Classés", sans recherche, des intertitres "Top 10", "Top 20", "Top 50" et "Au-delà du top 50" découpent la liste ; les rangs 4 à 10 sont cerclés, ceux jusqu'au 50e sont en blanc et les suivants en gris. Un film qui n'a jamais perdu a sa vignette cerclée de bleu glacier et un onglet "Invaincu" avec son nombre de victoires à côté de son titre. Trois onglets séparent les films classés, les films sans duel et les films écartés, chacun avec son nombre de films. En haut à gauche de l'écran du duel, une barre à trois niveaux de doré suit la progression des films retenus (non écartés), calée sur les paliers du facteur K : classés (au moins 1 duel), stables (10 duels) et fiables (30 duels). Le nombre de films écartés est rappelé en dessous. La recherche porte sur le titre, le titre original et le réalisateur.

Un clic droit sur un film, ou le bouton ⋯ en bout de ligne, l'écarte ou le réintègre. Les films écartés n'ont pas de rang ; l'onglet "Écartés" les liste avec un bouton "Réintégrer". En base, `profile_movies.exclusion_reason` vaut `not_seen` pour un film écarté (`not_interested` reste accepté pour ceux écartés en 1.1 et 1.2) et est vide sinon.

### À propos

Le bouton ⓘ (ou F1) ouvre la fenêtre À propos : version, auteur, résumé de la bibliothèque, dossier des données, lien vers le dépôt GitHub et mention de TMDb.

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

Le numéro de version est défini à un seul endroit, `<Version>` dans `Directory.Build.props`, au format `majeur.mineur.correctif` (semver). Il apparaît dans le titre de la fenêtre, dans la fenêtre À propos et dans les propriétés de l'exe. Les nouveautés de chaque version sont listées dans [CHANGELOG.md](CHANGELOG.md).

Pour sortir une version :

1. Monter `<Version>` dans `Directory.Build.props`, ajouter la version en tête de `CHANGELOG.md`, puis commiter et pousser.
2. Poser le tag `vX.Y.Z` sur ce commit et le pousser.
3. Publier avec le profil `Portable` dans un dossier vide, puis zipper `Cinelo.exe` et `e_sqlite3.dll` en `Cinelo-X.Y.Z-win-x64.zip`, rangé dans `C:\Cinelo\releases`, hors du dépôt. Le zip ne contient ni `config.json` ni la base : la clé TMDb n'y est jamais.

## Données

La base SQLite, les affiches et les journaux ne sont pas dans ce dépôt. L'application les crée elle-même dans son dossier de données :

```
cinelo.db     Base SQLite (films, profils, duels)
backups\      Copie de la base avant chaque mise à jour de son schéma
posters\      Cache des affiches
logs\         Journaux
```

Au premier lancement, l'application crée un `config.json` à côté de l'exe :

```json
{
  "Cinelo": {
    "MoviesDirectory": "",
    "DataDirectory": "",
    "TmdbApiKey": "",
    "OfficialPosters": true
  }
}
```

`MoviesDirectory` vide signifie qu'aucun dossier n'est lu. `DataDirectory` vide signifie le dossier de l'exe : l'application publiée est donc portable. En développement, le profil de lancement (`src/Cinelo/Properties/launchSettings.json`) le remplace par `C:\Cinelo\data` avec la variable d'environnement `Cinelo__DataDirectory`.

### TMDb

La clé est facultative. Avec un dossier, Cinelo récupère sur TMDb, en français, le titre, l'année, la durée, les genres, le réalisateur, le résumé et l'affiche de chaque film qui a un `tmdbid` dans son nom de fichier. Les infos sont lues une seule fois ; une affiche est téléchargée de nouveau seulement si son fichier manque dans `posters\`. Un film sans `tmdbid` prend l'affiche locale `<nom du fichier>-poster.jpg` posée à côté de lui par Emby.

La clé se crée dans le compte themoviedb.org, rubrique Paramètres > API. Le jeton d'accès en lecture ("API Read Access Token") est recommandé ; l'ancienne clé d'API marche aussi. Elle se renseigne dans la fenêtre Paramètres (roue dentée en haut à droite, ouverte d'office quand un dossier est indiqué sans clé), qui l'enregistre dans `TmdbApiKey` du `config.json` du dossier de données :

- Application publiée : le `config.json` à côté de l'exe.
- Développement : `C:\Cinelo\data\config.json`, hors du dépôt. L'application le crée au premier lancement ; ses valeurs remplacent celles du `config.json` de `bin`.

Cinelo utilise l'API TMDB mais n'est ni approuvé ni certifié par TMDB.

### Schéma

Le schéma est versionné avec `PRAGMA user_version`. Chaque évolution est un script `src/Cinelo.Core/Data/Migrations/NNNN_name.sql`, appliqué au démarrage dans une transaction, après une copie de la base dans `backups\`.
