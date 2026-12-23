# Modifier la salle des collections : guide débutant

[English version](CREATION-KIT-GUIDE.md)

Il faut l'installation de [`SDK.md`](SDK.md#first-time-setup). Ferme le jeu avant d'ouvrir le Creation Kit.

## La règle à retenir

**Un seul plugin ouvert à la fois, et c'est lui le fichier actif.** Le fichier actif est celui qui reçoit tes modifications.

| Je veux déplacer... | À cocher et à rendre actif |
|---|---|
| les murs, lumières, tapis, plantes, la porte | `BetterSkystoneCastle.esp` |
| les canards et leurs bancs | `BetterSkystoneCastle-WorldOfDucky.esp` |
| une autre collection | son propre patch ([liste](mods/collections.md)) |

Ne rends jamais `BetterSkystoneCastle.esp` actif avec un patch chargé : déplacer un canard rendrait le plugin principal
dépendant du patch, et casserait les deux. Ne rends jamais `SkystoneCastle.esp` actif.

## Ouvrir la salle

1. Dans MO2, lance « Creation Kit (CKPE) ». Il doit démarrer `ckpe_loader.exe`, **pas `CreationKit.exe`** (MO2 : Outils >
   Exécutables). Nos plugins dépendent d'autres fichiers `.esp` : le Creation Kit simple peut les retirer à la sauvegarde, ce
   qui casse le plugin.
2. **File > Data** : double-clique le plugin pour le cocher, sélectionne-le, clique **Set as Active File**, puis OK. Ses maîtres se chargent tout seuls.
3. Accepte les avertissements : la plupart viennent des fichiers du jeu.
4. Dans **Cell View**, World Space `Interiors`, cherche `BSC_CollectionHall` et double-clique dessus.
5. La vue peut s'ouvrir sur du vide : la salle est loin de l'origine de sa cellule. Dans la liste à droite de Cell View,
   double-clique `BSC_GalleryEntrance` : la caméra y va (*).

## Déplacer les objets

Clique d'abord dans la fenêtre de rendu. Les touches sont celles de CKPE (`CreationKitPlatformExtended.toml`, `[Hotkeys]`).

| Action | Commande |
|---|---|
| Zoomer / tourner / glisser la caméra | molette / Maj + souris / bouton du milieu + souris (*) |
| Tout voir clairement (lumière forte) | A |
| Regarder la sélection de haut | T |
| Déplacer, tourner, redimensionner | E, W, 2, puis tirer les poignées (*) |
| Pareil, à l'ancienne | glisser ; Z + glisser pour monter ou descendre ; clic droit + glisser pour tourner ; S + glisser pour la taille (*) |
| Revenir à la simple sélection | R |
| Poser sur la surface en dessous | F |
| Dupliquer | Ctrl+D |
| Annuler | Ctrl+Z |
| Activer ou couper l'aimantation à la grille | Q |
| Cacher ou montrer les repères | M |
| Sauvegarder | Ctrl+S |

(*) Pas encore vérifié sur la version actuelle du Creation Kit. Corriger ce tableau après essai.

Un collectible et son moulage de verre sont deux références, au même endroit exactement : un clic n'en prend qu'une. Choisis
les deux dans la liste de Cell View, où leurs noms se suivent : clic sur `BSC_WOD_...`, puis Ctrl + clic sur `BSC_WOD_...Spot`
(*). Déplace-les ensuite ensemble.
Même règle pour le coffre d'une collection et son repère (`BSC_<TAG>_ChestSpot`) : le jeu remet le coffre sur le repère.

Une sauvegarde peut retenir la dernière place d'un objet. Pour juger un déplacement, charge une sauvegarde faite avant ta
première entrée dans la salle.

Duplique librement les meubles et la décoration. **Ne duplique pas et ne supprime pas un collectible, un coffre ou un
registre** : cache-le sous le sol ([pourquoi](mods/collections.md#how-it-works)).

## Sauvegarder

1. Ctrl+S dans le Creation Kit, puis ferme-le.
2. Dans le dépôt : `.\tools\sync.ps1`. Il convertit les plugins en texte et les contrôle.
3. Regarde `git diff` : un changement dans `MasterReferences` veut dire qu'une dépendance a été retirée ou ajoutée. Ne garde
   pas cette sauvegarde.
4. Lance le jeu et regarde.

## Si quelque chose cloche

- **Points d'exclamation rouges** : un modèle 3D est introuvable. Vérifie que le mod est activé dans MO2.
- **Un changement de lumière ou de couleur de la cellule ne se voit pas en jeu** : chaque patch contient une copie des
  réglages de la cellule et le dernier chargé gagne. Modifie les objets lumineux plutôt que l'éclairage de la cellule.
- **`sync.ps1` refuse le plugin** : le message nomme la liste ou l'enregistrement en cause. Annule la dernière modification
  dans le Creation Kit.
