# Historique des versions

Les versions marquées "sans release" ont seulement été installées en local : leurs nouveautés sont reprises dans la release suivante. Seule la dernière release reste téléchargeable sur GitHub, les précédentes sont supprimées.

## 4.3.0 - en préparation

- Profils : "Relier un appareil" garde les mêmes profils, duels et classements sur plusieurs appareils. Un code à scanner ou à taper suffit, puis tout se met à jour tout seul, même après avoir joué sans réseau. Tout est chiffré avant de partir, et rien n'est envoyé tant qu'aucun appareil n'est relié.
- La liste des films du dossier suit aussi sur un téléphone relié : leur titre et leur année, jamais les fichiers.
- Si l'appareil relié a déjà des duels, Cinelo demande à quel profil les ajouter, ou les garde à part.
- L'export et l'import d'un profil par fichier disparaissent : "Relier un appareil" les remplace.
- Version du Microsoft Store : Cinelo garde tout seul une copie des profils et des duels dans le dossier `Cinelo` des Documents, que la désinstallation n'efface pas. Après une réinstallation, il propose de la reprendre.
- Profils : un bouton remet le classement d'un profil à zéro. Cinelo prévient d'abord de ce qui va être effacé, et les films écartés le restent. Pendant 30 jours, "Annuler la remise à zéro" fait revenir les duels, sans perdre ceux joués depuis.
- Les films connus ont maintenant leur vraie affiche, fournie par TMDB et déjà dans Cinelo : ni clé ni internet. Elle suit la langue. L'option "Affiches officielles pour les films connus" disparaît.
- La clé TMDB ne sert plus qu'aux films de ton dossier.
- Un film que TMDB classe "pour adultes" garde son titre, sans affiche de TMDB, sur le PC comme sur le téléphone.
- À propos : le logo de TMDB, d'où viennent les affiches.
- Paramètres : un lien ouvre la page de TMDB où créer sa clé gratuite.
- Si TMDB ne répond pas, Cinelo arrête de le solliciter après 5 échecs de suite et reprend au lancement suivant.

## 4.2.1 - 2026-12-26

- La version portable sans .NET s'appelle maintenant `Cinelo-X.Y.Z-portable-no-dotnet.zip`, en anglais comme les autres fichiers. Si tu utilises cette version, télécharge la 4.2.1 à la main une fois : les mises à jour depuis Cinelo reprennent ensuite.

## 4.2.0 - 2026-12-25

- Profils : chaque profil s'exporte dans un fichier `.cinelo`, avec ses films, ses duels et son classement, pour l'emporter sur un téléphone ou un autre PC.
- Profils : "Importer un profil" reprend un de ces fichiers. Si le profil existe déjà, Cinelo demande avant de le remplacer et garde une copie de l'ancien dans le dossier `backups`.

## 4.1.2 - 2026-12-24

- Paramètres : la clé TMDb est masquée, avec un bouton "Afficher".
- Paramètres : un dossier de films introuvable, par exemple sur un NAS éteint, est mieux expliqué.
- Paramètres : l'explication de la clé TMDb est juste sous son champ, et le chemin du fichier de réglages n'est plus affiché.

## 4.1.1 - 2026-12-24

- Cinelo ne s'ouvre plus deux fois sur les mêmes données, ce qui pouvait fausser un score ou annuler le mauvais duel. Le relancer ramène la fenêtre déjà ouverte au premier plan.

## 4.1.0 - 2026-12-24

- Cinelo prévient quand une nouvelle version existe. "Mettre à jour" la télécharge pendant que tu continues tes duels, puis "Redémarrer" l'installe. Rien ne se fait sans ces clics, et tes duels, tes réglages et tes affiches ne bougent pas.
- La mise à jour fonctionne pour la version installée comme pour les deux versions portables.
- Le message se coupe dans les Paramètres, rubrique "Mises à jour".

## 4.0.0 - 2026-12-23

- Cinelo existe aussi en anglais : textes, setup, titres des films connus et leurs affiches, jusqu'aux petits textes des dessins.
- Au premier lancement, Cinelo prend la langue de Windows. Une installation existante reste en français. Le choix "Langue" se trouve dans les Paramètres.
- Avec une clé TMDb, les infos et les affiches officielles suivent la langue choisie. Changer de langue ne touche ni aux duels ni aux classements.
- La recherche du classement trouve un film par son titre français ou anglais, et un film du dossier est reconnu sous les deux.
- La page GitHub est en anglais, avec sa version française à côté.

