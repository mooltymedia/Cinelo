# Google Play, prêt à copier

Tout ce que demande la Play Console, dans l'ordre. Règles lues sur l'aide de Google le 26 décembre 2026. L'application est créée depuis le 28 décembre 2026 : fiche, images et déclarations sont enregistrées. Le test interne de la 1.0.0 (code 1) est ouvert depuis le 29 décembre 2026. Rien d'envoyé à l'examen de Google. Le prochain paquet sera la 1.1.1 (code 10101).

## 1. Compte

- [Inscription](https://play.google.com/console/signup), type "Pour vous" (compte personnel), 25 $ une seule fois.
- Nom de développeur : MooltyMedia.
- Google affiche aussi le nom légal, le pays et l'adresse e-mail de développeur. L'adresse postale n'est affichée que si l'application rapporte de l'argent.
- Il faut valider l'identité, puis un [vrai téléphone Android 10 ou plus](https://support.google.com/googleplay/android-developer/answer/14316361) avec l'application Play Console.

## 2. Créer l'application

| Champ | Réponse |
|---|---|
| Nom | MooltyMovie |
| Langue par défaut | Français (France) |
| Application ou jeu | Application |
| Gratuite ou payante | Gratuite (une application gratuite ne peut plus devenir payante) |

## 3. Fiche principale

| Champ | Français | Anglais (États-Unis) |
|---|---|---|
| Description courte | Deux affiches, un choix : classe tes films préférés, duel après duel. | Two posters, one choice: rank your favorite movies, one duel at a time. |
| Description complète | [listing-fr.md](listing-fr.md) | [listing-en.md](listing-en.md) |
| Icône | `images/google-icon.png` | la même |
| Image de présentation | `images/google-banner-fr.png` | `images/google-banner-en.png` |
| Captures de téléphone | `images/android-fr-1` à `4` | `images/android-en-1` à `4` |

## 4. Paramètres de la fiche

| Champ | Réponse |
|---|---|
| Catégorie | Divertissement |
| E-mail | l'adresse publique de MooltyMedia |
| Téléphone | vide |
| Site web | `https://mooltymovie.mooltymedia.com` |

## 5. Contenu de l'application

| Question | Réponse |
|---|---|
| Règles de confidentialité | `https://mooltymovie.mooltymedia.com/en/privacy` |
| Annonces | Non |
| Accès à l'application | "Oui", avec des instructions en anglais : relier un appareil est facultatif et sans compte, un appareil affiche un code ("Show a code"), l'autre le lit ("Scan a code") |
| Âge visé | 18 ans et plus. Google ajoute les règles des contenus familiaux dès qu'une tranche plus jeune est cochée |
| Sécurité des données | "ID utilisateur" et "Appareil ou autres ID", pour le fonctionnement de l'application, facultatifs, chiffrés pendant l'envoi, non partagés. Ajouter "Activité dans les applications" > "Autres actions" (score et nombre de duels par film), mêmes réponses. Pas de compte. Suppression : dans les Paramètres pour les scores, et la page de confidentialité |
| Identifiant publicitaire | Non |
| Actualités, administration, finance, santé | Non |

Sécurité des données : les profils et les duels restent sur le téléphone. Les affiches sont dans l'application. Si on relie des appareils, le serveur garde en clair les identifiants de groupe et d'appareil, tirés au hasard. Le reste de la synchronisation est chiffré de bout en bout et illisible pour MooltyMedia. Si le joueur participe au classement des joueurs, le serveur reçoit le score et le nombre de duels de ses films, qu'il peut lire, avec un identifiant tiré au hasard. Arrêter dans les Paramètres efface ces scores. La sauvegarde d'Android va dans son propre compte Google.

### Classification du contenu (IARC)

Envoyée le 28 décembre 2026. Catégorie : "Tous les autres types d'applications". Le tableau vaut pour les affiches et les titres livrés, toutes regardées ce jour-là. À refaire si les affiches changent : dix films, dont "Saw", ont été retirés le 29 décembre 2026.

| Thème | Réponse |
|---|---|
| Violence contre des humains | Réaliste, évoquée ou montrée rarement, de loin et de près. Sang limité, contexte de guerre. Pas d'innocent gravement blessé ou tué à l'image |
| Violence contre d'autres êtres | Fantastique, rare, de loin, sans sang ni animaux réels |
| Images dérangeantes, sang sans violence | Oui, détails modérés ("Saw" en anglais), sang rare |
| Peur | Éléments effrayants et horrifiants, rares |
| Sexe, nudité | Couple en maillot enlacé ("La Piscine") : situation suggestive, tenues légères, poitrine cachée, rares |
| Langage | Jurons légers et modérés dans des titres, rares |
| Alcool, tabac, drogue | Alcool en référence, tabac fumé à l'image, rares. Pas de drogue |
| Jeux d'argent | Thème du casino en image, peu visible, aucun jeu ni pari |
| Contenu en ligne | Non depuis la 1.1.1 : les affiches sont dans l'application. Répondu "Oui" le 28 décembre 2026, à corriger en refaisant le questionnaire |
| Échanges entre utilisateurs, position, achats | Non |

Âges obtenus : accord parental en Europe (PEGI), 17 ans en Amérique du Nord (ESRB), 16 ans en Allemagne et au Brésil, 12 ans ailleurs.

## 6. Fichier à envoyer

Google garde la clé finale (Play App Signing). La clé créée ici sert seulement à prouver que les envois viennent de MooltyMedia. Elle reste hors du dépôt, avec une copie en lieu sûr.

1. Créer la clé, une seule fois. `keytool` demande un mot de passe :

```powershell
& "C:\Program Files\Android\openjdk\jdk-21.0.13.1\bin\keytool.exe" -genkeypair -keystore D:\Cles\cinelo-upload.jks -alias cinelo -keyalg RSA -keysize 4096 -validity 10000
```

2. Fabriquer le fichier `.aab`. Le script demande le mot de passe et ne l'enregistre pas :

```powershell
.\store\build-android-bundle.ps1 -KeyStore D:\Cles\cinelo-upload.jks -OutputDirectory D:\Releases
```

À chaque nouvel envoi, monter `<Version>` dans `Directory.Build.props` : le code interne suit tout seul (1.1.0 donne 10100).

## 7. Test, puis publication

1. Test interne : quelques personnes, tout de suite.
2. Test fermé : [12 testeurs inscrits pendant 14 jours d'affilée](https://support.google.com/googleplay/android-developer/answer/14151465), chacun avec un compte Google. Quelqu'un qui part puis revient repart de zéro.
3. Demander l'accès à la production. Google pose des questions sur les testeurs, leurs retours et les corrections faites : noter les retours pendant le test.
4. Publier dans tous les pays.

### Nouveautés de la version 1.3.0

| Français | Anglais |
|---|---|
| Première version de MooltyMovie sur téléphone. | First version of MooltyMovie on phones. |

### Message aux testeurs

> Je teste MooltyMovie, une application Android gratuite qui classe tes films préférés par duels. Il me faut 12 personnes inscrites pendant 14 jours d'affilée. Ouvre le lien avec ton compte Google, accepte le test, installe MooltyMovie et joue quelques duels. Reste inscrit jusqu'au bout et dis-moi ce qui te gêne.
