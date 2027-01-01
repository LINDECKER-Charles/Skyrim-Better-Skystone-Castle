# Better Skystone Castle

[English](README.md) | **Français**

![Statut](https://img.shields.io/badge/statut-1.1.0-brightgreen) ![Jeu](https://img.shields.io/badge/Skyrim-SE%20%2F%20AE-blue) [![Licence](https://img.shields.io/badge/licence-GPL--3.0--or--later-green)](LICENSE)

![Better Skystone Castle : un château qui vit, un foyer à ton image](docs/images/cover.jpg)

Une couche d'overhaul pour **Skystone Castle SE** de Lazz : en faire la player home la plus *utile* de Skyrim, pas
seulement la plus belle. Marchands et services, aile d'artisanat complète, stockage lié avec tri automatique, salles de
collection et d'exposition, et agrégation de mods existants (chacun requis ou patché, jamais embarqué, toujours crédité).

> **[Télécharger la version 1.1.0](https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle/releases)**. Dedans : la [salle des collections](docs/mods/collections.md), qui expose
> ce que tu as trouvé dans neuf mods, la [Grande Bibliothèque](docs/GREAT-LIBRARY.md), trois étages de livres autour de la carte de guerre où se dressent tes Skyshards, et l'[aile d'artisanat](docs/CRAFTING-WING.md), reconstruite dans cette version : huit salles, un chariot
> qui trie tout dans leurs conteneurs, six marchands et un receleur qui blanchit ce que tu as volé. Le reste du château se [construit petit à petit](docs/CASTLE-WORKS.md), contre de l'or, et se [peuple](docs/HOUSEHOLD.md) : personnel à embaucher, invités qui paient un loyer, quartier pour vingt suivants, une utilité pour chaque salle. L'essentiel n'a été joué
> que par son auteur, une partie pas du tout : garde une sauvegarde d'avant. Voir le [changelog](.github/CHANGELOG.md) et la [roadmap](docs/ROADMAP.md).

## En images

Rendus cinématiques des salles du mod, et non captures d'écran ([à leur sujet](docs/images/README.md)).

