# Wiki Bedrokia

**Le site : https://bedrokia.github.io/bedrokia-wiki/**

Installer et faire tourner **Bedrokia** (serveur Minecraft Bedrock en C# / .NET 10) et **Bedrokia Proxy** sur Pterodactyl.

- Eggs : [`egg-bedrokia.json`](docs/eggs/egg-bedrokia.json) et [`egg-bedrokia-proxy.json`](docs/eggs/egg-bedrokia-proxy.json)
- Mesures : [Performances](docs/Performances.md), résultats bruts dans [`bench/resultats/`](bench/resultats)

## Modifier le site

Chaque page est un fichier `.md` dans [`docs/`](docs). Modifiez-le sur GitHub : le site se met à jour tout seul. Une nouvelle page s'ajoute au menu dans [`docs/_data/menu.yml`](docs/_data/menu.yml).

Vérifier les eggs et les liens : `python verifier.py`

## Valider un dépôt

Les créations déposées arrivent dans les [tickets](https://github.com/Bedrokia/bedrokia-wiki/issues), avec l'étiquette « à vérifier ».

1. Lisez le code : un plugin a accès à tout le serveur.
2. Rechargez la page et relisez la demande juste avant de valider : son auteur peut la modifier.
3. Posez l'étiquette **publier** : la création apparaît sur le site en quelques minutes. Retirez l'étiquette pour l'enlever.

Modifier la demande après publication ne change pas le site. En revanche, le contenu derrière un lien GitHub peut changer.
