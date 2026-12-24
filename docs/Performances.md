# Performances

Mesures du **24 décembre 2026**, Bedrokia **0.1.36**, avec le vrai moteur et des joueurs **simulés**.

> [!IMPORTANT]
>
> Des joueurs simulés ne valent pas de vrais joueurs. Ici, ils bougent et reçoivent leurs chunks, mais **sans connexion réseau** : le coût du chiffrement WebRTC n'est pas compté. Le CPU réel sera plus élevé. Gardez de la marge.

## Lire les chiffres

- Le serveur vise **20 ticks par seconde** (TPS) : il a **50 ms** pour chaque tick.
- **MSPT** : temps de calcul d'un tick, en millisecondes. Plus c'est bas, mieux c'est.
- **p95 / p99** : 95 % ou 99 % des ticks sont plus rapides que cette valeur.

## En bref

| Ce qu'on a simulé | Résultat |
|---|---|
| 200 joueurs, terrain déjà généré | **11,8 ms** par tick en moyenne, 39 % d'un cœur, 457 Mo de RAM |
| 100 joueurs | **9,5 ms**, 28 % d'un cœur, 429 Mo |
| 20 joueurs et 300 mobs | **7,4 ms**, 20 % d'un cœur, 395 Mo |
| 20 joueurs, 50 mobs et 2 explorateurs | **9,9 ms**, 83 % d'un cœur, 614 Mo |
| 100 joueurs, 200 mobs et 10 explorateurs | **18 ms**, 2,2 cœurs, 1 Go |
| Génération de terrain | **45 à 50 chunks par seconde** pour tout le serveur, avec 4 cœurs |

Deux points faibles à connaître : la **sauvegarde automatique** fige le jeu un court instant, et la **génération** ne suit pas plusieurs joueurs qui foncent vers du terrain neuf.

