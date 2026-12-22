# ChangeLog

## [Unreleased]

### Ajouté

- Remplacement d'un album par un rip directement depuis le menu de la page Album (#630)

--

### Fixed

- make the album refresh menu skip the API retry delay (#634)
- resume pending tag writes of tracks without album (#637)

### Added

- rename and merge genres (#511)

## [2.4.1] Store – 22 décembre 2026

### Corrigé

- Un sous-dossier inaccessible ne bloque plus le nettoyage de la bibliothèque, le calcul des couleurs ni la récupération des informations en ligne ; ses titres sont conservés (#640)

--

## [2.4.0] Store – 19 décembre 2026

### Ajouté

- Plein écran repensé : nouvel en-tête et nouvelles commandes de lecture (#622)
- En veille plein écran, le halo autour de la pochette suit le niveau sonore en direct (#623, #624)

### Corrigé

- Les dialogues ouverts suivent le changement de thème de Windows (#621)
- Plein écran : la première ligne des paroles synchronisées n'apparaît qu'à son horodatage (#625)
- Fond uni derrière les listes d'albums, d'artistes, de playlists et de radios (#627)
- Listes de titres ajustées à la largeur de la fenêtre (la note n'est plus tronquée), pistes sans pays regroupées sous « Pays inconnu » et libellés des tuiles nettoyés (#628)

--

## [2.3.1] Store – 14 décembre 2026

### Ajouté

- Option de casse automatique des titres de pistes et d'albums : tel quel, phrase ou Titre (#603)
- Scrobbling des écoutes vers ListenBrainz, avec file d'attente hors ligne et lien de création de compte depuis les options (#613, #614)
- Page d'options réorganisée en sections avec navigation interne, réglages Discord, accès réseau local et badge « Nouveau » exposés (#617)
- Animation de démarrage tirée au hasard autour de la signature « Beat drop » (#619)

### Modifié

- Chargement plus rapide de la liste des titres : un seul abonnement aux mises à jour de note (#611)

### Corrigé

- Les paramètres sont enregistrés avant la fermeture de l'application, même pendant un import (#618)
- Les en-têtes artiste et genre affichent aussi les best of, lives et compilations ; une compilation n'est plus comptée deux fois dans les statistiques (#612)
- Remplacement d'album bloqué tant que le rip est en cours de capture (#610)
- Récap annuel : tuiles des albums et artistes de hauteur uniforme (#606, #607)

--

## [2.2.0] Store – 10 décembre 2026

### Ajouté

- Remplacement d'un album par un rip pris tel quel, avec suppression des pistes qui lui manquent (#594)
- Liste Qualité unique de l'onglet Santé, filtrée par les pastilles (#593)
- Pastille sur le menu Insights tant que le récap mis en avant n'a pas été consulté (#592)
- Récap annuel : liens vers les albums et les artistes, comptage de tous les ajouts à la bibliothèque (artistes, genres, playlists) et icônes (#596)

### Corrigé

- Les écoutes complètes de l'album s'affichent sur la page album et celles des pistes sur la page artiste (#595)
- Récap annuel : cartes de faits sur une grille 2x2 et découvertes tirées de l'historique d'écoute (#590)
- Remplacement d'album : retrait de toutes les parties entre crochets des titres du rip et pochette du rip cochée par défaut (#591)
- Boîte d'édition d'album : interrupteurs qui débordaient, format de sortie redondant et libellé d'édition masqués (#597)
- Import : un dossier de bibliothèque inexistant est ignoré (#598)
- Mise à jour des dépendances NuGet et correction d'une vulnérabilité de System.Text.Json (#600)

--

## [2.1.0] Store – 7 décembre 2026

### Ajouté

- Récap annuel des écoutes (#587)
- Onglet « Santé de la bibliothèque » dans les paramètres (#564)
- Recherche d'images en ligne et correction de la cohérence de la bibliothèque depuis l'onglet Santé (#568)
- Comparaison côte à côte de deux artistes avant une fusion et signalement des albums de mauvaise qualité (#572)
- Suppression d'un album de mauvaise qualité vers la corbeille (#575)
- Suggestion de la bonne orthographe d'un artiste à partir de sa biographie avant une fusion (#576)
- Remplacement d'un album par un nouveau rip depuis la vue Qualité, avec reprise de la pochette du rip et choix du fichier à vérifier par piste (#579, #580, #582)
- Création et édition simplifiées des playlists intelligentes, avec des modèles enrichis (#551, #561)
- Nouvelles règles de playlist intelligente : durée, sans perte, début de carrière, plage de jours, année ou plage de dates calendaires (#562, #586)
- Menu d'ajout de règle groupé par entité, champs triés par libellé (#584)
- Nouvelle icône du cœur des favoris (#563)

### Corrigé

- Le numéro de ligne des listes de titres n'est plus tronqué à partir de 100 (#588)
- Les compteurs de la bibliothèque sont recalculés après chaque import (#577)
- L'artiste est lu dans les tags comme lors de la construction de la bibliothèque (interprète d'abord, AC/DC, invités) (#570)
- L'onglet Santé rouvre l'onglet où l'utilisateur l'avait quitté, avec des tailles de pochette lisibles et des textes d'aide réécrits (#565, #569, #573, #581)
- Playlists intelligentes : filtre sur le nom de la piste, filtres de nom négatifs combinés en ET, filtre « entre » sur un champ en jours (#558, #559, #560)
- Éditeur de playlist intelligente aligné sur sa maquette (#555)
- Nombreux correctifs issus de l'audit de décembre 2026 (#557, #566)

--

## [2.0.6] Store – 29 novembre 2026

### Ajouté

- L'identifiant d'installation est transmis à l'API de données musicales lorsque la télémétrie est activée (#548)

### Corrigé

- Les genres les plus écoutés sont classés selon la durée écoutée, comme le pourcentage affiché (#546)
- La section des albums les plus écoutés porte désormais le bon libellé (#547)

--

## [2.0.5] Store – 1 novembre 2026

### Corrigé

- Une transition en mode Mix démarrée en retard se termine bien à sa fin prévue (#540)
- Le rescan retraite une piste dont seul le drapeau de compilation a changé (#541)
- L'arrêt d'une radio en streaming ne provoque plus d'exceptions non observées (#543)
- Le rescan relit les dates de fichiers des pistes en UTC, ce qui évite des retraitements inutiles (#539)

--

## [2.0.4] Store – 24 octobre 2026

### Ajouté

- Édition des tags d'une piste (titre, numéro de piste et de disque, compositeur, BPM) avec écriture sécurisée dans les fichiers MP3, FLAC et M4A (#519)
- Renommage d'un artiste, avec mise à jour du nom dans les tags de ses fichiers (#526)
- Fusion de deux artistes sans perte de données : pistes, albums, écoutes, historique, tags et playlists sont conservés (#527)
- Édition du nom, de l'artiste, de l'année et du genre d'un album, et fusion de deux albums (#530)
- Statut de compilation d'un album selon son origine : tag du fichier, choix manuel ou déduction depuis le dossier ; cocher ou décocher la case met à jour les fichiers (#534)

### Modifié

- Les noms d'artistes, d'albums et de genres ne sont plus distingués par la casse, et deux compilations de même nom dans deux dossiers restent deux albums (#536)

### Corrigé

- Un album n'est plus recréé au rescan quand son dossier passe de plusieurs artistes à un seul (ou l'inverse) : favori, écoutes et tags sont conservés (#529)
- Le rescan ne recrée plus le genre lu dans le fichier quand l'artiste a déjà un genre, et le nombre d'artistes par genre est juste (#533)
- La colonne Album de l'onglet Titres de la fiche artiste affiche bien l'album au lieu de l'artiste (#537)

--

## [2.0.3] Store – 14 octobre 2026

### Corrigé

- Les informations d'artiste modifiées à la main et les artistes verrouillés ne sont plus écrasés par la synchronisation en ligne (#514)
- Plus de plantage en arrivant sur les pages Artistes, Albums ou Chansons pendant le chargement de leur liste (#520)
- L'application ne se ferme plus quand une ligne de liste reçoit un élément vide : l'incident est remonté au diagnostic sans interrompre l'écoute (#521)

--

## [2.0.2] Store – 12 octobre 2026

### Ajouté

- Diagnostic des plantages enrichi : l'emplacement de la dernière erreur de référence nulle est joint au rapport (#512)

--

## [2.0.1] Store – 11 octobre 2026

### Corrigé

- Plus de plantage à l'arrivée sur la page Albums à la fin du premier démarrage (#498)

--

## [2.0.0] Store – 8 octobre 2026

### Ajouté

- Nouvel en-tête de la page En cours d'écoute (#460)
- Nouvel en-tête de la page Album (#462)
- Nouvel en-tête de la page Artiste (#463)
- Nouveaux en-têtes des pages Genre, Playlist et Titre (#464)
- Filtres actifs affichés sous forme d'étiquettes supprimables sur les pages Albums, Artistes et Titres (#465)
- Boutons de lecture dans la miniature de la barre des tâches (#471)
- « Lire ensuite » et « Ajouter à la file d'attente » dans le menu contextuel des titres (#486)
- « Précédent » revient au début du titre en cours après trois secondes de lecture (#487)
- Boutons Aléatoire et Répéter, avec un mode de répétition d'un seul titre (#488)
- Réorganisation des titres à venir par glisser-déposer et vidage de la file d'attente (#489)
- Curseur de volume dans la barre de lecture, réglable à la molette de la souris (#490)
- Boutons Paroles et Minuterie de mise en veille dans la barre de lecture (#491)

### Modifié

- Barre de lecture retravaillée : titre qui s'adapte à la largeur, fondu plus rapide et teinte aux couleurs de l'album (#493)
- La barre de lecture garde le bleu de Rok, nuancé d'un cinquième de la couleur de l'album (#494)

### Corrigé

- Les modifications d'un album sont bien répercutées et l'enregistrement des tags est plus fiable sur la page Album (#461)
- Mise en page de la vue liste des playlists, format des durées et pochette par défaut (#466)
- Plus de plantage à la sortie du premier démarrage ni sur la page En cours d'écoute (#468)
- Retrait du bouton de lecture superposé aux miniatures en vue liste des playlists, albums et artistes (#469)
- Les titres illisibles sont ignorés sans décaler la position dans la playlist (#470)
- Lien vers l'artiste masqué sur les compilations et séparateurs en trop retirés des en-têtes (#473)
- Affichage des heures pour les titres d'une heure ou plus (#485)
- Infobulles et noms accessibles sur les commandes du lecteur (#492)
- Ctrl+← et Ctrl+→ passent au titre précédent ou suivant depuis n'importe quel endroit de la fenêtre (#496)

--

## [1.18.5] Store – 3 octobre 2026

### Ajouté

- Lecture des fichiers M4A/ALAC, AAC, WMA, WAV et AIFF, de l'import à la lecture (#421)
- Lecture sans blanc entre les titres consécutifs d'un même album (#422)
- Normalisation du volume ReplayGain, par titre, par album ou automatique (#425)
- Choix du périphérique de sortie audio et mode WASAPI exclusif pour une lecture bit-perfect (#428)
- Mode Mix : enchaînement des titres façon DJ, avec un fondu qui suit la musique (#434)
- Mode Mix : échange des basses entre les deux titres pendant la transition (#440)
- Mode Mix : détection du tempo et des temps de chaque titre (#441)
- Mode Mix : transitions calées sur le temps (#442)
- Mode Mix : départ de la transition sur une fin de phrase musicale ou un creux d'énergie (#444)
- Mode Mix : le titre entrant est accéléré ou ralenti pour suivre le tempo du titre sortant, sans changer de hauteur (#448)

### Modifié

- Le mode Mix laisse la place à un fondu simple quand un titre live est en jeu (#447)
- Nouvelle sortie audio WASAPI, plus stable lors des changements de périphérique (#430)

### Corrigé

- Les options sont toutes conservées au redémarrage de l'application (#427)
- Les filtres enregistrés qui pointaient vers un genre ou un tag supprimé sont ignorés (#431)
- Corrections issues des tests sur la sortie audio, l'actualisation de la bibliothèque, les options et le fondu enchaîné (#432)
- Le titre affiché reste celui qui joue quand le titre suivant ne peut pas être ouvert pendant un fondu (#452)

--

## [1.18.4] Store – 29 septembre 2026

### Ajouté

- Premier démarrage : explication lorsque la bibliothèque reste vide à cause de formats non pris en charge, avec le détail des fichiers trouvés (#389)
- Écoute de la radio proposée depuis l'écran d'accueil, et stations populaires de votre pays suggérées lorsque la page Radios est vide (#389)
- Demande de note aux utilisateurs réguliers, avec la fenêtre de notation native du Microsoft Store (#394)

### Modifié

- Mise à jour de Windows App SDK 2.5.1, NAudio 3.1.0 et des paquets NuGet standard (#396)

### Corrigé

- Le bouton Retour ne ramène plus à l'écran d'accueil après l'import de la bibliothèque, ce qui relançait l'analyse (#391)
- Correction d'un plantage à l'ouverture du sélecteur de dossier sur l'écran d'accueil (#385)
- Rok Companion : « Surprends-moi » ne propose plus d'artistes présents uniquement sur des compilations (#383)

--

## [1.18.3] Store – 18 septembre 2026

### Ajouté

- Rok Companion : télécommande web pour piloter le lecteur depuis un navigateur du réseau local (#380)
- Animation de la note lors d'un clic depuis la barre de lecture (#375)

### Corrigé

- Correction d'un plantage au premier démarrage, pendant l'affichage progressif des albums importés (#381)

--

## [1.18.1] Store – 11 septembre 2026

### Corrigé

- Supprimer les références d'entités obsolètes avant d'insérer un événement d'écoute (#373)
- permettre d'effacer la note d'un titre depuis la barre de lecture (#374)
- Corriger un plantage au filtrage des listes Albums, Artistes et Titres lorsque le groupement est désactivé (#378)

## [1.18.0] Store – 01 septembre 2026

### Ajouté

- Nouvelle barre de progression
- Mise à jour NAudio 2.3.0 vers 3.0.1
- Mise à jour des paquets Nuget standard

### Corrigé

- Arrêter de reconfigurer les sources des listes groupées à chaque actualisation.
- Protéger les pages de détails contre les entités non chargées

--

## [1.16.0] Store – 9 juillet 2026

### Ajouté

- Édition manuelle des artistes via une boîte de dialogue dédiée.

### Corrigé

- Prise en compte des modifications enregistrées sur la page de détail d'un album.
- Ordre des titres préservé lors de la lecture d'un album unique.

--

## [1.15.0] Store – 24 juin 2026

### Ajouté

- Retrait de pistes de la file d'attente par titre, album, artiste ou genre.

### Corrigé

- File d'attente lue depuis plusieurs albums : meilleure diversité des artistes (la lecture ne ramène plus systématiquement les mêmes).
- Correctif de sécurité du moteur de base de données SQLite et mise à jour des composants tiers.

--

## [1.14.0] Store – 10 juin 2026

### Ajouté

- Enrichissement des métadonnées ID3 : colonnes étendues, import des paroles embarquées et outil de mise à jour de la bibliothèque.
- États vides cohérents sur l'ensemble des pages.
- Visuels de remplacement (pochette d'album et photo d'artiste) en thème clair et sombre, avec bascule automatique selon le thème, et crédit de la graphiste dans les réglages.
- Capture de la page courante dans les rapports de plantage, pour faciliter le diagnostic.

### Corrigé

- Icônes de navigation homogénéisées et glyphe de la page Listes de lecture corrigé.
- Position de défilement des listes (Albums, Artistes, Titres) restaurée lors du retour en arrière.

--

## [1.13.0] Store – 8 juin 2026

### Ajouté

- Panneau de statistiques d'écoute présenté en carte avec couleur dominante sur les fiches Album et Artiste, accompagné de la progression d'écoute et d'un badge anniversaire sur l'album.
- Filtre par anniversaire sur la page Albums.
- Télémétrie : nombre de pistes écoutées durant la session à la fermeture de l'application, et suivi de l'usage de « Surprends-moi » sur les pages Albums et Artistes.

### Modifié

- Premier rendu de la page Album accéléré (chargement des données secondaires différé).
- Index SQLite optimisés à partir des mesures de plans de requête.
- Passe de revue qualité, accessibilité et localisation sur l'ensemble des pages et contrôles (Albums, Artistes, Titres, Genres, Listes de lecture, Recherche, Radios, Lecteur, Réglages, Insights).

### Corrigé

- Sélection du menu restaurée lors du retour vers une page racine.
- Fuite mémoire de la page Listes de lecture corrigée (libération à la navigation).
- Fuite de la page d'écoutes corrigée (arrêt du suivi des liaisons à la navigation).
- Détection de l'audio des appels du nouveau Teams, désormais routé via WebView2.
- Affichage du contenu .lrc brut lorsque les paroles analysées sont vides.
- Lisibilité du nom d'artiste rétablie en thème clair.
- Boutons « écouter » réparés dans les listes de pistes et de lecture, avec réorganisation par glisser-déposer.
- Commande de retrait d'une playlist intelligente réparée.
- Couleur dominante et couleur d'accent fiabilisées sur les panneaux de statistiques (calcul, rafraîchissement à la navigation, requête d'artiste optimisée).

--

## [1.12.1] Store – 1 juin 2026

### Ajouté

- Rapports de plantage enrichis avec le code d'erreur (HResult) et la version réelle de Windows pour faciliter le diagnostic.

### Modifié

- Premier chargement de la page Titres optimisé.

### Corrigé

- Plantage lors de la navigation répétée vers la page Titres.
- Plantage lors du rafraîchissement des listes de lecture.

--

## [1.12.0] Store – 30 mai 2026

### Ajouté

- Lecture de webradios.

### Corrigé

- Durée des pistes corrigée dans l'overlay média de Windows (SMTC) et dans la présence Discord (elle était affichée 1000 fois trop courte).
- Un échec réseau temporaire ne laisse plus les paroles et pochettes vides pendant 24 h : seules les réponses définitives sont désormais mises en cache.
- Réaffichage des badges de paroles dans les listes de pistes.
- Fondu enchaîné (crossfade) au minutage désormais fiable.
- Saisie numérique fiabilisée dans les playlists intelligentes.
- Normalisation des noms d'artiste, d'album et de genre à l'import pour éviter les doublons dus aux tirets Unicode.

--

## [1.11.2] Store – 15 mai 2026

### Modifié

- Passe de revue qualité sur les couches Application, Infrastructure, Présentation et Shared (propagation de CancellationToken, injection de TimeProvider, désabonnements propres).
- Gestion de la fenêtre d'égaliseur extraite dans un service dédié.

### Corrigé

- Synchronisation des paroles : la dernière ligne s'affiche désormais et le retour en arrière fonctionne à nouveau.
- L'ajout d'un artiste à une playlist ajoutait par erreur l'album correspondant.
- Le filtre par date des playlists intelligentes utilise désormais l'heure UTC.
- Stabilité au démarrage et à la fermeture : flush de la télémétrie non bloquant, gestion des exceptions fatales au lancement, attente correcte du seeding initial.
- Annulations correctement filtrées dans les handlers de navigation pour éviter des crashs lors de changements de page rapides.
- Désabonnement systématique des messages au dispose (score de piste, messages transitoires, sessions de lecture).
- Correction de la source MusicBrainzID utilisée pour les artistes lors de l'import.
- Validateur « supérieur à zéro » corrigé.
- Chaînes de secours des menus contextuels converties en anglais.
- Initialisation du type de paroles déplacée hors du getter pour éviter des effets de bord.

--

## [1.11.1] Store – 11 mai 2026

### Ajouté

- Badge de paroles dans l'interface du lecteur.
- Enrichissement automatique des métadonnées depuis l'API lors de l'import.

### Corrigé

- Correction d'un crash lorsqu'une requête album ou artiste ne retourne aucune piste.
- Correction du téléchargement des photos d'artiste quand le dossier de destination n'existe pas.

--

## [1.11.0] Store – 7 mai 2026

### Ajouté

- Raccourcis clavier dans l'application avec une boîte de dialogue récapitulative accessible depuis les options.
- Intégration améliorée avec les contrôles média système Windows (SMTC).
- Paroles synchronisées en couleurs avec refonte de l'affichage en mode plein écran.
- Navigation automatique vers la bibliothèque après 100 albums importés avec notification d'import en arrière-plan.
- Validation du dossier musique avant import avec bandeau d'erreur contextuel à l'onboarding.

### Corrigé

- L'import s'arrête proprement à la fermeture de l'application (plus de crash sur les logs).
- L'état d'erreur à l'onboarding s'affiche correctement quand aucun dossier n'est configuré.
- Correction de la vérification de la bibliothèque musicale au démarrage.

--

## [1.10.3] Store – 29 avril 2026

### Ajouté

- Ajout d'une fonction d'import/export d'une playlist.

### Modifié

- La lecture d'un album conserve l'ordre des pistes de l'album.

### Corrigé

- La lecture des statistiques utilisait la mauvaise connection de base de données.
- Correction d'une erreur pouvant survenir lors l'affichage d'un album/artist/genre.

--

## [1.10.2] Store – 27 avril 2026

### Ajouté

- Extension du suivi de session et de navigation pour la télémétrie (#268).
- Mise en pause et reprise de la lecture lors d'un appel entrant (#267).

### Modifié

### Corrigé

- Mise à jour des données et des photos d'artiste depuis l'API (#270).
- L'import de la bibliothèque bloquait le thread UI (#269).

--

## [1.10.1] Store – 26 avril 2026

### Ajouté

- Amélioration du fondu enchaîné avec NAudio (#261).
- Ajout d'un identifiant de corrélation pour la télémétrie (#265).

### Modifié

- Meilleure gestion des erreurs lors de la lecture des tags audio (#255).
- Modification mineure du fichier de solution (#258).
- Ajout de la documentation d'architecture (#260).

### Corrigé

- L'URL de récupération des paroles était incorrecte (#263).

--

## [1.10.0] Store – 23 avril 2026  

### Ajouté

- Ajout d'un bouton Surprise pour lancer la lecture d'un album aléatoire dans la page des albums, artistes
- Ajout d'un bouton Surprise pour lancer la lecture d'un artiste aléatoire dans la page des artistes
- Gestion des commandes multimédia (Play, Pause, Next, Previous) via le clavier ou les périphériques externes.

### Modifié

- Modification de la structure de la solution

### Corrigé

- Remplacement de l'appel `ContinueWith` en fire-and-forget par une méthode async structurée lors de l'import (#256)
- Meilleure gestion des erreurs lors de la lecture des tags audio (#255)
- Protection contre le cas où `FindIndex` retourne -1 lors du démarrage de la lecture (#254)
- Correction du seuil de limitation : exactement `MaxMessagesBeforeThrottle` messages sont désormais autorisés avant le throttling


--


## [1.9.1] Store – 18 avril 2026  

### Ajouté

- Affichage d'un message lorsqu'il n'y a aucune piste dans une playlist intelligente.

### Corrigé

- Les titres d'une playlist intelligente sont triées par position.


--


## [1.9.0] Store – 16 avril 2026  

### Modifié

- Utilisation de la nouvelle API de télémétrie pour le suivi des événements et des erreurs. 


--


## [1.8.3] Preview – 16 avril 2026  

### Ajouté

- Ajout du minuteur de sommeil pour arrêter la lecture après un certain temps.

### Corrigé

- Correction d'un problème de lecture de certaines pistes avec le moteur NAudio.
- Correction d'un problème lorsque l'utilisateur en mets en pause la lecture pendant longtemps, la lecture ne reprenait pas correctement après la pause.

--


## [1.8.2] Preview – 13 avril 2026  

### Ajouté

- Utilisation du moteur NAudio.
- Ajout d'un equaliseur graphique avec 10 bandes.


--


## [1.8.1] Store – 06 avril 2026  

### Ajouté

- Ajout des traductions en Espagnol.
- Ajout d'un bouton vers le site officiel dans la page des options.
- Ajout d'un mécanisme de feeboack pour les utilisateurs.

### Modifié

- Correction de warnings divers
- Insights : changement du format du total d'écoutes pour les rendre plus lisibles.


--


## [1.8.0] Store – 28 mars 2026  

### Ajouté

- Ajout de la page d'insights avec des statistiques sur les artistes, albums, genres et pays les plus écoutés.

### Modifié  

- Amélioration de la page de bienvenue pour les nouveaux utilisateurs.


--


## [1.7.2] Store – 20 mars 2026  

### Corrigé

- Correction d'un problème de style sur le player en thème sombre.


--


## [1.7.1] Store – 20 mars 2026  

### Modifié

- Mise à jour des styles
- Unification des commandes API et Terminal

- 
--


## [1.7.0] Preview – 16 mars 2026  

### Ajouté

- Ajout d'une API permettant de contrôler la lecture à partir d'autres applications.
- Ajout de la possibilité de contrôler la lecture à partir de la ligne de comande.
- Ajout d'une recherche dans la page des albums, artistes et chansons.

### Modifié  

- Refonte du design system.

### Corrigé


--


## [1.6.0] StoreRelease – 09 mars 2026  

### Ajouté

- Possibilité de mettre en pause automatiquement la lecture en cas de réception d'un appel (Teams, Discord, Slack, Zoom).
- Utilisation de la couleur dominante de la pochette pour le thème d'un album dans la liste des albums, artistes et chansons.
- Import : Détection du type bestof ou live dans le nom de l'album
- Ajout de badge "Nouveau dans la liste des albums, artistes et chansons.

### Modifié  

### Corrigé

- Correction de l'erreur 'Database is locked' lors de la sauvegarde avant migration des données.


--


## [1.5.0] StoreRelease – 28 février 2026

### Ajouté

- Ajout du nombre d'élements (et durée) dans la liste des albums, artistes, et chansons (#183)
- Ajout du nombre d'éléments dans le titre des groupes dans la liste des albums, artistes et chansons (#185)
- Ajout d'un label si les filtres retournent aucune donnée (#184)

### Modifié
- Modification de la licence (#182)

### Corrigé


--


## [1.4.0] StoreRelease – 25 février 2026

### Ajouté

- Mémorisation de la position de la fenêtre et du mode compact (#172).
- Le clic sur un titre d'un album démarre la lecture de cet album à partir de la piste cliquée (#171).
- Le clic sur un titre d'une playlist démarre la lecture de cette playlist à partir de la piste cliquée (#171).

### Modifié

- Le clic sur un titre de la liste d'écoute ouvre désormais les infos de la piste au lieu de démarrer la lecture (#169).

### Corrigé

- Le choix 'Tous' dans les filtres des genres réinitialisait tous les filtres au lieu de réinitialiser uniquement le filtre sur les genres (#174).
- L'affichage d'une grille sans groupement ne fonctionnait pas correctement (#173).

 
--


## [1.3.3] – 25 février 2026

### Ajouté

- Limitation du chargement des playlists à 100 pistes mélangées (#166).
- Ajout de tests unitaires (#164).
- Ajout du template UI pour les listes (#165).
- Ajout de l’auto‑scroll vers la piste en cours lors de l’ouverture de la page (#162).

### Modifié

- Mise à jour du menu de filtre de genre pour utiliser FilterByGenreCommand (#174).
- Refactor des mises à jour d’ItemsSource dans les pages Albums/Artistes (#173).
- Restauration de la position/taille de la fenêtre lors du passage en mode compact (#172).
- Amélioration de la lecture spécifique à une piste dans les playlists (#171).
- Mise à jour du binding de ListenCommand (#170).
- Clic sur le titre dans la vue d’écoute ouvre désormais les infos de la piste (#169).
- Déplacement des filtres vers la couche application (#168).
- Déplacement de PlayerService vers la couche application (#163).

### Corrigé

- Divers correctifs liés au binding et au comportement des playlists (#171).
- Ajustements mineurs dans la gestion des filtres (#168).

 
--


## [1.3.2] – 14 février 2026

### Ajouté

- Ajout d’interfaces pour les services d’images albums/artistes (#159).
- Mise à jour de la logique GetLyricsLastAttempt avant l’appel API (#158).
- Ajout des statistiques du projet et d’un bouton de support dans la page Options (#156).

### Modifié

- Nettoyage du code et réorganisation des namespaces (#155, #160).
- Mise à jour de tous les packages (#157).
- Amélioration du shuffle pour alterner les artistes (#154).
- Mise à jour du README (#153).

### Corrigé

- Ajustements mineurs dans la logique API et les bindings (#158, #159).

 
--


## [1.3.0] StoreRelease – 8 février 2026

### Ajouté

- Ajout du throttling et de la progression UI pour l’import (#150).
- Ajout de l’option “Current Listening” dans le menu contextuel (#148).
- Ajout des suggestions de recherche avec debounce (#147).

### Modifié

- Refactor de la gestion des albums de compilation + mise à jour du layout (#152).
- Remplacement du toggle grid/list par un bouton stylé (#145).
- Amélioration de la mise en page des infos piste (rating aligné au titre) (#144).

### Corrigé

- Suppression d’un fichier inutile (#149).

 
--


## [1.2.0] – 1 février 2026

### Ajouté

- Refonte du layout des infos piste (#144).
- Améliorations diverses de l’UI.

### Modifié

- Ajustements UI pour la bascule grid/list (#145).


--  


## [1.1.22] – 24 janvier 2026  

### Ajouté  

- Aucun ajout spécifique.

### Modifié  

- Refactor du binding `IsFavorite` et de l’injection de dépendances pour les handlers album/artiste/genre (#139).

### Corrigé  

- Aucun correctif spécifique.

 
--  


## [1.1.21] – 21 janvier 2026  

### Ajouté  

- Aucun ajout spécifique.

### Modifié  

- Amélioration de la suppression de pistes : transaction plus robuste et meilleure gestion de l’annulation (#137).

### Corrigé  

- Correction de dépendances manquantes ou incorrectes (#136).


--  


## [1.1.20] – 20 janvier 2026  

### Ajouté  

- Affichage du sous‑titre dans la vue Playlist (#135).  
- Ajout du double‑tap pour basculer en mode compact dans le player control (#135).

### Modifié  

- Migration complète vers MVVM.Toolkit dans tous les ViewModels (#134).  

### Corrigé  

- Aucun correctif spécifique.

 
--  


## [1.1.18] – 18 janvier 2026  

### Ajouté  

- Persistance de la préférence `IsGridView` pour Albums, Artistes et Playlists (#130).

### Modifié  

- Refonte du chargement des playlists pour utiliser uniquement des objets `Track` (#131).  

### Corrigé  

- Aucun correctif spécifique.

 
--  


## [1.1.17] – 18 janvier 2026

### Ajouté

- Ajout du toggle grid/list pour la vue Artistes (#128).
- Ajout du toggle grid/list pour la vue Playlists (#126).

### Modifié

- Mise à jour de l’affichage des albums (PR #127).

### Corrigé

- Aucun correctif spécifique identifié.


--


## [1.1.16] – 17 janvier 2026

### Ajouté

- Ajout du mode WAL, du backup et des étapes de maintenance pour la base SQLite (#125).

### Modifié

- Aucun changement majeur.

### Corrigé

- - Aucun correctif spécifique.


--


## [1.1.15] – 16 janvier 2026

### Ajouté

- Ajout du bouton Shuffle et de la commande associée dans la page Playlist (#124).
- Ajout du tri dynamique des colonnes de pistes (#123).
- Ajout de la migration 5 pour mettre à jour `trackCount` (#122).

### Modifié

- Mise à jour du menu dynamique des playlists et du nom du package dev (#120).

### Corrigé

- Aucun correctif spécifique.


--


## [1.1.14] – 12 janvier 2026

### Ajouté

- Ajout des statistiques de paroles dans la vue Statistiques (#115).

### Modifié

- Mise à jour de l’icône du bouton pour les états Checked (#116).
- Suppression de l’ancien affichage des paroles et mise à jour du manifeste (#114).

### Corrigé

- Ajout de gestion d’exception lors de la récupération et sauvegarde des paroles (#119).
- Ajout de `IF NOT EXISTS` dans la création des tables et index SQL (#118).


--


## [1.1.13] – 9 janvier 2026

### Ajouté

- Ajout de la page Genre, navigation et support des favoris (#112).

### Modifié

- Aucun changement majeur.

### Corrigé

- Aucun correctif spécifique.


--


## [1.1.12] – 7 janvier 2026

### Ajouté

- Ajout du label d’unité pour les champs “jours” dans PlaylistGroupFilter (#111).

### Modifié

- Aucun changement majeur.

### Corrigé

- Aucun correctif spécifique.


--


## [1.1.11] – 5 janvier 2026
### Ajouté

- Ajout du support du drag & drop pour réordonner les pistes dans les playlists (#103).
- Ajout de l’ajout d’album/artiste directement dans une playlist (#102).

### Modifié

- Aucun changement majeur.

### Corrigé

- Aucun correctif spécifique.


--


## [1.1.10] – 30 décembre 2025
### Ajouté

- Ajout de champs modifiables et métadonnées pour les albums, amélioration de la boîte de dialogue d’édition (#100).

### Modifié

- Aucun changement majeur.

### Corrigé

- Aucun correctif spécifique.


--


## [1.1.9] – 28 décembre 2025

### Ajouté

- - Ajout des liens vers les réseaux sociaux (#98).

### Modifié

- Mise à jour du manifeste : bump version 1.1.9.0 (#99).

### Corrigé

- Correction de la clé API MusicData (PR #97).


--


## [1.1.8] – 27 décembre 2025

### Ajouté

- Ajout de la configuration de la clé API dans `MusicDataApiOptions` (#96).

### Modifié

- Aucun changement majeur.

### Corrigé

- Aucun correctif spécifique.


--


## [1.1.2] – 17 décembre 2025

### Ajouté

- Ajout de la colonne d’index de piste et amélioration du style de la liste des playlists (#109).
- Ajout de la colonne “country name” et amélioration des filtres pays (#108).
- Amélioration de l’ordre des pistes et de l’édition du nombre max dans les smart playlists (#107).

### Modifié

- Mise à jour des labels des champs dans les filtres de playlist (#106).

### Corrigé

- Correction du `DisplayMemberPath` du ComboBox pour utiliser la propriété `Value` (#105).

