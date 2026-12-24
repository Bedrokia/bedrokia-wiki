# Dépannage

Regardez d'abord la console, puis `server.log` (Bedrokia). Le proxy écrit seulement dans la console.

## Installation et démarrage

| Problème | Cause probable | Solution |
|---|---|---|
| `Download failed` | Tag inexistant, ou GitHub injoignable | Vérifier `VERSION` et la sortie HTTPS |
| `Release not found` (proxy) | Tag inexistant, jeton invalide, ou limite de l'API GitHub atteinte pour l'IP de la machine | Vérifier `VERSION`, vider le jeton, réessayer plus tard |
| `Invalid configuration` | Clé ou valeur refusée | Corriger la ligne indiquée |
| `port ... is already in use` | Port déjà pris | Changer d'allocation |
| Le panel reste sur « Starting » | `log-level` sur `warn` ou `error` | Remettre `info` |
| Un plugin est `[FAILED]` | Erreur de code ou dépendance absente | Lire l'erreur au-dessus, voir [Plugins](Plugins.md) |

## Connexion des joueurs

| Problème | Cause probable | Solution |
|---|---|---|
| Aucune réponse | TCP fermé | Ouvrir le port en TCP |
| La connexion commence puis échoue | UDP fermé, ou mauvaise IP annoncée | Ouvrir l'UDP, voir [Adresse IP](Variables-et-ports.md) |
| `public address could not be found` | STUN bloqué | Autoriser l'UDP vers `stun.l.google.com:19302`, ou prendre une allocation sur l'IP publique |
| `cannot reach Xbox Live right now` | Clés Xbox Live pas encore reçues | Attendre, puis vérifier la sortie HTTPS |
| Version incompatible | Jeu trop ancien ou trop récent | Utiliser Bedrock 1.26.70 ou 1.26.71 |
| `You are not white-listed` | Liste blanche active | `whitelist add <pseudo>` |

## Proxy

| Problème | Cause probable | Solution |
|---|---|---|
| `does not answer on TCP` | Serveur éteint ou mauvaise adresse | Vérifier `servers.properties` ; ne pas utiliser `127.0.0.1` |
| `timed out (UDP blocked?)` | UDP bloqué entre le proxy et le serveur | Autoriser l'UDP pour l'IP du proxy |
| `the server refused the connection (403 ...)` | Serveur en `xbox-auth=on` | Le mettre sur `off`, **port fermé aux joueurs** |
| `The previous server list is kept` | Erreur dans `servers.properties` | Corriger la ligne indiquée |
| Le joueur quitte le proxy en changeant de serveur | Cible absente de la liste | Ajouter le serveur, ou corriger le nom |

## Le serveur rame

Tapez `tps`. Pour le détail : `timings on`, attendez un peu, puis `timings report`. Voir aussi [Performances](Performances.md).

> [!WARNING]
>
> Avant de partager un journal, retirez les pseudos et les adresses IP.