## 3.7.0 - 2026-12-23

- Cinelo s'installe avec un setup : .NET est inclus, un raccourci est créé, et la désinstallation garde tes duels. L'installation se fait pour toi seulement, sans droits d'administrateur, ou pour tous les utilisateurs du PC.
- La version portable existe maintenant avec .NET inclus, sans rien à installer à part. La version légère, sans .NET, reste disponible.

## 3.6.0 - 2026-12-23

- Avec une clé TMDb, Cinelo met à jour les infos et les affiches officielles vieilles de plus de 5 mois, comme TMDb le demande (6 mois au maximum). Cela se fait au lancement, une fois le duel affiché, sans toucher aux duels ni aux classements.

## 3.5.0 - 2026-12-23 (sans release)

- Les profils sont plus simples : une case "Enfant" remplace la liste des types.
- Le type "Cinéma d'auteur" est retiré. Un profil qui l'utilisait propose maintenant tous les films et garde ses duels et son classement.

## 3.4.1 - 2026-12-23

- Premier lancement : la question "Lequel préfères-tu ?" et un mode d'emploi d'une ligne s'affichent sous les affiches jusqu'au premier choix.
- Petits écrans : la fenêtre s'ouvre à la taille de l'écran quand il est trop petit pour elle. Les affiches y prennent plus de place, le logo ne passe plus sous les boutons et les fenêtres trop hautes défilent. Ailleurs, l'affichage ne change pas.
- Cinelo lancé depuis le zip sans le décompresser, ou depuis un dossier protégé, explique maintenant quoi faire.
- Un film qui n'a encore gagné aucun duel ne reçoit plus de médaille.

## 3.4.0 - 2026-12-23

- 10 affiches dessinées dans les premiers temps sont refaites, avec plus de décor et d'humour : La Guerre des étoiles, Jurassic Park, Avengers, Terminator, Kung Fu Panda, Le Cinquième Élément, Avatar, Fight Club, WALL-E et The Artist.

## 3.3.0 - 2026-12-23

