# Comment marche Cinelo

[Retour à la présentation](../README.fr.md) · [English version](how-it-works.md)

## Duels

Un clic sur une affiche désigne le film préféré ; au survol, l'autre affiche s'estompe. Au clavier, les flèches ← → mettent un film en avant de la même façon, Entrée valide ce choix et Échap l'annule. Avec l'option "Choix rapide" des Paramètres, les flèches choisissent tout de suite, sans Entrée. Au centre, sous "VS", "Passer" (flèche ↓) passe le duel sans toucher au classement.

Par défaut, l'interface est animée. Le film mis en avant grandit légèrement avec un halo doré qui respire, l'autre recule. Au choix, le gagnant explose en lumière (flash, gerbe d'étincelles, reflet sur l'affiche) et, dans le coin de chaque affiche, une flèche verte s'envole ou une flèche rouge chute avec le nombre de places gagnées ou perdues. Le perdant bascule et s'efface, puis le duel suivant entre en scène et le "VS" rebondit. Dans la bande "Dernier duel", les rangs et l'Elo défilent jusqu'à leur nouvelle valeur, et les places gagnées ou perdues s'illuminent en vert ou en rouge. Un duel est important quand les deux films sont dans le même haut de classement : top 10, 20, 50 ou 100. Pour que cela reste rare, un palier ne compte que s'il représente au plus un quart des films classés du profil : top 10 à partir de 40 films classés, top 20 à partir de 80, top 50 à partir de 200, top 100 à partir de 400. Le duel s'ouvre alors comme une avant-première : l'écran s'assombrit, des projecteurs fouillent la salle et se rejoignent sur un grand titre doré "Choc du top 100", avec le rang des deux films en dessous ("5e contre 88e"). Le titre file ensuite se ranger dans le bandeau au-dessus du "VS" et une aura dorée s'allume derrière le "VS". Les projecteurs se posent alors sur les deux affiches et y restent jusqu'au vote : la lumière du perdant s'éteint, celle du gagnant s'intensifie. Plus le niveau est haut, plus la scène est riche et longue : bandes noires de cinéma et quelques flashs de photographes à partir du top 50, deux projecteurs de plus à partir du top 20, et le "Duel au sommet" pour le top 10. Choisir un film pendant la scène l'interrompt. Le bandeau reste affiché pendant tout le duel, même sans animation. Pour revenir à une interface sans animation, décoche "Animations" dans la section Ambiance des Paramètres.

Les sons accompagnent le choix d'un film, "Passer", "Écarter", "Annuler" et l'ouverture des duels importants, avec une musique de bande-annonce propre à chaque niveau (motif de piano qui monte, orchestre sur le titre, tension en attendant le vote, résolution au choix). Ils sont activés par défaut et se coupent pendant les duels avec le bouton haut-parleur ou la touche M, ou avec la case "Sons" de la même section, indépendamment des animations. Aucun fichier audio n'est embarqué : `src/Cinelo.Core/Sounds` les calcule au démarrage et [NAudio](https://github.com/naudio/NAudio) les joue.

Tant qu'un profil n'a aucun duel, la question "Lequel préfères-tu ?" et une ligne d'explication occupent la place de la bande "Dernier duel".

