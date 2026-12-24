# Wiki Bedrokia

**Le site : https://bedrokia.github.io/bedrokia-wiki/**

Installer et faire tourner **Bedrokia** (serveur Minecraft Bedrock en C# / .NET 10) et **Bedrokia Proxy** sur Pterodactyl.

- Eggs : [`egg-bedrokia.json`](docs/eggs/egg-bedrokia.json) et [`egg-bedrokia-proxy.json`](docs/eggs/egg-bedrokia-proxy.json)
- Mesures : [Performances](docs/Performances.md), résultats bruts dans [`bench/resultats/`](bench/resultats)

## Modifier le site

Chaque page est un fichier `.md` dans [`docs/`](docs). Modifiez-le sur GitHub : le site se met à jour tout seul. Une nouvelle page s'ajoute au menu dans [`docs/_data/menu.yml`](docs/_data/menu.yml).

Vérifier les eggs et les liens : `python verifier.py`