- 196 nouvelles affiches dessinées pour les films connus : Alice au pays des merveilles, Astérix et Cléopâtre, Les Aristochats, La Belle et le Clochard, Charlie et la Chocolaterie, Jumanji, Harry Potter et la Chambre des secrets, L'Étrange Noël de monsieur Jack, L'Empire contre-attaque, Le Seigneur des anneaux : Le Retour du roi, Indiana Jones et la Dernière Croisade, Pretty Woman, Sixième Sens, Grease, Le Corniaud, L'Aile ou la Cuisse, La Chèvre, Taxi, Oscar, Princesse Mononoké, Harry Potter et le Prisonnier d'Azkaban, Le Seigneur des anneaux : Les Deux Tours, Le Retour du Jedi, Retour vers le futur 2, Indiana Jones et le Temple maudit, Iron Man, Les Gardiens de la Galaxie, The Mask, Madame Doubtfire, Mission impossible, Dirty Dancing, Paddington, Chérie, j'ai rétréci les gosses, Les Douze Travaux d'Astérix, La Soupe aux choux, La Folie des grandeurs, Les Bronzés, Un jour sans fin, Gremlins, La Cité de la peur, Batman Begins, Barbie, La Mélodie du bonheur, Les Sept Samouraïs, Certains l'aiment chaud, Le Dictateur, Harry Potter et la Coupe de feu, Harry Potter et les Reliques de la Mort, partie 2, Le Monde de Narnia : Le Lion, la Sorcière blanche et l'Armoire magique, Arthur et les Minimoys, Star Wars, épisode I : La Menace fantôme, Astérix et Obélix contre César, Mamma Mia !, Sister Act, La Momie, Karaté Kid, Top Gun : Maverick, Seul sur Mars, Peau d'âne, Arrête-moi si tu peux, La Famille Bélier, Les Demoiselles de Rochefort, Le Roi et l'Oiseau, La Guerre des boutons, Coup de foudre à Notting Hill, La vie est belle (1946), La vie est belle (1997), Mon oncle, L'Ours, Le Magnifique, Jour de fête, Monty Python : Sacré Graal !, Le Diable s'habille en Prada, Y a-t-il un pilote dans l'avion ?, Rain Man, La Planète des singes, Le Voyage dans la Lune, Qu'est-ce qu'on a fait au Bon Dieu ?, Les Tuche, Le Journal de Bridget Jones, Casino Royale, Skyfall, James Bond 007 contre Dr No, Terminator 2 : Le Jugement dernier, Troie, Ben-Hur, Le Comte de Monte-Cristo, L'Homme de Rio, Trois Hommes et un couffin, Lawrence d'Arabie, Sueurs froides, La Mort aux trousses, Fenêtre sur cour, Il était une fois dans l'Ouest, West Side Story, La Belle et la Bête (1946), La Gloire de mon père, Jean de Florette, Manon des sources, Brice de Nice, Avengers: Endgame, Deadpool, Ghost, Hunger Games, Metropolis, Citizen Kane, Oppenheimer, Very Bad Trip, Twilight, chapitre I : Fascination, LOL, Les Quatre Cents Coups, Le Pont de la rivière Kwaï, Un homme et une femme, Le Sens de la fête, Un p'tit truc en plus, La Môme, Slumdog Millionaire, Braveheart, Papy fait de la résistance, La Vie est un long fleuve tranquille, À bout de souffle, Apocalypse Now, Armageddon, Au revoir là-haut, Au revoir les enfants, Babysitting, Black Swan, Django Unchained, Douze Hommes en colère, Germinal, Jules et Jim, La Grande Illusion, La Ligne verte, La Piscine, La Règle du jeu, La Traversée de Paris, La Vérité si je mens !, Le Loup de Wall Street, Le Mépris, Le Pianiste, Anatomie d'une chute, Bac Nord, Get Out, Inglourious Basterds, Joker, Kill Bill : Volume 1, La Mouche, L'Armée des ombres, Le Cercle rouge, Le Pacte des loups, Le Prénom, Le Professionnel, Le Salaire de la peur, Le Samouraï, Le Vieux Fusil, Les Affranchis, Les Enfants du paradis, Les Ripoux, Mad Max: Fury Road, Persepolis, Full Metal Jacket, Les Diaboliques, Les Misérables, Les Rivières pourpres, Les Valseuses, Misery, Nikita, Orange mécanique, Peur sur la ville, Plein Soleil, Predator, Rambo, Scarface, Shutter Island, Taken, Taxi Driver, The Revenant, Un prophète, Usual Suspects, Vol au-dessus d'un nid de coucou, Ça, Carrie au bal du diable, Conjuring : Les Dossiers Warren, Halloween, la nuit des masques, Le Cercle, Les Griffes de la nuit, L'Exorciste, Paranormal Activity, Poltergeist, Rosemary's Baby, Sans un bruit, Saw, Scream, Seven, The Thing et Vendredi 13. Les 302 films de la liste ont maintenant tous leur affiche.

## 3.2.0 - 2026-12-23 (sans release)

- 80 nouvelles affiches dessinées pour les films connus : Blanche-Neige et les Sept Nains, La Petite Sirène, Bambi, Shrek, Aladdin, La Belle et la Bête, Les Évadés, Le Silence des agneaux, Fight Club, La Liste de Schindler, Inception, WALL-E, Le Bon, la Brute et le Truand, Pirates des Caraïbes, 2001, l'Odyssée de l'espace, Là-haut, Alien, Léon, Le Cinquième Élément, The Artist, Terminator, Autant en emporte le vent, Avengers, Le Livre de la jungle, Les 101 Dalmatiens, Vaiana, Monstres et Cie, Il faut sauver le soldat Ryan, Kung Fu Panda, Le Cercle des poètes disparus, E.T., Les Dents de la mer, Mon voisin Totoro, Maman, j'ai raté l'avion !, SOS Fantômes, Les Visiteurs, Le Dîner de cons, Les Choristes, Le Grand Bleu, Bienvenue chez les Ch'tis, Psychose, Les Aventuriers de l'arche perdue, Spider-Man, Coco, Mary Poppins, Le Magicien d'Oz, Les Temps modernes, Peter Pan, Top Gun, La La Land, Dune, Dragons, L'Âge de glace, Les Aventures de Rabbi Jacob, Les Bronzés font du ski, Kirikou et la Sorcière, La Haine, Les Tontons flingueurs, Cyrano de Bergerac, Les Parapluies de Cherbourg, Vice-versa, Les Indestructibles, Robin des Bois, Moi, moche et méchant, Men in Black, Blade Runner, Rocky, Seul au monde, The Truman Show, Parasite, Piège de cristal, Les Oiseaux, Chantons sous la pluie, Les Trois Frères, OSS 117 : Le Caire, nid d'espions, La Boum, Le Gendarme de Saint-Tropez, Le Père Noël est une ordure, Le Petit Nicolas et La Marche de l'empereur. Cinelo en compte maintenant 106.
- 22 affiches déjà présentes sont redessinées avec des idées plus originales, dont Le Parrain, La Guerre des étoiles, Jurassic Park et La Grande Vadrouille.

