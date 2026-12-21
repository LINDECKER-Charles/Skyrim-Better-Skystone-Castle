# Better Skystone Castle

Overhaul de la player home Skystone Castle SE (Lazz) : marchands, artisanat, stockage, collections, agrégation de mods.
Plugin `BetterSkystoneCastle.esp`, master `SkystoneCastle.esp`, plus un patch `BetterSkystoneCastle-<Mod>.esp` par mod de collection. Docs et fichiers publics en anglais.

## Règles

- **Frontière légale** : jamais `SkystoneCastle.esp`/`.bsa`, ni aucun fichier, asset ou script tiers dans le dépôt. Mod
  tiers = requis ou patché, jamais embarqué, sauf permission explicite. Chaque mod : page `docs/mods/` + ligne
  `docs/nexus/permissions.md`. Modèle patch (décision du 2026-12-20) : la publication ne dépend pas d'un accord de Lazz ;
  le message qui lui est destiné est une simple courtoisie.
- **`local/` = matériel non publiable** (archives téléchargées, extractions de BSA, fichiers d'autres auteurs) :
  gitignoré, seul `local/README.md` est versionné. Tout ce qu'on ne peut pas publier va là, jamais ailleurs dans le dépôt.
- **Spriggit = source de vérité** du plugin (`plugins/<plugin>/`). Les `.esp/.esl/.bsa/.pex` sont des
  produits de build (gitignorés). Lancer `tools/sync.ps1` avant de commiter un changement de plugin ; le YAML n'est pas
  stable à l'octet (`-0`/`0`, ordre de listes) : relire le diff par record.
- **Ne jamais modifier `SkystoneCastle.esp`** : overrides dans notre plugin ; CK « Set as active file » sur le nôtre.
- **Travail dans l'instance MO2 principale du joueur** (décision du 2026-12-21, remplace l'instance de dev séparée). Le projet n'y
  ajoute que le dossier `Better Skystone Castle [dev]`, une jonction vers `work/Data`. Ne jamais
  fermer MO2 ou le jeu à sa place. N'écrire dans ses profils (`modlist.txt`, `plugins.txt`, `loadorder.txt`) qu'à sa demande
  explicite : jeu fermé, copie des sauvegardes et du profil d'abord, puis `ModOrganizer.exe refresh`. Ne jamais pointer
  l'overwrite MO2 vers le dépôt. Les scripts ne suppriment rien.
- **Un patch léger par mod de collection** (`docs/mods/collections.md`) : le plugin principal ne dépend d'aucun d'eux. Listes
  `_Items`/`_Pieces` toujours alignées. Le joueur retravaille la salle dans le Creation Kit : ne jamais régénérer ni écraser
  un plugin de `work/Data` sans avoir vérifié qu'il est synchronisé dans `plugins/`.
- Aucun chemin machine, profil MO2 ni load order personnel dans les fichiers versionnés : `local.settings.json` (ignoré).
- Toute affirmation sur un mod (permissions, compatibilité) doit être sourcée ; sinon la marquer `?` / non vérifiée.
- Après modification : `tools/test.ps1` (build dans `work/test`, jamais dans `work/Data`) ; nouvelle règle d'audit = un test qui la casse ; scripts PowerShell 5.1, `Set-StrictMode -Version Latest`.
- **Objet posé ou déplacé = orientation vérifiée** : `tools/scenery.ps1 -Cell <cellule>` à 0 problème avant tout commit de plugin. Jamais
  d'avant deviné : dessiner le modèle, puis ajouter sa ligne à `tools/scenery/models.json`. Méthode : skill `verifier-orientation`.
- Commits locaux, pas de push sans demande.

## commit

Carte `chemin → scope` (Conventional Commits en français). Les tests prennent le scope du code testé.

| Chemin | Scope |
|---|---|
| `plugins/**` | `plugin` |
| `scripts/**` | `papyrus` |
| `assets/**` | `assets` |
| `tools/**` | `tools` |
| `docs/research/**` | `docs(recherche)` |
| `docs/nexus/**` | `docs(nexus)` |
| `docs/mods/**` | `docs(mods)` |
| `docs/ROADMAP.md` | `docs(roadmap)` |
| `README*.md`, `SECURITY.md`, `CLAUDE.md`, `.github/*.md`, autres `docs/**` | `docs` |
| `.github/workflows/**`, `.github/dependabot.yml` | `ci` (sans scope) |
| `.gitignore`, `.gitattributes`, `LICENSE`, `local.settings.example.json`, `.github/ISSUE_TEMPLATE/**`, `.github/pull_request_template.md` | `chore` (sans scope) |
