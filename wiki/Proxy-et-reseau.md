# Proxy et réseau

```mermaid
flowchart LR
    J[Joueurs] -->|"TCP + UDP<br>port public"| P["Bedrokia Proxy<br>Xbox Live vérifié"]
    P -->|réseau privé| L["Lobby<br>xbox-auth=off"]
    P -->|réseau privé| S["Survie<br>xbox-auth=off"]
    J -.->|"BLOQUÉ"| L
    J -.->|"BLOQUÉ"| S
```

## Sécurité : à faire absolument

Le proxy vérifie toujours le compte Xbox Live. Les serveurs derrière lui ne vérifient plus rien : ils sont en `xbox-auth=off`, car un serveur en `on` refuse le proxy.

> [!CAUTION]
> Un serveur en `xbox-auth=off` accepte **n'importe quel pseudo**. Une personne qui le joint directement peut prendre le pseudo d'un opérateur. Il n'existe **aucun mot de passe** entre le proxy et les serveurs : seul le réseau les protège.

| À faire | Pourquoi |
|---|---|
| Ouvrir au public seulement le port du proxy | C'est la seule entrée vérifiée |
| Bloquer les ports des serveurs, en **TCP et UDP** | Empêche la connexion directe |
| N'autoriser que l'IP du proxy si les machines sont différentes | Même raison |
| Penser aux **autres clients** de la machine | Leurs conteneurs peuvent atteindre l'adresse Docker commune |

### Sur une même machine

Donnez aux serveurs une allocation sur l'adresse Docker (souvent `172.18.0.1`) au lieu de l'IP publique. Le port n'est alors pas publié sur internet. Cette mise en place découle du code, elle est **non testée** ici.

> [!WARNING]
> Cela ne suffit pas sur une machine partagée : un autre conteneur peut encore joindre cette adresse. Ajoutez une règle de pare-feu, ou réservez une machine au réseau du client. Docker publie ses ports sans passer par les règles `ufw` habituelles : filtrez dans la chaîne `DOCKER-USER`.

### Vérifier

Depuis une connexion extérieure, essayez de rejoindre **directement** l'adresse d'un serveur derrière le proxy. La connexion doit échouer.

## Changer de serveur

Un plugin envoie un `Transfer` ; le proxy l'intercepte et déplace le joueur. La cible est cherchée dans cet ordre :

1. le nom du serveur, par exemple `survie` ;
2. le début du nom, si un seul serveur correspond ;
3. l'adresse et le port ;
4. le port seul, si un seul serveur l'utilise.

Si rien ne correspond, le joueur quitte vraiment le proxy.

| Situation | Résultat |
|---|---|
| Mêmes objets et blocs personnalisés | Changement sans reconnexion |
| Contenu personnalisé différent | Le jeu se reconnecte au proxy, puis va sur le bon serveur. L'adresse publique du proxy doit être connue |
| Un serveur s'arrête ou plante | Ses joueurs vont sur le serveur `default` |
| Le serveur `default` s'arrête | Ses joueurs sont déconnectés |

## Bon à savoir

- Dans les journaux des serveurs, l'adresse des joueurs est celle du proxy.
- Le proxy n'a pas de limite de joueurs : chaque serveur garde la sienne.
- Bannissements, opérateurs et inventaires sont propres à chaque serveur.
- Le proxy et les serveurs doivent utiliser la même version du protocole.