## 3.1.0 - 2026-12-22 (sans release)

- 20 nouvelles affiches dessinées pour les films connus : Le Parrain, Le Roi lion, Avatar, Toy Story, Matrix, La Reine des neiges, Le Voyage de Chihiro, Gladiator, Retour vers le futur, Jurassic Park, Harry Potter à l'école des sorciers, La Guerre des étoiles, La Communauté de l'anneau, The Dark Knight, Pulp Fiction, Interstellar, Le Monde de Nemo, Le Fabuleux Destin d'Amélie Poulain, Intouchables et Mission Cléopâtre. Cinelo en compte maintenant 26.
- "À propos" présente MooltyMedia, avec son logo.

## 3.0.0 - 2026-12-22

- Cinelo marche dès le premier lancement, sans dossier, sans clé et sans internet : il propose 302 films connus, du monde entier et de France.
- Chaque profil choisit ses films dans "Gérer les profils..." : "Mon dossier", "Films connus" ou "Les deux". Un film présent des deux côtés n'apparaît qu'une fois.
- Les profils existants restent sur "Mon dossier" : mêmes films, mêmes affiches, mêmes duels et même classement qu'avant. La base est copiée dans `backups\` avant sa mise à jour.
- Les films connus ont une affiche propre à Cinelo : six sont dessinées, les autres ont une affiche provisoire avec leur titre.
- Avec une clé TMDb, les affiches officielles des films connus sont téléchargées. L'option "Affiches officielles pour les films connus" des Paramètres revient à celles de Cinelo sans toucher aux duels ni au classement.
- Le dossier et la clé TMDb sont maintenant facultatifs dans les Paramètres.
- Un message s'affiche quand un profil n'a aucun duel à proposer.

## 2.9.0 - 2026-12-22 (sans release)

- Duels importants bien plus rares : un palier (top 100, 50, 20 ou 10) ne compte que s'il représente au plus un quart des films classés du profil. Le top 10 commence à 40 films classés, le top 20 à 80, le top 50 à 200 et le top 100 à 400.
- Le son du gagnant est nettement plus doux et plus court. Ses notes changent à chaque duel et forment une petite mélodie de 16 pas. Quand les duels s'enchaînent, il baisse peu à peu, puis retrouve son niveau après une pause de 20 secondes.

## 2.8.1 - 2026-12-22 (sans release)

- Sons adoucis : les notes descendent dans le grave et le médium, les tic-tac et les clochettes disparaissent, les cymbales s'effacent et tout est un peu moins fort. Le choix d'un film devient un piano feutré.
- Couper ou remettre les sons avec le bouton ou la touche M ne fait plus aucun bruit.
- Projecteurs plus larges et un peu plus lumineux, entre ceux de la 2.7.0 et de la 2.8.0.

## 2.8.0 - 2026-12-22 (sans release)

