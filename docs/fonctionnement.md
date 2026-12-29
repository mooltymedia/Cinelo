# Comment marche MooltyMovie

[Retour à la présentation](../README.fr.md) · [English version](how-it-works.md)

## Duels

Un clic sur une affiche désigne le film préféré ; au survol, l'autre affiche s'estompe. Au clavier, les flèches ← → mettent un film en avant de la même façon, Entrée valide ce choix et Échap l'annule. Avec l'option "Choix rapide" des Paramètres, les flèches choisissent tout de suite, sans Entrée. Au centre, sous "VS", "Passer" (flèche ↓) passe le duel sans toucher au classement.

Par défaut, l'interface est animée. Le film mis en avant grandit légèrement avec un halo doré qui respire, l'autre recule. Au choix, le gagnant explose en lumière (flash, gerbe d'étincelles, reflet sur l'affiche) et, dans le coin de chaque affiche, une flèche verte s'envole ou une flèche rouge chute avec le nombre de places gagnées ou perdues. Le perdant bascule et s'efface, puis le duel suivant entre en scène et le "VS" rebondit. Dans la bande "Dernier duel", les rangs et l'Elo défilent jusqu'à leur nouvelle valeur, et les places gagnées ou perdues s'illuminent en vert ou en rouge. Un duel est important quand les deux films sont dans le même haut de classement : top 10, 20, 50 ou 100. Pour que cela reste rare, un palier ne compte que s'il représente au plus un quart des films classés du profil : top 10 à partir de 40 films classés, top 20 à partir de 80, top 50 à partir de 200, top 100 à partir de 400. Le duel s'ouvre alors comme une avant-première : l'écran s'assombrit, des projecteurs fouillent la salle et se rejoignent sur un grand titre doré "Choc du top 100", avec le rang des deux films en dessous ("5e contre 88e"). Le titre file ensuite se ranger dans le bandeau au-dessus du "VS" et une aura dorée s'allume derrière le "VS". Les projecteurs se posent alors sur les deux affiches et y restent jusqu'au vote : la lumière du perdant s'éteint, celle du gagnant s'intensifie. Plus le niveau est haut, plus la scène est riche et longue : bandes noires de cinéma et quelques flashs de photographes à partir du top 50, deux projecteurs de plus à partir du top 20, et le "Duel au sommet" pour le top 10. Choisir un film pendant la scène l'interrompt. Le bandeau reste affiché pendant tout le duel, même sans animation. Pour revenir à une interface sans animation, décoche "Animations" dans la section Ambiance des Paramètres.

Les sons accompagnent le choix d'un film, "Passer", "Écarter", "Annuler" et l'ouverture des duels importants, avec une musique de bande-annonce propre à chaque niveau (motif de piano qui monte, orchestre sur le titre, tension en attendant le vote, résolution au choix). Ils sont activés par défaut et se coupent pendant les duels avec le bouton haut-parleur ou la touche M, ou avec la case "Sons" de la même section, indépendamment des animations. Aucun fichier audio n'est embarqué : `src/MooltyMovie.Core/Sounds` les calcule au démarrage et [NAudio](https://github.com/naudio/NAudio) les joue.

Tant qu'un profil n'a aucun duel, la question "Lequel préfères-tu ?" et une ligne d'explication occupent la place de la bande "Dernier duel".