|  |  |
|---|---|
| [![Trois thèmes de décoration, achetés pièce par pièce](docs/images/three-themes.jpg)](docs/CASTLE-WORKS.md#themes)<br>Trois thèmes de décoration, achetés pièce par pièce | [![Une aile d'artisanat et un chariot qui trie tout](docs/images/crafting-wing.jpg)](docs/CRAFTING-WING.md)<br>Une aile d'artisanat et un chariot qui trie tout |
| [![31 personnes à embaucher](docs/images/people.jpg)](docs/HOUSEHOLD.md)<br>31 personnes à embaucher | [![335 places pour les objets uniques du jeu](docs/images/deep-armory.jpg)](docs/DEEP-ARMORY.md)<br>335 places pour les objets uniques du jeu |
| [![Une bibliothèque pour 618 livres](docs/images/great-library.jpg)](docs/GREAT-LIBRARY.md)<br>Une bibliothèque pour 618 livres | [![52 parterres à planter](docs/images/terraced-gardens.jpg)](docs/TERRACED-GARDENS.md)<br>52 parterres à planter |
| [![Neuf mods de collection, tous facultatifs et non inclus](docs/images/supported-mods.jpg)](docs/mods/collections.md)<br>Neuf mods de collection, tous facultatifs et non inclus | [![Des lits pour vingt suivants](docs/images/vip-quarters.jpg)](docs/HOUSEHOLD.md#vip-quarters)<br>Des lits pour vingt suivants |

## Avis sur les permissions

Better Skystone Castle est un **patch** pour Skystone Castle SE : un plugin séparé qui **requiert** `SkystoneCastle.esp`
(et son BSA) comme master et ne livre que ses propres records, scripts et assets. Il ne contient **aucun fichier de
Skystone Castle** ni d'aucun autre mod ; les joueurs installent Skystone Castle SE depuis la page de son auteur. Les
permissions de l'auteur (upload interdit ; modification et forks soumis à permission) sont consignées dans
[`docs/nexus/permissions.md`](docs/nexus/permissions.md) ; un patch n'est ni un upload, ni un fork ou une version
parallèle. Une notification de courtoisie à l'auteur est rédigée dans
[`docs/nexus/permission-request-lazz.md`](docs/nexus/permission-request-lazz.md). S'il s'y oppose, le projet s'y conforme.

## Objectifs

- **Marchands et services** : biens généraux, forgeron, alchimiste, vendeur de sorts, livres, receleur, entraîneurs.
- **Artisanat** : toutes les stations dans une [aile](docs/CRAFTING-WING.md), leurs matériaux à côté.
- **Progression** : un château qui commence petit. Le joueur paie chaque section, embauche les marchands et achète les [décorations](docs/CASTLE-WORKS.md).
- **Thèmes de décoration** : le château commence nu et se [pare](docs/CASTLE-WORKS.md#themes) en Salle des chasseurs de dragons, Cour impériale ou Arcanum dwemer, trente éléments chacun, achetés un à un, jusqu'à la lumière, la brume et les tours à l'extérieur, sur les murs que Lazz a bâtis ; on change de thème à volonté.
- **Un château qui sert** : aucune salle n'est là pour faire joli. Une [maisonnée](docs/HOUSEHOLD.md) de 31 personnes à embaucher, des invités dans dix chambres, des lits pour vingt suivants,
  des repas servis à table, entraînement, étude, expéditions, [jardins en terrasses](docs/TERRACED-GARDENS.md) récoltés chaque jour, une voiture à cheval et un émissaire pour les primes.
- **Stockage** : un seul chariot qui trie tout dans les conteneurs de chaque salle.
- **Collections** : expositions façon musée et patchs pour les mods de collectibles.
- **Agrégation** : réutiliser les mods existants ; une page par mod dans [`docs/mods/`](docs/mods/README.md).
- **Confort** : éclairage et décor corrigés, hub de portails, arène, sanctuaires.

## Prérequis

- Skyrim Special Edition / Anniversary Edition (développé et joué sur 1.7.104, aucune autre version essayée).
- **Skystone Castle SE** ([Nexus 2323](https://www.nexusmods.com/skyrimspecialedition/mods/2323)), installé depuis Nexus.
- Dawnguard, Hearthfire, Dragonborn.
- Facultatif : les mods exposés dans la salle des collections, chacun avec [son patch](docs/mods/collections.md).
- [SKSE64](docs/mods/skse64.md), pour le chariot de tri de l'aile d'artisanat, pour le quartier VIP et pour les registres des musées et de la bibliothèque.
- Facultatif : [SkyUI](docs/mods/skyui.md), pour le menu de configuration, qui suit l'avancement du château et des collections.
- Facultatif : [powerofthree's Papyrus Extender](docs/mods/papyrus-extender.md), pour un verre transparent sur les emplacements vides de la salle des collections.
- Chaque mod intégré est listé dans sa page [`docs/mods/`](docs/mods/README.md) et dans le changelog à son ajout.

## Installation

1. Installer [Skystone Castle SE](https://www.nexusmods.com/skyrimspecialedition/mods/2323) et [SKSE64](docs/mods/skse64.md).
2. Télécharger `BetterSkystoneCastle-<version>.zip` dans les [releases](https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle/releases) et l'installer avec ton
   gestionnaire de mods. Son installateur ne propose un patch que si le mod dont il dépend est actif.
3. Sur une sauvegarde qui connaît le château, lire d'abord [ce qui ferme pour de bon](docs/CASTLE-WORKS.md#sections) et en sortir tes affaires.

### Ordinateurs modestes

Le château est grand. Dans cet ordre, ce qui aide le plus ([chiffres, en anglais](docs/CASTLE-WORKS.md#what-helps-more-than-the-levels)) :

1. N'installer que les patchs des collections voulues : la salle des collections pleine est de loin la plus lourde.
2. Éviter les packs de textures 4K, ou ramener ses textures à 1K.
3. Choisir l'un des quatre [niveaux de détail](docs/CASTLE-WORKS.md#levels-of-detail), à la page *Settings* du menu de configuration. Demande SkyUI.

## Démarrage développeur

Windows, Mod Organizer 2, Creation Kit, Spriggit. Guide complet : [`docs/SDK.md`](docs/SDK.md).

```powershell
Copy-Item local.settings.example.json local.settings.json   # renseigner vos chemins
.\tools\setup-dev.ps1     # une fois : work/Data + jonction dans ton dossier de mods MO2
.\tools\build.ps1         # plugins/ (texte Spriggit) -> work/Data/*.esp, scripts -> work/Data/Scripts
# éditer dans le Creation Kit via MO2, sauvegarder, puis :
.\tools\sync.ps1          # work/Data/*.esp -> plugins/ (texte Spriggit), relire le diff, commiter
```

## Documentation

[Architecture](docs/ARCHITECTURE.md) · [Aile d'artisanat](docs/CRAFTING-WING.md) · [Travaux du château](docs/CASTLE-WORKS.md) · [Maisonnée](docs/HOUSEHOLD.md) · [SDK](docs/SDK.md) · [Workflow](docs/WORKFLOW.md) · [Guide du Creation Kit](docs/CREATION-KIT-GUIDE.fr.md) · [Roadmap](docs/ROADMAP.md) ·
[Recherche : Skystone Castle](docs/research/skystone-castle.md) · [Recherche : fonctionnalités](docs/research/features.md) ·
[Contribuer](.github/CONTRIBUTING.md)

## Crédits et licence

- **Lazz** : [Skystone Castle SE](https://www.nexusmods.com/skyrimspecialedition/mods/2323), la home sur laquelle ce projet
  s'appuie ([original LE](https://www.nexusmods.com/skyrim/mods/54703)).
- Auteurs des ressources embarquées dans Skystone Castle, créditées sur sa page : Zairaam et Natterforme (Tribunal Robes and
  Masks), Artisanix (Paintings and Frames), Blary (Open Books Resource, Ingredients Wall Art and Alchemy Clutter), stoverjm
  (Open Books Library), Oaristys et Tony67 (Modders Resource Pack), Eldiabs (WeaponRacks-Bookshelves-Plaques-Mannequins),
  berticus0001 (Berts Bits And Bobs), gutmaw (Snazzy HD Noble Beds), Tamira, Jokerine, Kalilies (KS Hairdos SSE), jpitner
  (cartes au trésor), icecreamassassin (Project Havok).
- **More Colorful Collectibles** ([Nexus 27873](https://www.nexusmods.com/skyrimspecialedition/mods/27873)): Mentha (avec Tamira, Strotli, CDante, Skinnytecboy, credited on its page).
- **HP Lovecraft Books (SSE)** ([Nexus 57093](https://www.nexusmods.com/skyrimspecialedition/mods/57093)): stabtown et DanielKelly1978 (stories by H.P. Lovecraft, text from hplovecraft.com).
- **World of Ducky** ([Nexus 144138](https://www.nexusmods.com/skyrimspecialedition/mods/144138)): treboy et dae (full credits in the `Permissions.txt` shipped with the mod).
- **Golden Egg Treasure Hunt SSE** ([Nexus 19437](https://www.nexusmods.com/skyrimspecialedition/mods/19437)): Kahjiit Raj et fiskin1 (textures: Wyeko, struckdumb, super_chicken, bigsteve7743, Enchantedgal, Wandering Soul, kuschelirmel, Wisdoms_Pe, ttainted_sharben, Elder Scrolls Wiki) ; version ESL ([Nexus 103161](https://www.nexusmods.com/skyrimspecialedition/mods/103161)) mise en ligne par quasart.
- **Additional Hearthfire Dolls** ([Nexus 46930](https://www.nexusmods.com/skyrimspecialedition/mods/46930)): Kelretu (avec Ic0nic0de, sirjesto).
- **Skyrim's Unique Treasures** ([Nexus 5261](https://www.nexusmods.com/skyrimspecialedition/mods/5261)): clintmich, Icecreamassassin et SirJesto (avec Kettlewitch, RonnieMagnum, richardphat, clintster74, Bond123).
- **BadGremlins Collection** ([Nexus 15092](https://www.nexusmods.com/skyrimspecialedition/mods/15092)): BadGremlin.
- **Immersive Stolen Goods** ([Nexus 28431](https://www.nexusmods.com/skyrimspecialedition/mods/28431)): Skyward (avec Oaristys, Tony67, CD PROJEKT RED, Elianora, Jokerine, mathy79, Stroti et Tamira, crédités sur sa page).
- **100 Demon Skulls** ([Nexus 159426](https://www.nexusmods.com/skyrimspecialedition/mods/159426)): dwelker91.
- **Skyshards** ([Nexus 60748](https://www.nexusmods.com/skyrimspecialedition/mods/60748)): Deadmano ; version ESL ([Nexus 115820](https://www.nexusmods.com/skyrimspecialedition/mods/115820)) : WhereDeadAngelsLie.
- **Diziet's Player Home Bath Undressing for SkyrimSE** ([Nexus 30265](https://www.nexusmods.com/skyrimspecialedition/mods/30265)): diziet, d'après les scripts de psychoslaphead.
- **Nether's Follower Framework** ([Nexus 55653](https://www.nexusmods.com/skyrimspecialedition/mods/55653)) : netherworks. **Dracula's Castle** ([Nexus 53976](https://www.nexusmods.com/skyrimspecialedition/mods/53976)) : ayrasci - thedarkone1047. Facultatifs : leurs suivants peuvent être envoyés aux quartiers VIP.
- Œuvres du domaine public, sous CC0 ou CC BY 4.0, d'où viennent certains de nos modèles et textures : [crédits](docs/CREDITS.md).
- Chaque mod intégré par la suite est crédité ici et dans [`docs/mods/`](docs/mods/README.md).

Signaler une faille en privé : voir [SECURITY.md](SECURITY.md).

**NOTICE.** Better Skystone Castle est un logiciel libre sous [GNU GPL v3.0 ou ultérieure](LICENSE). La licence couvre
**uniquement les fichiers de ce dépôt**, ni Skystone Castle, ni les ressources embarquées ci-dessus, ni aucun mod tiers,
qui restent l'œuvre de leurs auteurs sous leurs propres permissions.

<sub>Projet de fan non officiel, sans lien avec Bethesda Softworks ni ZeniMax Media. The Elder Scrolls et Skyrim sont des
marques de leurs propriétaires.</sub>

<sub>THIS MATERIAL IS NOT MADE, GUARANTEED OR SUPPORTED BY ZENIMAX OR ITS AFFILIATES.</sub>
