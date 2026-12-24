# Limites connues

Bedrokia est jeune et change souvent. Essayez une version avant de la proposer à vos clients.

## Jeu

| Sujet | État |
|---|---|
| Grottes, lacs et structures (villages, donjons…) | Non générés |
| End | Absent |
| Pluie et orages | Absents |
| Nether | Présent, avec ses portails |
| Redstone, coffres doubles, panneaux, enclume, meule, tailleur de pierre | Présents |
| Conditions de lumière | Approchées, pas de vrai moteur de lumière |
| Import de mondes | Blocs et biomes du monde normal seulement |

Certains mobs et blocs ont un comportement simplifié. La fidélité complète au jeu d'origine est **non testée**.

## Réseau et hébergement

- Linux x64 et Windows x64 seulement.
- IPv4 seulement.
- Une seule version du protocole : après une mise à jour de Minecraft, il faut attendre une version compatible.
- Le `MOTD` n'est pas envoyé au jeu.
- Accents et symboles `§` dans `MOTD` : refusés par l'egg, car Pterodactyl les écrit sous forme de codes que le serveur ne décode pas.
- Listes d'opérateurs, liste blanche et bannissements : par **pseudo**, pas par identifiant Xbox.

## Proxy

- Aucun secret partagé avec les serveurs : la sécurité repose sur le [pare-feu](Proxy-et-reseau.md).
- Pas de plugins ni de limite de joueurs.
- Un contenu personnalisé différent entre deux serveurs impose une courte reconnexion.
- Les packs de ressources sont lus au démarrage du proxy.