Après chaque choix, une bande discrète "Dernier duel" rappelle sous les affiches le nouveau rang du gagnant et du perdant (combien de places ils ont gagnées ou perdues, ou une étiquette "Nouveau" pour un film qui entre au classement) leur Elo avec sa variation, et leur bilan de victoires et de défaites. Son bouton "Annuler" (Ctrl+Z) défait ce duel et le réaffiche. Pendant le duel, rien n'est affiché par défaut pour ne pas influencer le choix ; l'option "Afficher le rang et les stats des films pendant les duels" des Paramètres ajoute à la fiche de chaque film les mêmes tuiles Rang, Elo et Bilan, et s'applique dès l'enregistrement, au duel en cours. Avec cette option, le film qui a le plus de chances de gagner le duel d'après l'Elo des deux films porte en haut de son affiche un badge doré "Favori" avec ce pourcentage, même si le duel est serré, et sa fiche passe en or (rien n'est estimé tant qu'aucun des deux films n'a joué, ni à 50 % contre 50 %). Un film qui a joué sans jamais perdre est cerclé d'un liseré bleu glacier lumineux, avec un onglet "Invaincu" et son nombre de victoires au-dessus de l'affiche ; sa tuile "Bilan" devient "Invaincu" en bleu. Le rang des trois premiers prend la couleur de leur médaille.

Sous chaque fiche, "Écarter ce film" retire un film pas vu ou sans intérêt : il ne sort plus en duel et quitte le classement, sans que ses duels passés soient effacés. L'autre film reste à sa place et reçoit un nouvel adversaire, qu'on peut écarter à son tour. Le bouton "Annuler" de la bande du bas défait aussi un écartement. Un film écarté se réintègre depuis le classement.

## Profils

Chaque profil a ses propres duels, son classement Elo, sa barre de progression et ses films écartés : les films et leurs affiches sont communs, le reste ne se mélange pas. Le bouton du profil, en haut à droite à côté de "Classement", affiche l'avatar et le nom du profil en cours et ouvre la liste des profils ; Cinelo rouvre le dernier utilisé. "Gérer les profils..." ajoute, renomme ou supprime un profil (la suppression efface ses duels, après confirmation), remet son classement à zéro (duels, scores et rangs effacés après un avertissement et une copie dans `backups` ; les films écartés le restent) et le passe en profil enfant avec la case "Enfant". Chaque ligne affiche le nombre de duels du profil. Renommer un profil garde son classement : pour une autre personne, il faut "Ajouter un profil". Passer en profil enfant un profil qui a déjà des duels demande une confirmation.

Un profil enfant ne propose, en duel comme dans son classement, que les films dont les genres TMDb contiennent "Animation" ou "Familial". Dans le classement d'un autre profil, le menu d'un film (clic droit ou ⋯) propose "Proposer aux profils enfants" ou "Ne pas proposer aux profils enfants" pour corriger un genre trompeur ; le film affiche alors "pour les enfants" dans sa ligne. En base, movies.for_children vaut 1 ou 0 pour ces corrections et reste vide quand le genre décide.

Un profil passe d'un appareil à l'autre par un fichier `.cinelo` (du JSON) : tous ses duels, ses scores Elo et ses films écartés, sans aucune affiche ni nom de fichier vidéo. À l'import, chaque film est reconnu par son identifiant Wikidata, puis son numéro TMDb, puis son titre et son année. Sur le téléphone, un profil "Mon dossier" ou "Les deux" apporte tous les films présents du dossier : ceux que Cinelo connaît ont leur affiche dessinée, déjà dans l'application, les autres montrent seulement leur titre. Le dossier du téléphone suit le dernier fichier importé. Sur PC, le dossier de films reste celui des Paramètres : un film inconnu y est gardé en réserve, invisible : ses duels repartent avec le profil à l'export suivant, et il réapparaît si son fichier arrive dans le dossier. Importer un profil du même nom remplace ses duels et son classement, après confirmation et une copie de l'ancien dans `backups`. Deux appareils ne se fusionnent donc pas : le dernier fichier importé gagne.

## Films proposés

Chaque profil choisit d'où viennent ses films : "Mon dossier", "Films connus" ou "Les deux" (`profiles.source` : `library`, `catalog` ou `both`). Une nouvelle installation démarre sur "Films connus" ; un profil créé avant la 3.0.0 reste sur "Mon dossier". Changer ce choix n'efface aucun duel : les films masqués reviennent avec leur classement si on le remet.

La liste des films connus est embarquée : `src/Cinelo.Core/Catalog/catalog.json`, 302 films dont 101 pour la France, chacun avec son identifiant Wikidata et son numéro TMDb. Elle n'entre dans la base que si au moins un profil l'utilise. Un film du dossier est reconnu par son numéro TMDb, sinon par son titre français ou anglais et son année : il garde alors sa fiche, son affiche et ses duels. Pour les films sans fichier, les profils enfants suivent les thèmes de la liste ; le menu du classement permet toujours de corriger au cas par cas.

## Affiches

Les affiches officielles ne peuvent pas être distribuées avec l'application. Les films connus ont donc une affiche propre à Cinelo : une image `src/Cinelo/Assets/Posters/<identifiant Wikidata>.jpg` (600 x 900) si elle existe, sinon une affiche provisoire tracée par `CatalogArtworkRenderer`. Avec une clé TMDb et l'option "Affiches officielles pour les films connus", l'affiche officielle est téléchargée et prend sa place ; celle de Cinelo revient si elle manque ou si l'option est décochée. C'est pareil sur PC et sur téléphone, où la clé se colle dans les paramètres. Un film du dossier qui n'est pas dans la liste garde toujours son affiche officielle ou locale.

## Langue

Cinelo existe en français et en anglais. Au premier lancement, il prend la langue de Windows, ou l'anglais pour toute autre langue ; une installation qui a déjà des données reste en français. Le choix "Langue" des Paramètres vaut pour tous les profils et s'applique au démarrage suivant.

En anglais, les films connus portent leur titre anglais, à l'écran et sur leur affiche. Les films français gardent leur titre, sauf s'ils sont connus sous un titre anglais. Avec une clé TMDb, les infos et les affiches officielles sont téléchargées de nouveau après un changement de langue, sans toucher aux duels ni aux classements.

## Classement Elo

Chaque film part de 1500 points. Après un duel, chaque film gagne ou perd `K × (résultat − résultat attendu)`, où le résultat attendu vaut `1 / (1 + 10^((Elo adverse − Elo) / 400))`. Le facteur K dépend du nombre de duels déjà joués par le film :

| Duels joués | K |
|---|---|
| moins de 10 | 40 |
| de 10 à 29 | 20 |
| 30 et plus | 10 |

## Choix des paires

- Un film n'affronte jamais lui-même, et seuls les films disponibles pour le profil (fichier présent dans le dossier, ou film de la liste) et non écartés sont proposés.
- Les films vus dans les derniers duels (jusqu'à 10) sont mis de côté.
- Tant qu'il reste des films sans aucun duel, le premier film est tiré parmi eux : chaque duel fait entrer au moins un nouveau film au classement. Son adversaire, lui, peut être déjà classé.
- Parmi les films possibles, le premier est tiré au hasard, avec plus de chances pour ceux qui ont eu peu de duels, trois fois plus pour ceux qui en ont moins de 10, et moins de chances pour ceux souvent passés.
- Son adversaire est tiré parmi les films qu'il n'a pas encore affrontés, de préférence avec un Elo proche (écart large tant que le film a moins de 10 duels, plus serré ensuite).
- Chaque film peut apparaître à gauche comme à droite.

## Classement

Le bouton "Classement" (Ctrl+L) liste les films triés par Elo, avec leur nombre de duels et leur taux de victoire. Deux films à égalité d'Elo partagent le même rang. Les trois premiers portent une médaille d'or, d'argent et de bronze sur une ligne teintée de leur couleur, à condition d'avoir gagné au moins un duel. Dans l'onglet "Classés", sans recherche, des intertitres "Top 10", "Top 20", "Top 50" et "Au-delà du top 50" découpent la liste ; les rangs 4 à 10 sont cerclés, ceux jusqu'au 50e sont en blanc et les suivants en gris. Un film qui n'a jamais perdu a sa vignette cerclée de bleu glacier et un onglet "Invaincu" avec son nombre de victoires à côté de son titre. Trois onglets séparent les films classés, les films sans duel et les films écartés, chacun avec son nombre de films. En haut à gauche de l'écran du duel, une barre à trois niveaux de doré suit la progression des films retenus (non écartés), calée sur les paliers du facteur K : classés (au moins 1 duel), stables (10 duels) et fiables (30 duels). Le nombre de films écartés est rappelé en dessous. La recherche porte sur le titre (français et anglais), le titre original et le réalisateur.

Un clic droit sur un film, ou le bouton ⋯ en bout de ligne, l'écarte ou le réintègre. Les films écartés n'ont pas de rang ; l'onglet "Écartés" les liste avec un bouton "Réintégrer". En base, `profile_movies.exclusion_reason` vaut `not_seen` pour un film écarté (`not_interested` reste accepté pour ceux écartés en 1.1 et 1.2) et est vide sinon.

## Une seule fenêtre

Cinelo ne s'ouvre qu'une fois sur les mêmes données : le relancer ramène la fenêtre déjà ouverte au premier plan.

## Mises à jour

Au lancement, Cinelo demande à GitHub quelle est la dernière version publiée. S'il y en a une plus récente, un message s'affiche en bas de la fenêtre. "Mettre à jour" la télécharge pendant que les duels continuent, puis "Redémarrer" l'installe et relance Cinelo. "Nouveautés" ouvre la page de la version et "Plus tard" cache le message jusqu'au prochain lancement. Les duels, les réglages et les affiches ne sont pas touchés.

La demande n'envoie rien sur les films ni les profils. Elle se coupe dans les Paramètres, avec la case "Prévenir quand une nouvelle version existe". Sans internet, rien ne s'affiche.

## À propos

Le bouton ⓘ (ou F1) ouvre la fenêtre À propos : version, logo MooltyMedia, auteur, résumé de la bibliothèque, dossier des données, lien vers le dépôt GitHub et mention de TMDb.