![Temps d'un tick selon les joueurs](images/mspt-joueurs.svg)

![CPU utilisé](images/cpu.svg)

## Quelle offre proposer ?

Ce sont des **estimations** tirées de ces mesures, à vérifier avec de vrais joueurs :

| | Pour commencer |
|---|---|
| Bedrokia | 2 cœurs et 2 Go de RAM ; 4 cœurs si les joueurs explorent beaucoup |
| Bedrokia Proxy | 1 cœur et 512 Mo de RAM |

La RAM a atteint 1 Go en une minute d'exploration intense. Une exploration plus longue n'a pas été mesurée.

## Le point faible : la sauvegarde automatique

![Durée du tick de sauvegarde](images/sauvegarde.svg)

> [!NOTE]
>
> Ces chiffres datent de la version 0.1.36. La version **0.1.37** compresse les chunks en dehors du tick pour réduire ce gel. Elle n'a **pas encore été remesurée**.

La sauvegarde prépare tous les chunks modifiés **d'un seul coup, pendant un tick**. Le jeu se fige donc un instant, une fois par minute avec le réglage par défaut :

- **1,1 à 1,6 seconde** quand les joueurs restent sur du terrain déjà généré ;
- **3,4 secondes** avec 2 explorateurs ;
- **6 à 7 secondes** avec 5 explorateurs ou plus (environ 3 000 nouveaux chunks par minute).

C'est ce qui fait descendre les TPS moyens sous 20 dans le tableau. Entre deux sauvegardes, le pire tick mesuré est de 34 ms, sous la limite de 50 ms.

Augmenter `autosave-interval` espace ces arrêts, mais ne les supprime pas : chaque sauvegarde peut être plus longue, et un crash fait perdre plus de jeu.

## L'exploration

![Part de la zone visible reçue par les explorateurs](images/chunks.svg)

Ici, chaque explorateur avance tout droit à 10 blocs par seconde, sans s'arrêter, uniquement vers du terrain neuf. C'est un cas extrême. Avec 2 explorateurs, le terrain arrive à temps (98 % de la zone visible). À partir de 5, le serveur ne suit plus : 39 % avec 5, moins de 5 % avec 10. Le serveur, lui, ne ralentit pas entre deux sauvegardes.

La génération utilise la moitié des cœurs visibles : plus de cœurs devrait aider (non mesuré). Bedrokia n'a pas de commande pour générer la carte à l'avance ; on peut parcourir la zone de départ avant d'ouvrir le serveur.

## Tous les résultats

Moyenne de deux passages ; pour les « pires » valeurs et la RAM, le plus mauvais des deux.

<!-- tableau -->

| Scénario | TPS | MSPT moyen | p95 | p99 | Pire tick hors sauvegarde | Tick de sauvegarde | CPU (100 % = 1 cœur) | RAM max | Chunks générés/s | Zone reçue par les explorateurs | Données de jeu |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 20 joueurs | 19,66 | 6,1 ms | 7,2 ms | 8,9 ms | 33,5 ms | 1123 ms | 16 % | 385 Mo | – | – | 57 Ko/s |
| 50 joueurs | 19,56 | 7,5 ms | 8,6 ms | 10,6 ms | 18,8 ms | 1414 ms | 21 % | 391 Mo | – | – | 236 Ko/s |
| 100 joueurs | 19,55 | 9,5 ms | 11,5 ms | 13,6 ms | 28,7 ms | 1483 ms | 28 % | 429 Mo | – | – | 878 Ko/s |
| 200 joueurs | 19,52 | 11,8 ms | 14,2 ms | 17,5 ms | 24,3 ms | 1566 ms | 39 % | 457 Mo | – | – | 3332 Ko/s |
| 20 joueurs + 100 mobs | 19,66 | 6,9 ms | 8,4 ms | 10,6 ms | 14,6 ms | 1105 ms | 18 % | 387 Mo | – | – | 87 Ko/s |
| 20 joueurs + 300 mobs | 19,65 | 7,4 ms | 9,0 ms | 10,5 ms | 13,7 ms | 1161 ms | 20 % | 395 Mo | – | – | 137 Ko/s |
| 20 joueurs + 50 mobs + 2 explorateurs | 18,97 | 9,9 ms | 10,0 ms | 11,7 ms | 19,1 ms | 3420 ms | 83 % | 614 Mo | 20,3 | 98 % | 164 Ko/s |
| 10 explorateurs | 18,06 | 6,6 ms | 2,8 ms | 4,1 ms | 7,5 ms | 6817 ms | 200 % | 980 Mo | 45,2 | 4 % | 30 Ko/s |
| 20 explorateurs | 17,98 | 7,4 ms | 3,7 ms | 5,7 ms | 9,1 ms | 7149 ms | 202 % | 1029 Mo | 44,5 | 2 % | 24 Ko/s |
| 50 joueurs + 100 mobs + 5 explorateurs | 17,95 | 15,6 ms | 13,9 ms | 17,9 ms | 26,5 ms | 7228 ms | 218 % | 1012 Mo | 50,5 | 39 % | 488 Ko/s |
| 100 joueurs + 200 mobs + 10 explorateurs | 17,94 | 18,0 ms | 17,4 ms | 20,8 ms | 34,2 ms | 7065 ms | 224 % | 1020 Mo | 46,5 | 3 % | 1057 Ko/s |

<!-- fin -->

- **Joueurs** : marchent dans une zone de 28 × 28 chunks déjà générée et enregistrée, distance de vue 8.
- **Mobs** : zombies, squelettes, araignées, vaches, moutons, loups, cochons et poules, de nuit, près des joueurs.
- **Explorateurs** : avancent tout droit à 10 blocs par seconde, uniquement vers du terrain à générer.
- **MSPT moyen** : comprend le tick de sauvegarde. C'est pourquoi il peut dépasser le p95.
- **Zone reçue** : part des chunks visibles déjà arrivés, en moyenne. À 100 %, tout s'affiche.
- **Données de jeu** : total envoyé à tous les joueurs, après compression, avant chiffrement et en-têtes réseau.

## En ligne, sans test de charge

Relevé instantané (`docker stats`) sur un petit réseau réel avec plugins, presque vide :

| | CPU (100 % = 1 cœur) | RAM |
|---|---|---|
| Un serveur Bedrokia | 1 à 5 % | 210 à 251 Mo |
| Bedrokia Proxy | 2 à 4 % | 88 à 95 Mo |

Un de ces serveurs, avec ses plugins, a démarré en **7 secondes** (un seul relevé).

## Proxy

Le proxy **n'a pas été testé en charge**. Il déchiffre et rechiffre tout le trafic de chaque joueur : son CPU augmente avec le nombre de joueurs. Surveillez-le lors de vos essais.

## Conditions de mesure

| | |
|---|---|
| Machine | VPS, 8 cœurs virtuels Intel (Haswell), 22 Go de RAM |
| Système | Debian 13, Linux 6.12, image Docker `ghcr.io/parkervcp/yolks:debian` |
| Limites du conteneur | 4 cœurs, 3 Go, priorité CPU basse, sans réseau |
| Durée | 10 s de chauffe puis 60 s de mesure par scénario, deux passages |
| Réglages | `view-distance=8`, `autosave-interval=60`, aucun plugin |

D'autres serveurs presque vides tournaient sur la même machine.

**Non mesuré** : vrais joueurs, chiffrement réseau, PvP, redstone en masse, plugins lourds, plusieurs heures de suite.

Programme de test et résultats bruts : [dossier `bench`](https://github.com/Bedrokia/bedrokia-wiki/tree/main/bench).
