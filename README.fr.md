<div align="center">

[English](README.md) · **Français**

<img src="docs/images/logo.png" width="96" alt="Logo de Cinelo">

# Cinelo

### Deux films. Un seul choix. Ton vrai classement.

Tu préfères Titanic ou Gladiator ? Réponds, recommence,<br>et Cinelo construit duel après duel le classement de tes films préférés.

**[Microsoft Store](https://apps.microsoft.com/detail/9ND0HBPFRFPK)** · **[Télécharger](https://github.com/mooltymedia/Cinelo/releases/latest)** · **[Site](https://cinelo.mooltymedia.com/)** · [Comment ça marche](docs/fonctionnement.md) · [Nouveautés](CHANGELOG.md)

<br>

<img src="docs/images/duel.png" width="860" alt="Un duel au sommet entre Titanic et Gladiator">

</div>

## Pourquoi c'est bien

- 🎬 **Prêt tout de suite** : 302 films connus, du monde entier et de France. Rien à régler, pas de compte, pas besoin d'internet.
- ⚔️ **Un clic suffit** : noter un film sur 10 est difficile, choisir entre deux est un jeu.
- 🏆 **Un classement qui te ressemble** : chaque duel fait monter ou descendre les films, avec le même calcul Elo qu'aux échecs.
- 👨‍👩‍👧 **Un profil par personne** : chacun ses duels et son classement. Un profil enfant ne propose que les films d'animation et familiaux.
- 🎵 **Une ambiance de cinéma** : projecteurs, étincelles et musique. Tout se coupe si tu préfères le calme.
- 🌍 **En français et en anglais** : l'appli, les titres des films et les affiches.
- 💾 **Installé ou portable** : un setup classique, ou un simple dossier à décompresser. Tes données restent chez toi.

## Simple, duel après duel

Deux affiches, un clic, au suivant. Pas vu le film ? Écarte-le. Trop dur de choisir ? Passe. Les projecteurs, eux, ne s'allument que pour les grandes affiches, comme le "Duel au sommet" entre deux films du top 10.

<div align="center">
<img src="docs/images/duel-simple.png" width="720" alt="Le même duel, sans animation">
</div>

## Ton palmarès, en or, argent et bronze

Médailles, Elo, victoires et défaites : ton classement se consulte à tout moment, avec une recherche par titre ou réalisateur.

<div align="center">
<img src="docs/images/classement.png" width="640" alt="Le classement, avec Titanic en tête">
</div>

## Bientôt sur téléphone

Le même duel, dans ta poche : Cinelo arrive sur Android, puis sur iPhone. La version mobile est en préparation, elle n'est pas encore à télécharger.

<div align="center">
<table>
<tr>
<td align="center" valign="top"><b>Android</b><br><br>
<img src="docs/images/mobile/android-duel.png" width="175" alt="Titanic contre Gladiator sur Android">
<img src="docs/images/mobile/android-classement.png" width="175" alt="Le classement sur Android">
</td>
<td align="center" valign="top"><b>iPhone</b><br><br>
<img src="docs/images/mobile/iphone-duel.png" width="175" alt="Titanic contre Gladiator sur iPhone">
<img src="docs/images/mobile/iphone-classement.png" width="175" alt="Le classement sur iPhone">
</td>
</tr>
</table>
</div>

## Tu as déjà une collection de films ?

Indique ton dossier dans les Paramètres : Cinelo y lit tes films (bibliothèque Emby, par exemple). Chaque profil choisit ensuite "Mon dossier", "Films connus" ou "Les deux". Avec ta clé [TMDB](https://www.themoviedb.org/) gratuite, collée au même endroit, il télécharge aussi leurs affiches.

## Commencer

1. Installe Cinelo depuis le [Microsoft Store](https://apps.microsoft.com/detail/9ND0HBPFRFPK) : c'est gratuit, sans avertissement de Windows, et les mises à jour se font toutes seules.
2. Choisis ton premier film !

Il faut Windows 10 ou 11, en 64 bits.

Tu préfères te passer du Store ? La [dernière version](https://github.com/mooltymedia/Cinelo/releases/latest) existe aussi en trois fichiers :

| Fichier | Pour qui |
|---|---|
| `Cinelo-X.Y.Z-setup.exe` | La plupart des gens : installation, raccourci et désinstallation, rien d'autre à prévoir. |
| `Cinelo-X.Y.Z-portable.zip` | Sans installation : décompresse le zip (clic droit, "Extraire tout...") dans un dossier à toi, puis lance `Cinelo.exe`. |
| `Cinelo-X.Y.Z-portable-no-dotnet.zip` | La même version, plus légère, si tu as déjà le [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0). |

Les versions portables gardent tes données dans leur dossier, la version installée dans `AppData\Local\MooltyMedia\Cinelo`.

Ces fichiers ne sont pas signés : au lancement du setup ou de Cinelo, Windows peut afficher "Windows a protégé votre ordinateur". Clique sur "Informations complémentaires", puis sur "Exécuter quand même".

Cinelo démarre dans la langue de Windows, en français ou en anglais. Elle se change dans les Paramètres.

## En savoir plus

- [Comment marche Cinelo](docs/fonctionnement.md) : duels, profils, choix des films, calcul Elo et classement
- [Développer Cinelo](docs/developpement.md) : technologies, compilation, publication, données et TMDB
- [Historique des versions](CHANGELOG.md)
- [Confidentialité](https://cinelo.mooltymedia.com/confidentialite) : ce que Cinelo garde et quand il utilise internet

---

<sub>La liste des films s'appuie sur les données libres (CC0) de [Wikidata](https://www.wikidata.org/). Les titres de films appartiennent à leurs ayants droit.</sub>

<a href="https://www.themoviedb.org"><img src="docs/images/tmdb.svg" width="110" alt="TMDB"></a>

<sub>Les affiches des films viennent de TMDB et appartiennent à leurs ayants droit. Ce produit utilise TMDB et les API de TMDB, mais n'est ni soutenu, ni certifié, ni approuvé de quelque façon par TMDB.</sub>
