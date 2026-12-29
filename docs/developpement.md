# Développer Cinelo

[Retour à la présentation](../README.fr.md)

## Technologies

- .NET 11, WPF, C#
- MVVM avec [CommunityToolkit.Mvvm](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/)
- Injection de dépendances avec `Microsoft.Extensions.Hosting`
- SQLite pour la base locale
- [Wikidata](https://www.wikidata.org/) (CC0) pour la liste des films connus
- [TMDB](https://www.themoviedb.org/), facultatif, pour les affiches officielles et les informations des films du dossier
- xUnit v3 pour les tests

## Structure

```
Cinelo.slnx
src/Cinelo/            Application WPF (vues, view models)
src/Cinelo.Core/       Logique métier (Elo, choix des duels, données)
src/Cinelo.Mobile/     Application mobile (.NET MAUI), en préparation
src/Cinelo.Server/     Serveur de synchronisation (ASP.NET Core, base SQLite)
tests/Cinelo.Tests/    Tests de Cinelo.Core et du serveur
installer/             Setup (Inno Setup), paquet du Microsoft Store et script de fabrication des fichiers de release
```

## Compiler et lancer

Ouvrir `Cinelo.slnx` dans Visual Studio, puis lancer le projet `Cinelo`.

En ligne de commande :

```powershell
dotnet build Cinelo.slnx
dotnet test Cinelo.slnx
dotnet run --project src/Cinelo
```

La solution contient aussi le projet mobile, qui demande la charge de travail MAUI de Visual Studio. Sans elle, compiler seulement `src/Cinelo` et `tests/Cinelo.Tests`.

## Version portable

Le profil `src/Cinelo/Properties/PublishProfiles/Portable.pubxml` publie `Cinelo.exe` et `e_sqlite3.dll` (le moteur SQLite) dans `src\Cinelo\bin\publish`, pour Windows x64. Pour publier ailleurs, créer à la racine du dépôt un fichier `Local.props`, ignoré par git :

```xml
<Project>
  <PropertyGroup>
    <CineloPublishDir>D:\Applications\Cinelo\</CineloPublishDir>
  </PropertyGroup>
</Project>
```

.NET n'est pas embarqué : le PC doit avoir le runtime ".NET 11 Desktop Runtime" (installé avec le SDK ou Visual Studio, sinon sur https://dotnet.microsoft.com/download/dotnet/11.0). Sans lui, Windows propose de le télécharger au lancement. Ses mises à jour de sécurité passent par Windows Update.

- Visual Studio : clic droit sur le projet `Cinelo` > Publier > profil `Portable` > Publier.
- Ligne de commande :

```powershell
dotnet publish src/Cinelo -p:PublishProfile=Portable
```

La publication ne remplace que `Cinelo.exe` et `e_sqlite3.dll` (`DeleteExistingFiles` à `false`) : `config.json`, la base, les affiches, les sauvegardes et les journaux, tous à côté de l'exe, sont conservés. Pour changer de PC, il suffit de copier le dossier, si le runtime y est installé.

## Version complète et setup

Le profil `Complete.pubxml` publie Cinelo avec .NET inclus dans `src\Cinelo\bin\publish-complete`, ou dans `CineloCompletePublishDir`. `DirectWriteForwarder.dll` et `System.Printing.dll` restent à côté de l'exe : WPF ne sait pas les charger depuis un exe unique et Cinelo planterait au lancement. .NET n'est alors plus mis à jour par Windows Update : une nouvelle version de Cinelo apporte ses correctifs.

`installer/Cinelo.iss` fabrique le setup avec [Inno Setup](https://jrsoftware.org/isinfo.php) 6.7 :

- par défaut, installation pour l'utilisateur seul dans `%LOCALAPPDATA%\Programs\MooltyMedia\Cinelo`, sans droits d'administrateur ;
- au choix, installation pour tous dans `C:\Program Files\MooltyMedia\Cinelo` ;
- `installer/config.json` est posé à côté de l'exe et envoie les données dans `%LOCALAPPDATA%\MooltyMedia\Cinelo`, propres à chaque utilisateur. La désinstallation ne les supprime pas ;
- le setup et la désinstallation demandent de fermer Cinelo s'il est ouvert, grâce au mutex `MooltyMedia.Cinelo`.

Pour passer d'une version portable à la version installée, fermer Cinelo et copier `cinelo.db`, `config.json` et `posters\` dans le dossier de données (À propos > Ouvrir le dossier).

Les deux profils ne doivent pas partager leurs fichiers intermédiaires : publier `Portable` après `Complete` dans les mêmes dossiers donne un exe qui plante au démarrage. `installer/build-release.ps1` compile donc chaque version dans son propre dossier (`--artifacts-path`). À la main, supprimer `src\Cinelo\obj\Release` entre les deux.

### Microsoft Store

`installer/store/build-store-package.ps1` met la version `Complete` dans un paquet MSIX, avec le manifeste `AppxManifest.xml` et des logos tirés de l'icône. Il faut le SDK Windows. Le Store signe le paquet lui-même. Dans ce paquet :

- `StorePackage` reconnaît la version du Store. Le dossier du programme est en lecture seule : `config.json`, la base et les affiches vont dans `%LOCALAPPDATA%\Packages\<paquet>\LocalState`, que Windows efface à la désinstallation ;
- `AutomaticBackup` garde donc une copie de la base dans `Documents\Cinelo`, avec le même `CloudBackup` que l'iPhone, sans la clé ni l'état de la liaison (`keepsLink: false`). `installation.txt` identifie l'installation et marque que la reprise a déjà été proposée. `Cinelo__BackupDirectory` active cette copie dans un autre dossier pour l'essayer sans le Store ;
- Cinelo ne cherche pas de mise à jour sur GitHub et n'affiche pas ce réglage.

Les étapes de publication sont dans [store/README.md](../store/README.md). `tests/store/check-store-package.ps1` vérifie le paquet, ou un exe normal avec `-Program`.

### Versions

Le numéro de version est défini à un seul endroit, `<Version>` dans `Directory.Build.props`, au format `majeur.mineur.correctif` (semver). C'est le même pour le PC, le Microsoft Store, Android et l'iPhone ; seul le serveur a le sien. Il apparaît dans le titre de la fenêtre, dans À propos et dans les propriétés de l'exe. Les nouveautés de chaque version sont listées dans [CHANGELOG.md](../CHANGELOG.md), avec "PC" ou "Mobile" quand une ligne ne concerne que l'un.

Le numéro monte dès qu'un paquet modifié est distribué, même en test (TestFlight, Google Play) : un même numéro veut dire le même contenu partout. Une plateforme peut sauter un numéro. Les numéros sont repartis de 1.1.0 après la 4.2.1 : la mise à jour intégrée ignore donc la release `v4.2.1` (`UpdateClient`). Le code interne d'Android est calculé depuis la version (1.1.0 donne 10100) ; le numéro de build de l'iPhone est celui de la tâche GitHub.

Pour sortir une version :

1. Monter `<Version>` dans `Directory.Build.props`, ajouter la version en tête de `CHANGELOG.md`, puis commiter et pousser.
2. Poser le tag `vX.Y.Z` sur ce commit et le pousser.
3. Fabriquer le setup et les deux zips portables :

```powershell
.\installer\build-release.ps1 -OutputDirectory D:\Releases -InnoSetupCompiler "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
```

Les zips ne contiennent ni `config.json` ni la base, et le `config.json` du setup ne contient que `DataDirectory` : la clé TMDB n'y est jamais.

### Une seule instance

`InstanceLock` n'autorise qu'un Cinelo par session Windows, quelle que soit la façon de l'installer (Microsoft Store, setup, portable), avec un mutex au nom fixe. Une deuxième instance demande à la première de se montrer, puis se ferme. Si la première est en train de se fermer, elle prend sa place. Un deuxième mutex, dont le nom dépend du dossier de données, protège aussi des versions jusqu'à la 4.2.1, qui n'ont que celui-là.

Une version lancée depuis Visual Studio (`Cinelo.dll` présent) utilise un autre nom : elle s'ouvre à côté du Cinelo installé, avec un autre `DataDirectory`. Pour ouvrir plusieurs instances d'essai, ou essayer un exe publié, donner à chacune un nom avec `Cinelo__InstanceName`.

### Mise à jour depuis Cinelo

`src/Cinelo.Core/Updates` lit la dernière release avec l'API de GitHub, sans clé, et compare son tag à la version de l'appli. Le fichier à prendre dépend de l'installation : setup s'il y a un `unins000.exe` à côté de l'exe, zip complet s'il y a `wpfgfx_cor3.dll`, zip léger sinon. Une version lancée depuis Visual Studio (`Cinelo.dll` présent) ne cherche rien.

- Les noms des 3 fichiers et le tag `vX.Y.Z` ne doivent pas changer : les versions déjà installées les cherchent sous ces noms.
- Le fichier est téléchargé dans `updates\` du dossier de données. Sa taille et son SHA-256 doivent être ceux annoncés par GitHub, sinon il est supprimé.
- Setup : il est lancé avec `/SILENT /RELAUNCH=1` et relance Cinelo à la fin.
- Portable : le nouvel exe est lancé depuis `updates\` avec `--install-update`. Il attend la fermeture de l'ancien, remplace les fichiers du programme, puis relance Cinelo. En cas d'échec, il remet les anciens fichiers. Il ne copie jamais `config.json` ni la base. Cette option doit rester comprise par toutes les versions suivantes.
- `updates\` est vidé au lancement suivant.

## Version mobile

`src/Cinelo.Mobile` est la version téléphone, en .NET MAUI. Elle est en préparation et pas encore publiée. Elle utilise `Cinelo.Core`, donc le même calcul Elo et le même schéma de base, ainsi que les affiches et une partie des view models de `src/Cinelo`, liés dans son `.csproj` : un changement dans ces fichiers touche les deux applications.

- Android est la cible principale. La cible Windows sert seulement à essayer l'application dans une fenêtre, avec ses données dans `data\` à côté de l'exe.
- L'iPhone se compile seulement sur un Mac. La tâche GitHub `.github/workflows/mobile-ios.yml` le fait à chaque changement poussé dans `src/Cinelo.Mobile` : elle compile Cinelo, l'ouvre dans un iPhone simulé, joue quelques duels et crée un deuxième profil avec [Maestro](https://maestro.dev) (`tests/mobile/ios.yaml`) et garde les captures 14 jours. La même tâche refait le parcours avec la version finale (`Release`), réduite comme pour un vrai iPhone, sur une installation neuve, et la compile aussi pour un vrai iPhone, sans signature (captures dans `iphone-release`). Lancée à la main (`gh workflow run mobile-ios.yml --ref main`), elle télécharge d'abord les affiches TMDB avec le secret `TMDB_KEY` : c'est ainsi qu'on refait les captures des README et des magasins. À chaque changement poussé, elle s'en passe. Le duel et le classement des README viennent d'un jeu de démonstration, `tests/mobile/demo.sql` et `demo-duel.sql`, le même sur PC, Android et iPhone. Depuis Windows, `-p:CineloIos=true -f net11.0-ios` vérifie au moins le code.
- La sauvegarde après désinstallation passe par le compte du téléphone. Android s'en charge seul (`allowBackup`). L'identifiant de l'installation est dans `no_backup`, pour qu'un téléphone restauré devienne un nouvel appareil et reçoive aussi ce que l'ancien avait envoyé après la sauvegarde. Sur iPhone, `CloudBackup` range une copie compressée de la base dans le stockage clé-valeur d'iCloud (1 Mo au plus, environ 25 octets par duel), une par installation, chiffrée (`CloudBackupSeal`, AES-GCM) avec une clé rangée dans le trousseau iCloud (`ICloudKeychain`). Sans la clé, Cinelo démarre, dit que la copie est illisible et ne l'efface pas ; si le trousseau est en panne, rien n'est envoyé. Une copie en clair d'une ancienne version reste lisible, puis est chiffrée à la sauvegarde suivante. Une installation neuve ne remplace donc jamais l'ancienne copie. Désinstaller ne les efface pas : "Effacer la copie iCloud" (`EraseAsync`) les supprime toutes, avec leurs clés, et suspend la sauvegarde de l'appareil, sinon la copie reviendrait en quittant Cinelo. Le droit iCloud est dans `Platforms/iOS/Cinelo.entitlements`, utilisé seulement pour un vrai iPhone (`ios-arm64`) signé : un fichier nommé `Entitlements.plist` serait pris aussi pour le simulateur, qui réclamerait alors une signature Apple. En Debug, `Cinelo__CloudDirectory` remplace iCloud par un dossier et le trousseau par son sous-dossier `Clés`.
- Le téléphone n'a pas de clé TMDB. Les films connus ont leur affiche dans l'application. Pour un film du dossier d'un PC relié, le PC partage l'adresse de l'affiche (`movies.tmdb_poster_path`) et `PosterUpdater` la télécharge en arrière-plan avec le même `MetadataUpdater` que le PC, puis de nouveau après 150 jours. Ces fichiers vont hors des sauvegardes : `no_backup` sur Android, dont la sauvegarde est limitée à 25 Mo, et un dossier exclu d'iCloud sur iPhone. En Debug, `Cinelo__TmdbDirectory` remplace TMDB par un dossier d'images.
- Sa version est celle de `Directory.Build.props`, comme sur PC ([Versions](#versions)).
- Ses textes propres sont dans `MobileTexts.cs`, les autres viennent de `Strings`.
- Le halo prend la couleur dominante de l'affiche, calculée à son chargement (`PosterColors`).
- La tâche GitHub `.github/workflows/mobile-testflight.yml`, lancée à la main, signe la version iPhone et l'envoie à TestFlight. Ses clés sont des secrets de l'environnement `testflight`, préparés par `store/ios-keys.ps1` ([étapes](../store/app-store.md)). Elle télécharge aussi les affiches, avec le secret `TMDB_KEY` du même environnement.
- Aucune clé de signature ne doit entrer dans le dépôt.
- Les fiches de l'App Store et de Google Play, leurs images et les réponses aux questionnaires sont dans [store](../store/README.md). Un changement dans ce que Cinelo envoie ou enregistre doit aussi être écrit dans la page de confidentialité du site, en [français](https://cinelo.mooltymedia.com/confidentialite) et en [anglais](https://cinelo.mooltymedia.com/en/privacy), qui est dans le dépôt MooltyMediaWeb. [confidentialite.md](confidentialite.md) et [privacy.md](privacy.md) y renvoient, pour les versions déjà distribuées.

```powershell
dotnet build src/Cinelo.Mobile -f net11.0-windows10.0.19041.0
dotnet build src/Cinelo.Mobile -f net11.0-android
```

## Textes

Les textes affichés sont dans `src/Cinelo.Core/Localization/Strings.resx`. La classe `Strings` est générée à la compilation : un texte manquant est une erreur de compilation. Dans une fenêtre, un texte s'écrit `{x:Static text:Strings.Common_Close}`. Dans le code, `TextFormat` remplit les textes à trous et gère les pluriels (`_One` et `_Other`), les rangs et les nombres.

L'anglais est dans `Strings.en.resx`. Un test vérifie que les deux fichiers ont les mêmes textes et les mêmes trous. La langue est le réglage `Language` (`fr` ou `en`) de `config.json`, modifiable dans les Paramètres et appliqué au démarrage. Vide, il vaut le français s'il y a déjà une base, sinon la langue de Windows, ou l'anglais si Cinelo ne la connaît pas. Pour ajouter une langue : un fichier `Strings.xx.resx`, une ligne dans `AppLanguages`, et `xx` dans `SatelliteResourceLanguages` des deux profils de publication.

Pour les films connus, la base garde toujours le titre français : `Movie.DisplayTitle` les traduit à l'affichage avec le champ `englishTitle` de `catalog.json`. Un film sans `englishTitle` garde son titre français, comme un film dont le titre a été changé. La recherche du classement trouve les deux titres.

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
    "Language": "",
    "MoviesDirectory": "",
    "DataDirectory": "",
    "TmdbApiKey": ""
  }
}
```

`MoviesDirectory` vide signifie qu'aucun dossier n'est lu. `DataDirectory` vide signifie le dossier de l'exe : l'application publiée est donc portable. Il accepte les variables d'environnement, comme `%LOCALAPPDATA%`. En développement, le profil de lancement (`src/Cinelo/Properties/launchSettings.json`) le remplace par un dossier `data` placé deux niveaux au-dessus du dépôt, avec la variable d'environnement `Cinelo__DataDirectory`.

### TMDB

La clé est facultative. Avec un dossier, Cinelo récupère sur TMDB, dans la langue de l'application, le titre, l'année, la durée, les genres, le réalisateur, le résumé et l'affiche de chaque film qui a un `tmdbid` dans son nom de fichier. Une affiche est téléchargée de nouveau si son fichier manque dans `posters\`. Les conditions de TMDB limitent la conservation des données à 6 mois : au lancement, après l'affichage du duel, `MetadataUpdater.RefreshExpiredAsync` relit les infos (`movies.metadata_updated_at`) et les affiches officielles (date du fichier) de plus de 150 jours. La même méthode relit les films dont `movies.tmdb_language` n'est pas la langue actuelle (vide vaut `fr`), ce qui traduit le dossier après un changement de langue. L'ancienne version reste en place tant que la nouvelle n'est pas téléchargée, et la mise à jour s'arrête après 5 échecs pour reprendre au lancement suivant. Le premier téléchargement s'arrête aussi après 5 échecs de suite. Un film sans `tmdbid` prend l'affiche locale `<nom du fichier>-poster.jpg` posée à côté de lui par Emby.

La clé se crée dans le compte themoviedb.org, rubrique Paramètres > API. Le jeton d'accès en lecture ("API Read Access Token") est recommandé ; l'ancienne clé d'API marche aussi. Elle se renseigne dans la fenêtre Paramètres (roue dentée en haut à droite, ouverte d'office quand un dossier est indiqué sans clé), qui l'enregistre dans `TmdbApiKey` du `config.json` du dossier de données :

- Application publiée : le `config.json` à côté de l'exe.
- Développement : le `config.json` de ce dossier `data`, hors du dépôt. L'application le crée au premier lancement ; ses valeurs remplacent celles du `config.json` de `bin`.

Ce produit utilise TMDB et les API de TMDB, mais n'est ni soutenu, ni certifié, ni approuvé de quelque façon par TMDB.

### Affiches des films connus

`WithdrawnMovies.cs` liste les films retirés de `catalog.json` parce qu'ils sont trop adultes, par identifiant Wikidata et numéro TMDB. Pour en retirer un autre : l'enlever de `catalog.json`, l'ajouter à cette liste, puis relancer `installer/get-posters.ps1 -Check`, qui efface aussi son affiche.

Les affiches des 292 films de `catalog.json` viennent de TMDB et sont embarquées dans l'application. Elles ne sont pas dans ce dépôt : `installer/get-posters.ps1` les télécharge dans `src/Cinelo/Assets/TmdbPosters`, que git ignore. L'affiche française s'appelle `<identifiant Wikidata>.jpg` et l'anglaise, si elle est différente, est dans `en`.

```powershell
.\installer\get-posters.ps1 -ConfigFile <dossier de données>\config.json
```

- La clé TMDB vient du fichier de réglages indiqué, ou de la variable `TMDB_KEY`. Elle n'est jamais affichée.
- Le script reprend où il s'est arrêté et remplace les images de plus de 150 jours. Il faut le relancer avant une version.
- Sans ces images, Cinelo se compile et montre le titre de chaque film. Les scripts de publication, eux, refusent de continuer (`get-posters.ps1 -Check`).

### Schéma

Le schéma est versionné avec `PRAGMA user_version`. Chaque évolution est un script `src/Cinelo.Core/Data/Migrations/NNNN_name.sql`, appliqué au démarrage dans une transaction, après une copie de la base dans `backups\`.

### Fusion entre deux appareils

L'application PC et la version mobile s'en servent depuis "Profils > Relier un appareil", et le mobile aussi dès le premier lancement ("J'ai déjà Cinelo sur un autre appareil"). Tant qu'aucun appareil n'est relié, rien n'est envoyé.

- `SyncService` relie les appareils, puis `SyncRunner` envoie et reçoit en arrière-plan. Si le serveur a perdu ses données, les appareils les recréent (`RepairAsync`).
- `sync_state` garde le groupe, sa clé et la position de lecture. `sync_outbox` liste ce qui reste à envoyer : des déclencheurs SQL la remplissent dès qu'un appareil est relié. `sync_deferred` garde ce qui est arrivé trop tôt, par exemple un duel avant son film.
- Avant de relier un appareil, Cinelo copie la base dans `backups\cinelo-avant-liaison-….db`.
- `DeviceLinkViewModel` porte l'écran de liaison, dans `Cinelo.Core` pour servir aussi au mobile.
- L'adresse du serveur vient de la propriété MSBuild `CineloSyncServer`, à mettre dans `Local.props`, ou du réglage `Cinelo:SyncServer` de `config.json`. Sans adresse, "Relier un appareil" n'apparaît pas. Pour TestFlight, elle vient du secret `CINELO_SYNC_SERVER` de l'environnement `testflight`.
- La liste des films du dossier d'un PC est partagée (`movies.in_library`) : titre, année et numéro TMDB, jamais le nom des fichiers. Un appareil qui a son propre dossier garde sa liste à l'écran ; les autres prennent celle reçue.
- Sur mobile, `MobileSync` synchronise pendant que Cinelo est ouvert, envoie les derniers changements quand on le quitte et reprend au retour. `QrScannerView` lit le QR code, avec `AVFoundation` sur iPhone et ZXing sur Android.
- `SyncStore.ReadAllAsync` lit les données à partager (films cités, profils, duels, films écartés) et `MergeAsync` y ajoute celles d'un autre appareil. Les noms de fichiers et les dossiers n'en font jamais partie.
- Chaque ligne a un `sync_id`. Un film déjà connu sous un autre identifiant est reconnu par son numéro de catalogue, son numéro TMDB, ou son titre et son année, puis noté dans `movie_aliases`.
- `duels.position` donne l'ordre des duels : la date en millisecondes, toujours plus grande que celle du duel précédent, même si l'horloge recule.
- Vote annulé : `cancelled_duels`. Profil supprimé : `deleted_profiles`. Remise à zéro : `profiles.reset_position`, qui efface les duels de position inférieure ou égale.
- `DuelReplay` reprend les duels dans l'ordre. Tant que les scores de départ sont ceux enregistrés, le duel garde ses scores ; sinon ils sont recalculés, et les scores d'origine restent dans les colonnes `recorded_*`. Tous les appareils arrivent ainsi au même classement, quel que soit l'ordre de réception.
- Nom et source d'un profil, film écarté : la modification la plus récente gagne.
- Les versions d'avant la 14 de la base attendent encore un type de profil (`kind`) : Cinelo envoie toujours `general`. Un profil reçu avec le type `child` devient normal, et Cinelo le renvoie ainsi aux autres appareils. Le choix "pour les enfants" d'un film (`forChildren`) est ignoré.

### Serveur de synchronisation

`Cinelo.Server` garde et distribue les changements d'un groupe d'appareils. Chaque changement est chiffré sur l'appareil (`SyncCrypto`, AES-GCM) avec une clé que le serveur ne reçoit jamais. Il voit seulement des identifiants au hasard, la taille et l'heure des paquets, et l'adresse IP des appareils.

- Relier un appareil : un code de 8 caractères, valable 15 minutes et une seule fois, effacé du serveur au plus une minute après. La clé du groupe passe chiffrée entre les deux appareils (`InviteExchange`).
- Attendre un changement : une requête `GET …/changes?wait=25` reste ouverte jusqu'à ce qu'il arrive.
- Limites par défaut (`ServerOptions`) : 300 requêtes et 20 essais de code par minute, 20 nouveaux groupes par heure et par adresse IP, 32 Mo par groupe. Une connexion IPv6 est comptée par bloc /64.
- Derrière Cloudflare, l'adresse de l'appareil vient de `CF-Connecting-IP`, lu seulement si la connexion arrive des plages d'adresses de Cloudflare (`ClientAddress`).

Essai en local, à l'adresse http://localhost:5081 :

```
dotnet run --project src/Cinelo.Server --urls http://localhost:5081
```

Pour un NAS ou un autre serveur : `dotnet publish src/Cinelo.Server -c Release -o <dossier>/app`, copier `docker-compose.yml` à côté de `app`, créer un dossier `data` vide, puis lancer le conteneur. Il n'écoute que sur `127.0.0.1:5081` : un proxy inverse doit ajouter le HTTPS, transmettre l'en-tête `X-Forwarded-For` et accepter des requêtes ouvertes 30 secondes.
