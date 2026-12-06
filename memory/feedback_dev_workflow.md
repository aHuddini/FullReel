---
name: Development workflow — implement, package, stand by, commit at the milestone
description: Owner's cycle for FullReel changes (mirrors UniPlaySong, 2026-11-26); commits happen at the "it works" milestone without being asked
type: feedback
---
Default cycle: **implement → run the 4-step build round without asking (`dotnet clean -c Release` →
`dotnet build -c Release` → `dotnet test tests/FullVid.Tests.csproj -c Release` → `scripts/package_extension.ps1`)
→ stand by for the owner's Playnite test → commit at the milestone.**

**Commit rule (owner, 2026-11-26, set on UPS and carried here):**
1. **Owner says a change works → commit it immediately, unasked,** with its docs in the same commit: CHANGELOG
   bullet, manifest line in the in-progress version entry on `dev`, README if user-visible.
2. **Before starting an unrelated change, commit the built-but-untested one on its own,** so two changes never
   share a commit. If testing then finds a problem, the fix is a follow-up commit.
3. **Still owner-gated, every time:** push, beta, and anything that reaches `main` (main is Playnite's live
   manifest feed). Commits are local until a push, so committing early costs nothing.
4. **Releases:** the owner's approval of the version's manifest entry authorises the whole release (CLAUDE.md
   "Release"), publish included. Only `ReleaseDate` may change without a new approval. Betas stay manual.

**Why:** waiting to be asked made the owner say "commit and update docs" after every confirmed fix, and let
unrelated changes pile up uncommitted in one working tree. (This replaced the older "only commit when asked" rule.)

**Anti-patterns:**
- "Build: 0 errors. Want me to package, or test on your end first?" ← WRONG. Run the full round and report.
- Waiting for "commit this" after the owner already said it works ← WRONG. Commit.
- Pushing or cutting a beta because a commit was made ← WRONG. Owner-gated.
- `rm -rf src/bin src/obj && dotnet build` ← WRONG. Use `dotnet clean -c Release`.
