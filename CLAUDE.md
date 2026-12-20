# Better Skystone Castle

Overhaul de la player home Skystone Castle SE (Lazz) : marchands, artisanat, stockage, collections, agrégation de mods.
Plugin `BetterSkystoneCastle.esp`, master `SkystoneCastle.esp`. Docs et fichiers publics en anglais.

## Règles

- **Frontière légale** : jamais `SkystoneCastle.esp`/`.bsa`, ni aucun fichier, asset ou script tiers dans le dépôt. Mod
  tiers = requis ou patché, jamais embarqué, sauf permission explicite. Chaque mod : page `docs/mods/` + ligne
  `docs/nexus/permissions.md`. Modèle patch (décision du 2026-12-20) : la publication ne dépend pas d'un accord de Lazz ;
  le message qui lui est destiné est une simple courtoisie.
- **`local/` = matériel non publiable** (archives téléchargées, extractions de BSA, fichiers d'autres auteurs) :
  gitignoré, seul `local/README.md` est versionné. Tout ce qu'on ne peut pas publier va là, jamais ailleurs dans le dépôt.
- **Spriggit = source de vérité** du plugin (`plugins/BetterSkystoneCastle/`). Les `.esp/.esl/.bsa/.pex` sont des
  produits de build (gitignorés). Lancer `tools/sync.ps1` avant de commiter un changement de plugin ; le YAML n'est pas
  stable à l'octet (`-0`/`0`, ordre de listes) : relire le diff par record.
- **Ne jamais modifier `SkystoneCastle.esp`** : overrides dans notre plugin ; CK « Set as active file » sur le nôtre.
- **Ne jamais toucher à l'instance MO2 principale du joueur ni à ses profils** : travailler uniquement dans l'instance MO2
  de dev séparée (profil `Default` de cette instance, qui n'active que notre mod `[dev]` et Skystone Castle SE). Ne pas
  éditer Skystone Castle SE depuis l'instance de dev (dossier partagé par jonction), ne lancer les exécutables (jeu, SKSE,
  CK, xEdit, LOOT) que depuis une seule instance MO2 à la fois. Ne jamais pointer l'overwrite MO2 vers le dépôt. Les scripts ne suppriment rien.
- Aucun chemin machine, profil MO2 ni load order personnel dans les fichiers versionnés : `local.settings.json` (ignoré).
- Toute affirmation sur un mod (permissions, compatibilité) doit être sourcée ; sinon la marquer `?` / non vérifiée.
- Après modification : `tools/check-repo.ps1` ; scripts PowerShell 5.1, `Set-StrictMode -Version Latest`.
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