- Un bouton haut-parleur, à côté de "Classement", coupe ou remet les sons pendant les duels. La touche M fait la même chose. Le choix est enregistré.
- Duels importants plus sobres : le rideau rouge et la pluie de confettis disparaissent, les projecteurs sont plus fins et moins lumineux, le titre et les bandes noires plus petits, les flashs plus rares. Les affiches restent visibles pendant toute la scène.
- Le "Choc des titans" du top 10 devient le "Duel au sommet".
- Musique des duels importants réécrite autour d'un motif de piano, avec cordes, cuivres et choeur dans une réverbération de salle de concert. Deux thèmes alternent au hasard, et le choix du gagnant résout le thème entendu.
- Le son du choix d'un film passe au piano, avec quatre variantes pour ne pas lasser.
- Paramètres : les cases "Animations" et "Sons" sont espacées et expliquées.

## 2.7.0 - 2026-12-22

- Projecteurs refaits : de vrais faisceaux doux et chauds, avec des poussières dans la lumière. Ils fouillent la salle dans le noir, se rejoignent sur le titre, puis viennent éclairer les deux affiches et y restent jusqu'au vote. Au choix, la lumière du perdant s'éteint et celle du gagnant s'intensifie.
- Musique des duels importants refaite façon bande-annonce : cordes qui tremblent, battements de coeur, roulement de timbales, puis cuivres, choeur et cymbales quand le titre apparaît. Une tension discrète continue ensuite quelques secondes en attendant le vote, et une fanfare salue le choix.
- La montée dure plus longtemps selon le niveau : moins d'une seconde pour le top 100, près de trois pour le "Choc des titans". Un choix l'interrompt toujours.

## 2.6.0 - 2026-12-22 (sans release)

- Duels importants : la scène devient une avant-première de cinéma. Les éclairs, la secousse et la collision des affiches disparaissent ; des projecteurs balaient l'écran et se croisent sur le titre doré, qu'un reflet traverse. Le top 50 ajoute les bandes noires et les flashs des photographes, le top 20 un rideau rouge qui se ferme puis s'ouvre sur le duel, et le "Choc des titans" une pluie de confettis dorés.
- Sons : carillon au choix d'un film, sons discrets pour passer, écarter et annuler, et une montée musicale calée sur la scène pour chaque niveau de duel important. Faire un choix pendant la musique l'estompe.
- Paramètres : case "Sons" à côté de "Animations", dans la section "Ambiance". Les sons sont activés par défaut.

## 2.5.0 - 2026-12-22 (sans release)

