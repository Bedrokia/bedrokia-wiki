# FAQ

**Faut-il installer .NET ?**
Non, il est inclus dans l'exécutable.

**Faut-il un jeton GitHub ?**
Non. Les deux dépôts et leurs releases sont publics. Pour le proxy, un jeton peut servir si l'IP de la machine atteint la limite de l'API GitHub.

**Combien de ports par serveur ?**
Un seul, en TCP et UDP.

**Les joueurs Java peuvent-ils venir ?**
Non. Seul Minecraft Bedrock 1.26.70 / 1.26.71 est accepté.

**Peut-on importer un monde Bedrock ?**
Oui. Mettez le fichier `.mcworld` dans `worlds/`, démarrez, puis mettez le nom du monde dans **World name** et redémarrez. Seuls les blocs et biomes du monde normal sont importés : ni contenu des coffres, ni panneaux, ni entités, ni Nether, ni End.

**Peut-on avoir un monde plat ou vide ?**
Oui. Serveur arrêté, mettez `generator=flat` ou `void` dans `worlds/<monde>/world.properties`. Cela ne change que les zones jamais générées.

**Peut-on mettre `xbox-auth=off` sans proxy ?**
C'est possible, mais à éviter : n'importe qui peut prendre n'importe quel pseudo.

**Le proxy marche-t-il avec d'autres serveurs que Bedrokia ?**
Il est écrit pour Bedrokia. Avec un autre serveur : non testé.

**Peut-on mettre les serveurs sur plusieurs machines ?**
Oui, le proxy accepte toute adresse IPv4 joignable. Le [pare-feu](Proxy-et-reseau.md) est alors indispensable.

**Quelle machine choisir ?**
Voir les mesures dans [Performances](Performances.md).
