# CLAUDE.local.md — Colony Manager Redux

A mod that assigns managerial tasks (hunting, forestry, livestock, production, etc.) to a colonist with the manager work type. Its manager jobs and tabs are Def-based, so third-party mods can add their own; the documentation those mod authors read is the GitHub wiki.

## Pinning new settings in tests

A change that adds a setting must also pin it in the test scenes, so no test runs with whatever the persisted config holds. `ManagerScene`'s constructor gives jobs fresh `ManagerSettings`/`ManagerDefaultSettings` instances and sets each global `Settings` value job code reads to its value on a freshly constructed `Settings`: a new field on a `ManagerSettings`/`ManagerDefaultSettings` subclass is covered by that, but a new global `Settings` value job code reads needs its own `Set` there, plus a case in `ManagerSceneTests`.

## Seeding new jobs from default settings

Every public field of a built-in job's default settings class (`ManagerDefaultSettings_*`, Livestock's `PawnKindSettings`) must be listed in that job's static `DefaultSeeds` (`ManagerJob_*.DefaultSeeds`), as a `.Seed(...)` that `PostMake` applies or as a `.Custom(...)` that the job applies itself; `DefaultSeedsTests` fails otherwise.

## Keeping the wiki up to date

The wiki is a separate git repo, cloned as the sibling directory `../colony-manager-redux.wiki` (`git@github.com:ilyvion/colony-manager-redux.wiki.git`; clone it there if it's missing). `Adding-a-custom-manager-feature.md` covers `ManagerDef` and its fields, and each base class a custom manager feature subclasses has its own page, named after the class (e.g. `ManagerJob.md`, `ManagerSettings.md`, `ManagerDefaultSettings.md`, `ManagerTab.md`).

Whenever a change adds, changes or removes something mod authors use to build a custom manager feature (a `ManagerDef` field, a job or manager comp, or a public/protected member of one of those base classes, or a change to how one behaves), update the wiki in the same task:

- New feature: document it on the relevant page in the style of the existing content (what it does, and an XML or C# example where one helps); a new extension point gets its own page, linked from `Adding-a-custom-manager-feature.md`.
- Changed feature: update its description and examples to match.
- Removed feature: remove it from its page, or delete the page if nothing is left on it.

Don't commit wiki changes on your own. When the user asks to commit, include the wiki changes made in this session in the same `commit.sh` call (it makes one commit per repository). Push the wiki only when asked.
