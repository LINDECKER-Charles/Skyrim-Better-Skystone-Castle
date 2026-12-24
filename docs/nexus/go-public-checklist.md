# Go-public checklist

Nothing below is automatic: each step is a decision or action by the repository owner. Do not skip or reorder.

1. **Resolve every `?` in [`permissions.md`](permissions.md)** for the mods actually integrated at release time (author,
   Nexus id, quoted permissions, date checked). A mod with an unresolved `?` or an "ask" without an archived answer is
   required-only or dropped. Candidates not integrated may stay `candidate`.
   State on 2026-12-24: done for every mod that version 0.2.0 requires, patches or names.
2. **Decide what to do with git history.** Early commits contain machine-specific paths and personal load-order notes
   that [`CLAUDE.md`](../../CLAUDE.md) now forbids. Options: keep the history as is, rewrite it (for example with
   `git filter-repo`), or squash into a clean initial commit. This is the owner's call; record the decision (and the
   date) here before flipping visibility, because making the repository public exposes every past commit.
   State on 2026-12-23: the repository is public with its whole history, which was not rewritten.
3. **Final scrub and checks**: run `tools/check-repo.ps1`; grep tracked files for machine paths and personal
   data; confirm no `.esp .esl .bsa .pex .nif .dds` or third-party file is tracked.
4. **Flip the repository visibility** to public (GitHub: Settings > General > Danger Zone), then enable the security
   features described in [`SECURITY.md`](../../SECURITY.md).
5. **Publish on GitHub** (owner's call, 2026-12-23: the first version goes out there, and nowhere else yet): the steps are in
   [`WORKFLOW.md`](../WORKFLOW.md#release).
6. **Publish on Nexus**, with the values of [`page.md`](page.md) and the text of [`page.bbcode`](page.bbcode): create the page with a clear "requires Skystone Castle SE" notice, prominent credits for Lazz and
   each integrated mod's author, the requirements list, the works of [`CREDITS.md`](../CREDITS.md) with their licences, and the repository link. The page is a patch: no Skystone Castle file is attached.
7. **Optional: send the courtesy notice** to Lazz ([`permission-request-lazz.md`](permission-request-lazz.md)). It is not
   a gate; if he objects, comply and archive the exchange in this folder.
