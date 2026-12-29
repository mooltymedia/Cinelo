# iPhone, étape par étape

MooltyMovie est signé et envoyé à TestFlight par la tâche GitHub `.github/workflows/mobile-testflight.yml`, lancée à la main. Il faut un compte Apple Developer actif. Aucun Mac n'est nécessaire.

## Une seule fois

1. Créer la demande de certificat, dans un dossier hors du dépôt :

   ```powershell
   .\store\ios-keys.ps1 -Directory D:\Cles\iOS
   ```

2. Sur [developer.apple.com](https://developer.apple.com/account/resources), dans "Certificates, Identifiers & Profiles" :
   - **Identifiers** : une App ID explicite `com.mooltymedia.cinelo`, avec **iCloud** coché.
   - **Certificates** : un certificat **Apple Distribution**, avec le fichier `MooltyMovie.certSigningRequest`. Télécharger le `.cer`.
   - **Profiles** : un profil de distribution **App Store Connect** pour cette App ID et ce certificat. Télécharger le `.mobileprovision`.
3. Sur [App Store Connect](https://appstoreconnect.apple.com) :
   - **Apps** : une nouvelle app iOS "MooltyMovie", langue principale français, identifiant `com.mooltymedia.cinelo`, SKU `cinelo`. Noter son **Apple ID**, un nombre, dans "Informations sur l'app".
   - **Utilisateurs et accès > Intégrations** : une clé d'équipe avec le rôle **App Manager**. Télécharger le `.p8`, proposé une seule fois, sans le renommer, et noter l'**Issuer ID**.
4. Mettre les trois fichiers dans le dossier de l'étape 1, puis envoyer les clés à GitHub :

   ```powershell
   .\store\ios-keys.ps1 -Directory D:\Cles\iOS -IssuerId <Issuer ID> -AppleAppId <Apple ID>
   ```

Le script vérifie que les fichiers vont ensemble, puis les range dans l'environnement `testflight` du dépôt, en secrets chiffrés. Le certificat et le profil durent un an : ensuite, recommencer dans un dossier neuf.

## À chaque envoi

1. Lancer la tâche "MooltyMovie Mobile TestFlight" sur la branche `main`. Son numéro devient le numéro de build ; la version est celle de `Directory.Build.props`, à monter avant si le contenu a changé.
2. Attendre le mail d'Apple, puis ajouter la version à un groupe de test interne dans TestFlight.
3. L'installer avec l'application TestFlight de l'iPhone.

La publication sur l'App Store se fait ensuite à la main dans App Store Connect, avec les textes et les captures de ce dossier.

## Fiche

| Champ | Réponse |
|---|---|
| Nom | MooltyMovie, dans les deux langues, à réserver dans App Store Connect à la place de Cinelo |
| Textes | [français](listing-fr.md), [anglais](listing-en.md) |
| Catégorie | Divertissement |
| Captures | `iphone-*` 1 à 4. Les images 4 (profils) sont à refaire avec les captures de la tâche GitHub `mobile-ios.yml` |
| Âge | 13+, d'après les affiches livrées. "Fréquent" : armes. "Peu fréquent" : horreur, alcool ou tabac, thèmes suggestifs, nudité, violence animée, violence réaliste. Tout le reste à "Non" ou "Aucun" |
| Prix et pays | Gratuit, partout sauf en Chine continentale |
| Sortie | Manuelle, après la validation d'Apple |
| Confidentialité et assistance | `https://mooltymovie.mooltymedia.com/confidentialite` et `https://mooltymovie.mooltymedia.com/en/privacy` |
| Données collectées | "Identifiant de l'utilisateur" et "Identifiant de l'appareil", pour le fonctionnement de l'application, sans lien avec l'identité et sans suivi : le serveur garde en clair les identifiants de groupe et d'appareil, tirés au hasard. Le reste de la synchronisation est chiffré et illisible pour MooltyMedia. Ajouter "Contenu de jeu" (score et nombre de duels par film, lisibles par le serveur), mêmes réponses : envoyé seulement si le joueur participe au classement des joueurs |
| Droits sur le contenu | L'application contient du contenu tiers : les affiches. Apple demande d'en avoir les droits, à régler avant l'envoi |