- Choc des tops : les cercles qui se déployaient laissent place à des éclairs qui jaillissent du titre et du "VS", avec un trait de lumière horizontal à l'impact. Leur nombre et leur portée augmentent avec le niveau, et le "Choc des titans" en lance une deuxième salve.
- Nouveau type de profil "Cinéma d'auteur" : films d'auteur, drames, films historiques et littéraires, documentaires, films anciens et quelques films cultes très connus, sans les films d'action, de science-fiction ou d'horreur grand public.
- Classement d'un profil "Tous les films" : le menu d'un film permet de le proposer ou non aux profils cinéma d'auteur, et la ligne indique "cinéma d'auteur".
- Fenêtre des profils : le type se choisit dans une liste (Tous les films, Enfant, Cinéma d'auteur). Un profil ajouté démarre en "Tous les films".
- Avatars : l'étoile des profils enfants est remplacée par des oreilles d'ourson ; les profils cinéma d'auteur ont un avatar bordeaux avec une initiale à l'ancienne.
- Base de données en version 5 : profiles.kind remplace is_child, et movies.for_arthouse est ajouté. La sauvegarde automatique est faite avant.

## 2.4.0 - 2026-12-21 (sans release)

- Choc des tops repensé en scène plein écran : l'écran s'assombrit, un grand titre doré s'écrase au centre dans un flash, avec ondes de choc, étincelles, secousse et le rang des deux films ("5e contre 88e"), puis file se ranger dans le bandeau pendant que les affiches se percutent. Bandes noires de cinéma à partir du top 50, rayons de lumière tournants à partir du top 20, double déflagration pour le "Choc des titans".
- Classement : les films invaincus ont leur vignette cerclée de bleu glacier et un onglet "Invaincu" avec leur nombre de victoires à côté du titre.
- Badge "Favori" calé dans le coin haut gauche de l'affiche ; il ne descend que pour laisser la place à l'onglet "Invaincu".

## 2.3.1 - 2026-12-21 (sans release)

- Choc des tops bien plus visible, surtout aux niveaux top 100 et top 50 qui passaient inaperçus après l'explosion du gagnant : bandeau qui claque plus fort, "VS" qui bondit, onde de choc dorée qui part du centre et gerbe d'étincelles plus fournie. Le top 50 ajoute un rapprochement des affiches, un flash et une seconde onde ; le top 10 en lance trois.
- Le "VS" n'est plus flou : le halo flou qui l'entourait est remplacé par une aura dorée posée derrière lui, qui respire pendant tout le duel.

## 2.3.0 - 2026-12-21 (sans release)

- Favori désigné à chaque duel : le film qui a le plus de chances porte le badge, même à 52 %. Il fallait auparavant au moins 55 %, d'où des duels sans favori.
- Le pourcentage du badge Favori est aussi gros et aussi gras que le mot "FAVORI".
- Invaincu : le bandeau vert en diagonale laisse place à un liseré bleu glacier lumineux autour de l'affiche et à un onglet "Invaincu" avec le nombre de victoires, posé au-dessus de l'affiche sans la cacher. La tuile "Bilan" de la fiche passe en bleu.
- Choc du top 100 : nouveau niveau, le plus léger, quand les deux films sont dans le top 100 (bandeau, "VS" qui gonfle et quelques étincelles).

## 2.2.0 - 2026-12-21

- Choc des tops : quand les deux films du duel sont dans le top 50, un bandeau "Choc du top 50" s'affiche au-dessus du "VS" et le "VS" s'embrase. Entre deux films du top 20, les affiches se percutent au centre avec flash, gerbe d'étincelles et secousse. Entre deux films du top 10, le "Choc des titans" redouble l'effet (double flash, double gerbe, reflet sur les affiches) sur un bandeau doré.
- Badge "Favori" net (le halo ne floute plus le texte) et centré verticalement ; le pourcentage n'apparaît plus que sur ce badge, la tuile "Chances" de la fiche est retirée.
- Invaincu : un bandeau vert en travers du coin bas gauche de l'affiche remplace le badge, qui cachait trop l'affiche. Dans la fiche, la tuile "Bilan" devient "Invaincu" en vert.

## 2.1.1 - 2026-12-21 (sans release)

- Profils : chaque profil a un avatar rond avec son initiale, doré pour un adulte, turquoise et violet avec une petite étoile pour un enfant. Le menu aligne avatars, noms et coche du profil en cours ; "Gérer les profils..." a son icône.
- Favori et invaincu bien plus visibles : un badge sur l'affiche ("Favori" doré avec un halo et le pourcentage, "Invaincu" vert avec le nombre de victoires). Les chances passent dans une quatrième tuile "Chances" de la fiche, en or pour le favori, dont la fiche prend un fond et un liseré dorés. Le bilan d'un invaincu passe en vert.
- Classement : les traits verticaux et le jaune après le podium disparaissent. Des intertitres "Top 10", "Top 20", "Top 50" et "Au-delà du top 50" découpent la liste, les rangs 4 à 10 sont cerclés, et l'Elo est en blanc (aux couleurs de la médaille pour le podium).

## 2.1.0 - 2026-12-21 (sans release)

- Menu des profils : une icône remplace la mention "(enfant)", une silhouette pour un adulte et un visage souriant pour un enfant. Le profil en cours est en or, et le bouton du profil prend la même icône.
- Avec l'option "Afficher le rang et les stats des films pendant les duels", chaque fiche donne les chances de gagner le duel d'après l'Elo. Le film qui a au moins 55 % de chances est marqué "Favori" en or, et sa fiche prend un liseré doré ; sinon le duel est "serré".
- Avec cette même option, un film qui n'a encore perdu aucun duel porte une pastille verte "Invaincu" avec son nombre de victoires.
- Classement : médailles d'or, d'argent et de bronze pour les trois premiers, sur une ligne teintée de leur couleur ; barre et rang en jaune pour le top 10, jaune pâle pour le top 20, blanc pour le top 50. Le rang affiché pendant les duels prend les mêmes couleurs.

## 2.0.1 - 2026-12-21 (sans release)

- Fenêtre Profils : chaque profil affiche son nombre de duels, pour voir lequel porte un classement.
- Passer en Enfant un profil qui a déjà des duels demande une confirmation : son classement ne montrerait plus que les films pour enfants. Le texte de la fenêtre rappelle d'utiliser "Ajouter un profil" pour un enfant.
- La confirmation de suppression d'un profil indique son nombre de duels.

## 2.0.0 - 2026-12-21 (sans release)

- Profils : chacun a ses propres duels, son classement, sa progression et ses films écartés. Le bouton du profil, en haut à droite à côté de "Classement", passe d'un profil à l'autre ; Cinelo rouvre le dernier utilisé.
- "Gérer les profils..." (dans ce même menu) ajoute, renomme ou supprime un profil, et le marque "Enfant".
- Un profil enfant ne propose que les films d'animation ou familiaux (genres TMDb). Dans le classement d'un profil adulte, clic droit ou ⋯ sur un film : "Proposer aux profils enfants" ou "Ne pas proposer aux profils enfants" corrige le genre au cas par cas.
- La fenêtre Classement affiche le nom du profil.
- Base de données en version 4 : le classement, les duels et les films écartés existants passent au profil "Moi", à renommer à sa guise. La base est sauvegardée dans `backups\` avant la mise à jour.

## 1.11.1 - 2026-12-21

- Flèches de gain et de perte de places plus lentes : elles jaillissent, flottent un instant avec le nombre de places, prennent leur élan puis s'envolent ou chutent. Le duel suivant attend la fin de leur envol.

## 1.11.0 - 2026-12-21 (sans release)

- Les badges sur les affiches sont remplacés par une flèche lumineuse dans le coin haut droit de l'affiche : un triangle vert jaillit puis s'envole vers le haut avec une traînée quand le film gagne des places, un triangle rouge chute quand il en perd, avec le nombre de places à côté.

## 1.10.0 - 2026-12-21 (sans release)

- Au moment du choix, un badge apparaît sur chaque affiche : points gagnés ou perdus (qui défilent), places gagnées ou perdues et nouveau rang. Il monte sur le gagnant et descend sur le perdant.
- Passage au duel suivant plus fluide : l'enregistrement du duel et la préparation du suivant se font en arrière-plan pendant l'animation, au lieu de l'attendre puis de bloquer l'affichage.
- Étincelles du gagnant plus légères à afficher.

## 1.9.0 - 2026-12-21 (sans release)

- Gains et pertes de places animés dans la bande "Dernier duel" : les rangs et l'Elo défilent jusqu'à leur nouvelle valeur, la flèche glisse vers le haut (vert) ou vers le bas (rouge) puis s'illumine, et l'étiquette "Nouveau" surgit avec un rebond.
- L'explosion du gagnant n'a plus d'ondes circulaires : il reste le flash, les étincelles, le reflet et la secousse.
- Le film mis en avant ne se soulève plus et grandit moins : il ne vient plus frôler les compteurs en haut à gauche.
- En haut à gauche, "films en jeu" devient "films retenus".

## 1.8.0 - 2026-12-21 (sans release)

- Le gagnant d'un duel explose en lumière : flash doré, double onde de choc, gerbe d'étincelles, reflet qui balaie l'affiche et petite secousse.
- Mettre un film en avant (survol ou flèches) est animé : il se soulève avec un halo doré qui respire, l'autre recule et s'estompe.
- Paramètres : l'option "Animations" passe dans une section Affichage, et chaque option des duels a son explication juste en dessous.

## 1.7.0 - 2026-12-21

- Animations des duels, actives par défaut : le gagnant s'illumine et grandit, le perdant bascule et s'efface, un film écarté s'envole, le duel suivant entre en scène et le "VS" rebondit.
- Option "Animations" dans les Paramètres pour les couper et revenir à un changement de duel instantané.

## 1.6.1 - 2026-12-21 (sans release)

- La progression en haut à gauche n'apparaît qu'une fois calculée : plus de pastilles et de barre vides au démarrage.
- Icône du bouton À propos centrée au pixel près.

## 1.6.0 - 2026-12-21

- Priorité aux films sans duel : tant qu'il en reste, chaque duel en propose au moins un, ce qui fait entrer un nouveau film au classement à chaque choix. Une fois tous les films classés, le choix des paires reprend son fonctionnement habituel.

## 1.5.6 - 2026-12-21

- La barre de progression en haut à gauche a trois niveaux de doré : films classés (au moins 1 duel), stables (10 duels) et fiables (30 duels), avec une légende. Elle reste utile une fois tous les films classés.

## 1.5.5 - 2026-12-21

- En haut à gauche, sous le nombre de duels, une barre dorée montre la progression du classement : films classés sur les films en jeu, et nombre de films écartés. La ligne du bas ne garde que l'aide clavier.
- Tiret dans la tuile Bilan pour un film qui n'a encore joué aucun duel.
- Icônes des boutons Classement et À propos mieux centrées.

## 1.5.4 - 2026-12-21

- Le bas de l'écran du duel détaille les films : total, classés, sans duel et écartés. Il se met à jour après chaque duel, écartement ou annulation, et à la fermeture du classement.
- La ligne d'état ne signale plus que les changements de la bibliothèque (nouveaux films, disparus, affiches en cours).
- Infobulles plus courtes sur Passer, Écarter ce film et Annuler.
- Les boutons gardent la flèche au survol ; seule l'affiche montre la main.

## 1.5.3 - 2026-12-21 (sans release)

- Étiquette verte "Nouveau" pour un film qui entre au classement, à la place de "entre au classement".
- Ligne de séparation entre le gagnant et le perdant du dernier duel.
- Seule l'affiche réagit au survol et au clic, pas la fiche du film.

## 1.5.2 - 2026-12-21 (sans release)

- Le dernier duel tient sur deux lignes alignées en colonnes, bilan V/D compris.
- Échap efface aussi la mise en avant au survol, et les flèches reprennent la main sur la souris.
- Les Paramètres s'ouvrent tout de suite : le dossier des films est vérifié en arrière-plan, sans attendre le NAS.

## 1.5.1 - 2026-12-21 (sans release)

- Annuler passe dans une bande "Dernier duel" compacte, à côté du duel qu'il défait.
- Seul Passer reste sous VS.

## 1.5.0 - 2026-12-20

- Écran du duel retravaillé : chaque film a sa fiche (titre, année, durée, réalisateur).
- Avec l'option des stats, la fiche affiche des tuiles Rang, Elo et Bilan.
- L'option des stats s'applique dès l'enregistrement des Paramètres, sur le duel en cours.
- Passer et Annuler au centre, sous VS.

## 1.4.0 - 2026-12-20

- Après chaque choix, une carte montre le nouveau rang, l'Elo et sa variation, et le bilan V/D du gagnant et du perdant.
- Option dans les Paramètres pour afficher le rang et les stats des films pendant les duels, désactivée par défaut.
- La mention provisoire disparaît du classement.

## 1.3.0 - 2026-12-20

- Au survol d'une affiche, l'autre s'estompe.
- Option Choix rapide dans les Paramètres pour choisir directement avec les flèches.
- Un seul bouton Écarter, qui garde l'autre film et lui trouve un nouvel adversaire.
- Classement en trois onglets (Classés, Sans duel, Écartés) avec un bouton ⋯ par film.
- Nouvelle fenêtre À propos (F1).

## 1.2.0 - 2026-12-20

- Au clavier, les flèches mettent un film en avant (l'autre s'estompe), Entrée valide le choix et Échap l'annule.
- Les boutons d'écartement sont placés juste sous leur film.

## 1.1.0 - 2026-12-20

- Écarter un film des duels et du classement (pas vu ou sans intérêt), avec annulation et réintégration depuis le classement.
- Colonne Victoires lisible malgré la barre de défilement.
- Cases à cocher dorées.
- Plus d'infobulle de résumé sur les affiches.
- Titres de fenêtres simplifiés.
- La base est migrée automatiquement au premier lancement, après une sauvegarde dans backups.

## 1.0.0 - 2026-12-20

- Première version : duels entre deux affiches, classement Elo à facteur K variable, choix intelligent des paires.
- Infos et affiches récupérées sur TMDb.
- Fenêtre de classement.
- Nécessite le runtime .NET 11 Desktop. Décompresser dans un dossier puis lancer Cinelo.exe ; la clé TMDb se saisit au premier lancement.
