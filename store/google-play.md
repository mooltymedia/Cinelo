# Google Play, prêt à copier

Tout ce que demande la Play Console, dans l'ordre. Règles lues sur l'aide de Google le 26 décembre 2026. Rien n'est encore créé ni envoyé.

## 1. Compte

- [Inscription](https://play.google.com/console/signup), type "Pour vous" (compte personnel), 25 $ une seule fois.
- Nom de développeur : MooltyMedia.
- Google affiche aussi le nom légal, le pays et l'adresse e-mail de développeur. L'adresse postale n'est affichée que si l'application rapporte de l'argent.
- Il faut valider l'identité, puis un [vrai téléphone Android 10 ou plus](https://support.google.com/googleplay/android-developer/answer/14316361) avec l'application Play Console.

## 2. Créer l'application

| Champ | Réponse |
|---|---|
| Nom | Cinelo |
| Langue par défaut | Français (France) |
| Application ou jeu | Application |
| Gratuite ou payante | Gratuite (une application gratuite ne peut plus devenir payante) |

## 3. Fiche principale

| Champ | Français | Anglais (États-Unis) |
|---|---|---|
| Description courte | Deux affiches, un choix : classe tes films préférés, duel après duel. | Two posters, one choice: rank your favorite films, one duel at a time. |
| Description complète | [listing-fr.md](listing-fr.md), sans la phrase sur le profil enfant | [listing-en.md](listing-en.md), sans la phrase sur le profil enfant |
| Icône | `images/google-icon.png` | la même |
| Image de présentation | `images/google-banner-fr.png` | `images/google-banner-en.png` |
| Captures de téléphone | `images/android-fr-1`, `2`, `3` et `5` | `images/android-en-1`, `2`, `3` et `5` |

Phrases à retirer : "Un profil enfant ne propose que des films pour les enfants." et "A child profile only offers films for children."

Ne pas envoyer les images `android-*-4-child.png`. Google [peut refuser](https://support.google.com/googleplay/android-developer/answer/9867159) une application qui ne vise pas les enfants si sa fiche semble s'adresser à eux.

## 4. Paramètres de la fiche

| Champ | Réponse |
|---|---|
| Catégorie | Divertissement |
| E-mail | l'adresse publique de MooltyMedia |
| Téléphone | vide |
| Site web | `https://github.com/mooltymedia/Cinelo` |

## 5. Contenu de l'application

| Question | Réponse |
|---|---|
| Règles de confidentialité | `https://cinelo.mooltymedia.com/en/privacy` |
| Annonces | Non |
| Accès à l'application | Tout est accessible sans identifiant |
| Âge visé | 13-15, 16-17, 18 et plus. Aucune tranche sous 13 ans, sinon les règles "Familles" s'appliquent |
| Peut attirer des enfants sans le vouloir | Répondre selon la question posée, sans cacher le profil "Enfant" |
| Sécurité des données | "ID utilisateur" et "Appareil ou autres ID", pour le fonctionnement de l'application, facultatifs, chiffrés pendant l'envoi, non partagés |
| Identifiant publicitaire | Non |
| Actualités, administration, finance, santé | Non |

Sécurité des données : les profils et les duels restent sur le téléphone. Les affiches des films du dossier d'un PC relié sont demandées à TMDB, et MooltyMedia ne reçoit rien de cette demande. Si on relie des appareils, le serveur garde en clair les identifiants de groupe et d'appareil, tirés au hasard. Le reste est chiffré de bout en bout et illisible pour MooltyMedia. La sauvegarde d'Android va dans son propre compte Google.

### Classification du contenu (IARC)

Catégorie : la plus proche d'une application de divertissement, pas un jeu. Le tableau vaut pour les affiches et les titres livrés. Avec un PC relié, les affiches des films de son dossier viennent d'internet : répondre "Oui" si une question porte sur du contenu en ligne qui n'est pas dans l'application.

| Thème | Réponse |
|---|---|
| Violence | Évoquée et enfantine, sans sang ni blessure |
| Peur | Non |
| Sexe, nudité | Non |
| Langage | Rares mots familiers dans des titres |
| Alcool, tabac, drogue | Alcool en image, rare |
| Jeux d'argent | Thème du casino en image, aucun jeu ni pari |
| Échanges entre utilisateurs, position, achats | Non |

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

À chaque nouvel envoi, augmenter `ApplicationVersion` dans `Cinelo.Mobile.csproj`.

## 7. Test, puis publication

1. Test interne : quelques personnes, tout de suite.
2. Test fermé : [12 testeurs inscrits pendant 14 jours d'affilée](https://support.google.com/googleplay/android-developer/answer/14151465), chacun avec un compte Google. Quelqu'un qui part puis revient repart de zéro.
3. Demander l'accès à la production. Google pose des questions sur les testeurs, leurs retours et les corrections faites : noter les retours pendant le test.
4. Publier dans tous les pays.

### Nouveautés de la version 1.0.0

| Français | Anglais |
|---|---|
| Première version de Cinelo sur téléphone. | First version of Cinelo on phones. |

### Message aux testeurs

> Je teste Cinelo, une application Android gratuite qui classe tes films préférés par duels. Il me faut 12 personnes inscrites pendant 14 jours d'affilée. Ouvre le lien avec ton compte Google, accepte le test, installe Cinelo et joue quelques duels. Reste inscrit jusqu'au bout et dis-moi ce qui te gêne.