Après chaque choix, une bande discrète "Dernier duel" rappelle sous les affiches le nouveau rang du gagnant et du perdant (combien de places ils ont gagnées ou perdues, ou une étiquette "Nouveau" pour un film qui entre au classement) leur Elo avec sa variation, et leur bilan de victoires et de défaites. Son bouton "Annuler" (Ctrl+Z) défait ce duel et le réaffiche. Pendant le duel, la fiche de chaque film affiche toujours les mêmes tuiles Rang, Elo et Bilan. Le film qui a le plus de chances de gagner le duel d'après l'Elo des deux films porte en haut de son affiche un badge doré "Favori" avec ce pourcentage, même si le duel est serré, et sa fiche passe en or (rien n'est estimé tant qu'aucun des deux films n'a joué, ni à 50 % contre 50 %). Le rang des trois premiers prend la couleur de leur médaille.

Sous chaque fiche, "Écarter ce film" retire un film pas vu ou sans intérêt : il ne sort plus en duel et quitte le classement, sans que ses duels passés soient effacés. L'autre film reste à sa place et reçoit un nouvel adversaire, qu'on peut écarter à son tour. Le bouton "Annuler" de la bande du bas défait aussi un écartement. Un film écarté se réintègre depuis le classement.

## Profils

Chaque profil a ses propres duels, son classement Elo, sa barre de progression et ses films écartés : les films et leurs affiches sont communs, le reste ne se mélange pas. Le bouton du profil, en haut à droite à côté de "Classement", affiche l'avatar et le nom du profil en cours et ouvre la liste des profils ; MooltyMovie rouvre le dernier utilisé. "Gérer les profils..." ajoute, renomme ou supprime un profil (la suppression efface ses duels, après confirmation) et remet son classement à zéro (duels, scores et rangs effacés après un avertissement ; les films écartés le restent ; pendant 30 jours, "Annuler la remise à zéro" fait revenir les duels, gardés dans la table erased_duels, et les ajoute à ceux joués depuis). Chaque ligne affiche le nombre de duels du profil. Renommer un profil garde son classement : pour une autre personne, il faut "Ajouter un profil".

Un profil passe d'un appareil à l'autre avec "Relier un appareil", dans la fenêtre des profils : les duels et les films écartés se mettent à jour des deux côtés, sans remplacer ce qui a été joué sur chacun. Aucune affiche n'est envoyée.

## Films proposés

La liste est embarquée dans l'application : `src/MooltyMovie.Core/Catalog/catalog.json`, 507 films, chacun avec son identifiant Wikidata. Chaque profil choisit ses films, quelle que soit la langue de l'application :

| Choix | Films proposés | Nombre |
|---|---|---|
| Monde entier | Films connus partout | 289 |
| Français | Les mêmes et les films français | 389 |
| Anglais | Les mêmes et plus de films britanniques et américains | 407 |

Un nouveau profil prend le choix de la langue : "Français" en français, "Anglais" en anglais, sinon "Monde entier". Changer de choix n'efface rien : un film déjà jugé reste dans le classement, mais ne revient plus en duel s'il n'est plus proposé.

Les films trop adultes (sexe, gore, ultra violence) ne sont pas proposés. Dix films ont été retirés pour cette raison : Saw, Vendredi 13, Orange mécanique, L'Exorciste, Kill Bill : Volume 1, La Mouche, The Thing, Les Griffes de la nuit, Les Valseuses et Scarface. Ils ne sont montrés ni en duel ni dans le classement, même s'ils y étaient déjà ou s'ils arrivent d'un appareil relié plus ancien ; leurs duels restent dans la base.

## Affiches

Les affiches sont dans l'application : elle n'a pas besoin d'internet pour les montrer. Elles viennent de [TMDB](https://www.themoviedb.org/), en français pour les profils "Français" quand le titre français est différent, en anglais dans les autres cas.

## Langue

MooltyMovie existe en français, en anglais, en espagnol, en portugais du Brésil, en allemand et en italien. Au premier lancement, il prend la langue de Windows, ou l'anglais pour toute autre langue ; une installation qui a déjà des données reste en français. Le choix "Langue" des Paramètres vaut pour tous les profils et s'applique au démarrage suivant.

Les titres des films suivent la langue de l'application. Changer de langue ne touche ni aux duels, ni aux classements, ni au choix des films.

## Classement Elo

Chaque film part de 1500 points. Après un duel, chaque film gagne ou perd `K × (résultat − résultat attendu)`, où le résultat attendu vaut `1 / (1 + 10^((Elo adverse − Elo) / 400))`. Le facteur K dépend du nombre de duels déjà joués par le film :

| Duels joués | K |
|---|---|
| moins de 10 | 40 |
| de 10 à 29 | 20 |
| 30 et plus | 10 |

## Choix des paires

- Un film n'affronte jamais lui-même, et seuls les films non écartés sont proposés.
- Les films vus dans les derniers duels (jusqu'à 10) sont mis de côté.
- Tant qu'il reste des films sans aucun duel, le premier film est tiré parmi eux : chaque duel fait entrer au moins un nouveau film au classement. Son adversaire, lui, peut être déjà classé.
- Parmi les films possibles, le premier est tiré au hasard, avec plus de chances pour ceux qui ont eu peu de duels, trois fois plus pour ceux qui en ont moins de 10, et moins de chances pour ceux souvent passés.
- Son adversaire est tiré parmi les films qu'il n'a pas encore affrontés, de préférence avec un Elo proche (écart large tant que le film a moins de 10 duels, plus serré ensuite).
- Chaque film peut apparaître à gauche comme à droite.

## Classement des joueurs

Chaque film peut avoir un rang parmi tous les joueurs. Il s'affiche dans une étiquette bleue "Joueurs 12e", avec un liseré bleu autour de l'affiche pendant les duels, et à côté du titre dans le classement. L'onglet "Joueurs" du classement liste tous les films qui ont un rang, avec le nombre de joueurs et ton propre rang. Le score d'un film est le même pour tout le monde, mais son rang est compté parmi les films du choix du profil ("Monde entier", "Français" ou "Anglais"). Un film jugé par moins de 20 joueurs n'a pas de rang : rien ne s'affiche.

MooltyMovie demande ton accord au premier lancement. Si tu participes, il envoie au plus une fois par jour, pour chaque profil d'au moins 30 duels, le score et le nombre de duels de ses films, sans nom ni e-mail. Le nom des profils n'est jamais envoyé. Des appareils reliés comptent pour un seul joueur. Décocher "Participer au classement des joueurs" dans les Paramètres efface ces scores du serveur, dès que l'appareil a internet. Fais-le avant de désinstaller MooltyMovie : sinon, les scores restent jusqu'à deux ans après le dernier envoi. Sans participer, tu vois quand même le classement. Sans internet, le dernier reçu reste affiché.

## Classement

Le bouton "Classement" (Ctrl+L) liste les films triés par Elo, avec leur nombre de duels et leur taux de victoire. Deux films à égalité d'Elo partagent le même rang. Les trois premiers portent une médaille d'or, d'argent et de bronze sur une ligne teintée de leur couleur, à condition d'avoir gagné au moins un duel. Dans l'onglet "Classés", sans recherche, des intertitres "Top 10", "Top 20", "Top 50" et "Au-delà du top 50" découpent la liste ; les rangs 4 à 10 sont cerclés, ceux jusqu'au 50e sont en blanc et les suivants en gris. Des onglets séparent les films classés, les films sans duel et les films écartés, chacun avec son nombre de films ; l'onglet "Joueurs" est décrit plus bas. En haut à gauche de l'écran du duel, une barre à trois niveaux de doré suit la progression des films retenus (non écartés), calée sur les paliers du facteur K : classés (au moins 1 duel), stables (10 duels) et fiables (30 duels). Le nombre de films écartés est rappelé en dessous. La recherche porte sur le titre (français et anglais), le titre original et le réalisateur.

Un clic droit sur un film, ou le bouton ⋯ en bout de ligne, l'écarte ou le réintègre. Les films écartés n'ont pas de rang ; l'onglet "Écartés" les liste avec un bouton "Réintégrer". En base, `profile_movies.exclusion_reason` vaut `not_seen` pour un film écarté (`not_interested` reste accepté pour ceux écartés en 1.1 et 1.2) et est vide sinon.

## Copie automatique

Windows efface les données de la version du Microsoft Store quand on la désinstalle. Cette version garde donc une copie des profils, des duels et du classement dans le dossier `MooltyMovie` des Documents, mise à jour toutes les 5 minutes et à la fermeture. Après une réinstallation, MooltyMovie propose de la reprendre au premier lancement. La liaison avec d'autres appareils n'y est pas : elle est à refaire. Si OneDrive sauvegarde les Documents, la copie y est aussi.

Les autres versions n'en ont pas besoin : leurs données restent en place après une désinstallation.

## Une seule fenêtre

MooltyMovie ne s'ouvre qu'une fois sur ton PC, même si tu as à la fois la version du Microsoft Store et une autre : le relancer ramène la fenêtre déjà ouverte au premier plan. Un autre utilisateur du PC peut ouvrir le sien.

## Mises à jour

Au lancement, MooltyMovie demande à GitHub quelle est la dernière version publiée. S'il y en a une plus récente, un message s'affiche en bas de la fenêtre. "Mettre à jour" la télécharge pendant que les duels continuent, puis "Redémarrer" l'installe et relance MooltyMovie. "Nouveautés" ouvre la page de la version et "Plus tard" cache le message jusqu'au prochain lancement. Les duels et les réglages ne sont pas touchés.

La demande n'envoie rien sur les films ni les profils. Elle se coupe dans les Paramètres, avec la case "Prévenir quand une nouvelle version existe". Sans internet, rien ne s'affiche.

## À propos

Le bouton ⓘ (ou F1) ouvre la fenêtre À propos : version, logo MooltyMedia, auteur, résumé des films, dossier des données, lien vers le dépôt GitHub et mention de TMDB.
