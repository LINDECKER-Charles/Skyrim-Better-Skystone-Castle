---
name: verifier-orientation
description: Vérifie que les objets posés dans une cellule Skyrim sont bien orientés, tiennent sur quelque chose et sont accessibles. À utiliser dès qu'on pose, tourne, déplace ou remplace un objet (REFR) dans une salle du projet, qu'on choisit un nouveau modèle, ou que le joueur signale un objet qui flotte, tourne le dos, penche ou ne s'ouvre pas.
---

# Vérifier l'orientation et l'accès des objets

Une position « logique » ne prouve rien : l'avant d'un modèle, son origine et sa collision varient d'un `.nif` à l'autre. On mesure, puis on regarde.

## Boucle

1. Construire le plugin (`tools/build.ps1`) ou travailler sur `work/Data`.
2. `tools/scenery.ps1 -Cell <EditorID de la cellule>` (20 s environ). Objectif : **0 problème**. La salle est jugée dans chaque état des
   thèmes de décoration (château nu, chaque thème entier, chaque élément seul) ; `-ThemesOnly` ne juge que les pièces des thèmes.
3. Corriger la pose, pas le contrôle. Un signalement qui paraît faux se vérifie sur une image avant toute exception.
4. `tools/test.ps1`, qui rejoue le contrôle sur toutes les salles.

## Lire un signalement

| Message | Cause habituelle | Correction |
|---|---|---|
| nobody has looked at | Modèle jamais regardé | Le dessiner, puis ajouter sa ligne (ci-dessous) |
| shows its back | Avant supposé à tort | Tourner de 180° autour de z |
| hangs in the air | Mur en retrait de sa plinthe, ou arc qui dépasse | Mesurer le mur à cette hauteur, reculer la pièce |
| floats | Origine du modèle décalée, support retiré | Poser d'après les bornes du modèle, pas d'après son origine |
| hangs in the air: nothing of its own holds it | Pièce `Hung` qui ne touche rien de son élément tenu par le plafond | La rapprocher de sa chaîne, ou de la pièce `Ceiling` du même marqueur |
| out of reach | Obstacle, ou collision pleine d'un sol ou d'un mur | Regarder la colonne de collision des pièces de la salle |
| cannot be used | Modèle sans collision | Changer de modèle |

## Nouveau modèle

1. Écrire son chemin (`meshes\...\x.nif`) dans un fichier texte de `work/`.
2. `tools/scenery.ps1 -Sheet work\modeles.txt -Picture work\modeles.png`, puis regarder l'image.
3. Colonnes : vu depuis -Y, +X, +Y, -X, du dessus, du dessous, puis la collision. L'avant est l'axe de la colonne où l'on voit la face destinée au visiteur.
4. Ajouter la ligne dans `tools/scenery/models.json` (ordre alphabétique ; champs décrits dans `tools/scenery/README.md`). Un modèle d'un
   thème de décoration va dans `tools/scenery/models/<Thème>.json` (`Hunters`, `Imperial`, `Dwemer`), ceux de la salle d'exposition dans
   `tools/scenery/models/framework.json` : chaque auteur n'écrit que son fichier. Un même modèle dans deux fichiers doit y avoir la même ligne.
   Ce qui pend d'une autre pièce du même élément (os sur sa chaîne) prend la monture `Hung`.

## Pièges déjà rencontrés

- **Rotation du jeu** : z tourne dans le sens horaire vu du dessus. Matrice : `Rz(-z) * Ry(-y) * Rx(-x)`.
- **Origine décalée** : la porte `ImpDoorExtSingleSmallLoad01` est à 75 unités devant son origine et descend 36 unités dessous.
- **Collision pleine** : `DIntRCenter01` remplit toute sa case ; employer `BSC_HubFloor`.
- **Porte contre un mur du kit `DInt...`** : dos sur la partie lisse, pied sur le dessus de la plinthe (z 32). `ImpDoorExtSingleSmallLoad01` ne va que dans une `ImpExtDoorhole01`, jamais seule. Les poteaux de bannière de Lazz sont enfoncés de 19 unités dans le mur : poser le nôtre dos au mur.
- **Murs du kit `DIntR...`** : la partie lisse, de z 40 à 228, est en retrait de 32 unités sur la plinthe ; au-dessus, les arcs dépassent.
- **Sauvegardes** : une référence persistante garde son ancienne place. Lui lier un `XMarkerHeading` et le script `BSC_Fixture`, et déplacer les deux ensemble.

## Limites

Le contrôle ne juge que les pièces de nos plugins, et ne voit ni les chevauchements ni le bon goût : regarder un rendu ou le jeu avant de conclure.
