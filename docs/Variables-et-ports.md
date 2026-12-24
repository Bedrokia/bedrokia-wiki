# Variables et ports

## Variables de Bedrokia

| Variable | Défaut | Valeurs | Clé dans `server.properties` |
|---|---|---|---|
| `VERSION` | `latest` | `latest` ou un tag, par exemple `v0.1.35` | – (lue à l'installation) |
| `MOTD` | `Bedrokia Server` | Texte sans accent, sans `;`, `"` ni `\` | `motd` |
| `MAX_PLAYERS` | `20` | 1 à 500 (limite de l'egg) | `max-players` |
| `GAMEMODE` | `survival` | `survival`, `creative`, `adventure` | `gamemode` |
| `DIFFICULTY` | `normal` | `peaceful`, `easy`, `normal`, `hard` | `difficulty` |
| `LEVEL_NAME` | `world` | Lettres, chiffres, espace, `_`, `.`, `-` | `level-name` |
| `XBOX_AUTH` | `on` | `on`, `off` | `xbox-auth` |
| `WEBRTC_PORTS` | `auto` | `auto`, ou une plage comme `25600-25630` | `webrtc-ports` |

> [!IMPORTANT]
>
> Le panel réécrit ces clés à **chaque démarrage**, ainsi que `server-port` et `public-ip`. Changez-les dans l'onglet *Startup*, pas dans le fichier.

> [!NOTE]
>
> Le `MOTD` est lu, mais la version actuelle du serveur ne l'envoie pas au jeu.

## Autres réglages utiles

À modifier dans `server.properties`, serveur arrêté :

| Clé | Défaut | Rôle |
|---|---|---|
| `view-distance` | `8` | Distance de vue maximale, en chunks (2 à 32) |
| `white-list` | `off` | Limite l'accès à `white-list.txt` et aux opérateurs |
| `autosave-interval` | `60` | Secondes entre deux sauvegardes (10 minimum) |
| `spawn-protection` | `16` | Zone du spawn réservée aux opérateurs (`0` = aucune) |
| `mobs` | `on` | Active les mobs |
| `force-resources` | `off` | Oblige à accepter les packs |
| `check-updates` | `on` | Annonce les nouvelles versions dans la console |
| `log-level` | `info` | `debug`, `info`, `warn`, `error` |

> [!WARNING]
>
> - Laissez `log-level` sur `info` ou `debug`. Avec `warn` ou `error`, la ligne `Listening on port` disparaît et le panel reste bloqué sur « Starting ».
> - Une clé inconnue ou une valeur invalide empêche le démarrage. La console donne la ligne en cause.

## Ports

| Mode | TCP | UDP |
|---|---|---|
| `auto` (conseillé) | Port principal | Le **même** port, pour tous les joueurs |
| Plage | Port principal | Un port de la plage par joueur |

Le TCP sert à rejoindre le serveur, l'UDP transporte le jeu. **Il faut les deux.** Avec une plage, chaque port doit être une allocation du serveur.

## Adresse IP

| IP de l'allocation | Adresse annoncée aux joueurs |
|---|---|
| IPv4 publique | Cette adresse |
| `0.0.0.0` | Adresse publique trouvée par STUN |
| IP privée (machine derrière un NAT) | L'IP privée : **les joueurs extérieurs ne peuvent pas jouer** |

> [!WARNING]
>
> L'alias de l'allocation n'est pas utilisé. Derrière un NAT, prenez une allocation en `0.0.0.0`. Seul l'IPv4 est pris en charge.
