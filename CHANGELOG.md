# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.31.1] - 2027-01-01

### Fixed

- Adding a mod with exactly one new work type to a save that already had the 'trade' work type no longer mixes up the colonists' work priorities. Saves made with version 0.26.1 or later were taken for older ones without 'trade', so everyone's 'trade' priority was turned off, and every work type after it got the priority of the one before it. If you already saved a game after this happened, use the new 'Repair priorities mixed up by an added mod' button in the mod settings (shown while a game is loaded). Use it only once, and only on such a save.

## [0.31.0] - 2026-12-30

### Changed

- The list of available recipes in the Production tab now shows each recipe's icon, the same one as in a work table's 'Add bill' menu. Recipes without an icon there, such as 'Make any stone blocks', show one of the things they can make.

### Fixed

- Foraging jobs now remember that 'Synchronize threshold' is turned off. It was turned back on when you loaded a save, and in exported jobs and job templates.
- Hunting, forestry, foraging and mining jobs now keep their own choice of whether to list only what is on the map. It could change when you loaded a save, imported a job or applied a job template after changing the 'New jobs should be resource locked' mod setting. Jobs saved before this update can still follow the setting the first time you load them.
- Mining jobs now remember, when you load a save, that you last changed the threshold filter and not the allowed list. With 'Synchronize threshold' on, turning on 'Deconstruct buildings' after loading didn't allow the buildings that contain the resources in the filter.
- Changing the 'Default update interval' mod setting now only affects new jobs. It also changed the interval of jobs made since you last loaded a save, if you hadn't chosen an interval for them.
- The Production tab no longer lists the same workbench more than once for a recipe. 'Make tribalwear', for example, named both tailor benches twice, and was listed twice under each of them with 'Group by workbench' on.

## [0.30.0] - 2026-12-27

### Dependencies

- ilyvion's Laboratory: v0.35.0

> [!IMPORTANT]  
> This release requires an update to ilyvion's Laboratory!

### Added

- Threshold targets can now scale with the colony, so they grow and shrink as it does. In a job's threshold details, set the target to 'Per colonist', 'Per tamed animal', 'Per bed' or, with Odyssey, 'Per colonist on the gravship', then type an exact amount (decimals allowed) and a base amount to add. Per colonist, choose whether prisoners, hosted guests or both count as well; slaves count as colonists. Per tamed animal, count all of them, those of a diet such as herbivores, or one kind of animal, so a hay target can follow the herd. Per bed, choose which beds count: colonist, prisoner, slave, medical and animal beds and cribs; a double bed counts twice. The slider then sets the amount per unit, and the label above it shows how the target is calculated, such as '< 115 (15 × 7 colonists (=105) + 10)'. Production jobs that maintain stock have these settings under their slider. Scaled targets are kept in saved games and in job templates. Other mods can add their own things to scale targets with.
- The default target new jobs start with, in the mod settings' Shared tab, can now scale with the colony too, such as 8 per colonist plus 10, with the same choices as a job's own target. Hunting, forestry, foraging and mining can each have a default target of their own in the Job Defaults tab, used instead of the shared one for new jobs of that type. Your current default target is kept.
- Production now has a page in the Job Defaults tab. It can give new Production jobs a default target of their own instead of the shared one, and can give specific recipes their own default targets. A new job starts with its recipe's target; switching an existing job to another recipe keeps the job's target.
- The Logs settings have a 'Show logs with no work done' checkbox. Turn it off to hide the logs of manager jobs that had nothing to do.

### Changed

- For mod authors: ColonyManagerRedux.HotSwappableAttribute is obsolete and will be removed in 0.35.0. Mods that use it keep working until then. Declare an attribute with that name in your own mod instead; HotSwap finds it by name.

### Fixed

- Livestock job logs now name a culled animal the right way around, such as 'adult female Muffalo' instead of 'Muffalo adult female'.
- Hunting, foraging, forestry and mining jobs keep working when you load a save after removing a mod whose animals, plants, minerals or buildings they allowed. The missing ones are dropped from the job, its other choices are kept, and a warning in the log names the job and what it lost. Saves already affected by this are repaired when loaded.
- Production jobs keep working when you load a save after removing a mod whose items they allowed as ingredients. The missing ones are dropped from the job, its other choices are kept, and a warning in the log names the job and what it lost. Saves already affected by this are repaired when loaded.
- A Production job whose recipe came from a removed mod is still removed when you load the save, but the log now names the job and the missing recipe, and no longer asks you to report it. Jobs that were linked to it lose the link. Applying a job template also logs which jobs it leaves out for this reason, and the import window shows the reason in the job's tooltip.
- Managers no longer get stuck on a Livestock job whose animal came from a removed mod, which kept them from working on any other job. They skip it, and only the alert for jobs with errors reports it.
- A Livestock job whose animal came from a removed mod now remembers the animal when you save the game again, export the job or save it in a template, so it works again once you add the mod back. Jobs that already lost their animal this way can't be repaired.
- A Livestock job that trained animals in something from a removed mod now loads without errors. The missing training is dropped, the job's other training is kept, and a warning in the log names the job and what it lost.
- Mod settings for things from a mod that isn't active are now kept, so switching between mod lists no longer loses them. This covers the Livestock defaults of specific animals and their training, and Production's default targets of recipes and reserved stock. They're hidden while the mod is inactive, no longer cause errors in the log, and are back once the mod is active again.
- Applying a job template no longer stops at a job from a removed mod. The template's other jobs are added, and a message says how many were left out. This also covers the default template, importing a job save and jobs a gravship carries.
- Loading a save with manager jobs from a removed mod no longer logs errors that ask you to report them, and no longer keeps a broken job in the list. A warning in the log names what is missing.
- The import window no longer imports jobs it shows as having an error.
- Trading jobs now keep sell and buy entries for items and categories from a removed mod. Such an entry shows the saved name of what it was for instead of '?', with a warning that it trades nothing, and works again once you add the mod back. This also covers exported jobs, templates and jobs a gravship carries. Entries that already show '?' can't be recovered, and can be deleted.
- Loading a save after removing a mod no longer logs errors about its items in the Trading tab's stock graph or its buildings in the Power tab's graph.
- Loading a save after removing a mod no longer logs errors about what is left of it in job thresholds, job history graphs, the Overview tab's hidden job types, managers disabled in the mod settings, manager tabs, unfinished manager work and Animal Genetics' gene weights.
- Threshold filters no longer keep an empty entry for each item or special filter from a removed mod. A warning in the log names the job and what it lost. Saves already affected by this are repaired when loaded.
- The Logs tab no longer breaks when it has a log of a job whose manager came from a removed mod. The log is kept with a general icon, and has its own icon and name again once you add the mod back.
- Job types you've hidden in the Overview tab and managers you've disabled in the mod settings are now remembered while the mod they came from isn't active.
- A job's history graph no longer mixes up its lines after you remove a mod that added one to it.
- The label of the slider for how many logs to keep, in the Logs settings, no longer has its words in the wrong order.
- The Livestock job's texts about an animal that isn't loaded, and the 'Female' and 'Male' headers of its tables, can now be translated. The texts about a missing animal also explain the problem more clearly.
- A job's history graph keeps each line's own values, and keeps recording, after an update or another mod adds lines to it or changes their order.
- A Livestock job whose animal came from a removed mod no longer says that it was suspended because of an exception. Its tab and its tooltip in job lists now only explain that the animal is missing.
- A job's history graph works again, starting out empty, when an update or another mod gave that kind of job a history after your save was made, or when its saved history can't be read.
- The Power tab's graphs and the Trading tab's stock graph work again when a save has no history for them, or one that can't be read. What can't be read starts out empty.
- The target line in history graphs no longer changes one entry too early once a graph has filled up its period.
- The alert for manager jobs with errors no longer says that a Livestock job whose animal came from a removed mod was suspended, or asks you to report it. It now lists such jobs separately, as jobs that can't be worked on until their problem is solved. Livestock jobs now take one line each.

## [0.29.0] - 2026-12-23

### Dependencies

- ilyvion's Laboratory: v0.32.0

> [!IMPORTANT]  
> This release requires an update to ilyvion's Laboratory!

### Added

- Jobs with a threshold can be set to 'No threshold', which keeps them active no matter how much you have in stock, until you suspend them. Choose it from the comparison menu in the threshold details on the Hunting, Forestry, Foraging and Mining tabs and for Production jobs that consume surplus, or with the 'No threshold' toggle for Production jobs that maintain stock.
- For mod authors: jobs using Trigger_Threshold's AllOps or AccumulationOnlyOps now also offer 'No threshold'. See the wiki's ManagerJob page.
- Colony Manager now explains itself through the game's learning helper. New lessons cover what the mod does, setting up a job, getting it managed, thresholds, job priorities and each of the manager tabs. They show up when they become relevant and highlight the parts of the screen they talk about. You can also read them at any time from the learning helper's full list, and turning off the learning helper turns them off too.
- For mod authors: a manager tab can have a learning helper lesson of its own, set with ManagerDef's managerTabConceptDef. See the wiki's Learning-helper-lessons page.
- Hunting jobs can mark their animals for [Kill For Me](https://steamcommunity.com/sharedfiles/filedetails/?id=1629854111)'s animal packs instead of for your hunters, with the new 'Use Kill For Me' setting shown when that mod is active. Each job has its own setting, so one job can have dangerous animals hunted while another sends your packs after the harmless ones. The default for new jobs is on the Hunting page of the 'Job Defaults' settings tab. Implements [#7](https://github.com/ilyvion/colony-manager-redux/issues/7).
- Managers no longer keep working on a job that never finishes. After 12 in-game hours of work on one job, not counting breaks, they stop and go on to the next one, and the stopped job is tried again on its next update. If it takes too long twice in a row, it's suspended and tells you why. You can change the limit, or turn it off, with the new 'Time limit for working on a job' setting on the 'Shared' settings tab.
- For mod authors: interrupted work is continued, and the time limit applies, for every manager job, including those from other mods. If your job has settings it doesn't export, list them in ManagerJob.SettingsLeftOutOfExport. To let a job continue after loading a save too, implement IExposable on its work data. See the wiki's ManagerJob page.
- Thresholds that allow buildings, such as furniture or sculptures, have a new 'Count installed buildings' setting. Turn it on to count the buildings you've installed on the map as well as the packed ones, or off to count only packed ones. It's off for new jobs, and you can change that default on the 'Shared' settings tab. Existing jobs with 'Count all on map' on, which already counted installed buildings, start with it on.
- For mod authors: Trigger_Threshold.CountInstalledBuildings tells whether a job's threshold counts installed buildings, and Utilities.CountProducts, TryCountProducts and CountProductsCoroutine have overloads that take it. See the wiki's ManagerJob page.

### Changed

- Interrupting a manager no longer throws away the work done so far. Whether the colonist left to eat or sleep, was drafted or fled, or an AI manager lost power, the next colonist or AI manager to manage on that map continues where the work stopped. The job starts over if you change its settings or force an update in the meantime, or if nobody continues it within a day. It also starts over after loading a save, except for a Hunting, Forestry, Foraging, Mining, Production or Livestock job whose manager had already worked out what to do: it continues from there.

### Fixed

- Forestry jobs set to clear areas no longer take a very long time to finish when the area is large, such as the whole home area. The time now depends on how many of the plants you've allowed are in the area, not on the area's size. Fixes [#23](https://github.com/ilyvion/colony-manager-redux/issues/23).
- The Power tab no longer shows production as consumption, or fails to draw its contents, when the buildings of one type produce more than about 2.1 GW together, as is possible with some mods' generators. Such values are now shown as 2.1 GW.
- Colonists managing at a manager station now take breaks to eat and sleep instead of working until they starve or collapse. Colonists you ordered to manage hold out longer, until they're urgently hungry or very tired.
- Jobs no longer act on decisions that stopped applying while a manager was working on them. For example, they could mark an animal that had been tamed, a harvested plant that had yet to regrow or a chunk that was already stored, unforbid a corpse that had started rotting, or queue a sterilization for an animal that was already sterilized.
- Livestock jobs no longer log an error when you mark an animal yourself just before the job does.
- Deleting or suspending a job while a manager is working on it now stops the work right away. Previously, the manager would finish the job anyway, which could leave behind orders, such as hunting or harvesting designations, that no job was in charge of. The manager moves on to the next job that is due, if there is one.
- The progress bar of a colonist managing at a manager station no longer stops at 95% while the job's changes are being carried out, and the colonist now keeps gaining Intellectual experience during that time.
- Hunting, Forestry, Foraging and Mining jobs no longer leave their designations behind when they reach their target but the manager is interrupted before removing them. Previously, colonists kept working on those designations, taking your stock past the target.
- Mining jobs that control deep drills no longer fail with an error when one of the drills has been uninstalled.
- Mining jobs no longer report switching the same deep drill on or off every time they run while it is still waiting for a colonist to flick it.
- Manager logs that mention rocks or stone chunks no longer cause errors when loading a save, and clicking such an entry still takes you to the right place.
- Mining jobs set to 'Check explicitly for safe roof supports' no longer mark all the rocks holding up the same roof for mining, which could make the roof collapse once they were mined. Rocks already marked for mining no longer count as support, and buildings that hold up a roof are now checked before they're marked for deconstruction too.
- Production jobs no longer set, and log that they updated, the allowed ingredients of the same bills again after every save. This affected recipes with fixed ingredients, such as components.
- Thresholds now count packed buildings, such as furniture waiting to be installed, as the building they contain, including its quality and hit points. Previously, they were only counted if the threshold allowed everything, which also logged an error about MinifiedThing.
- Thresholds that count a single stockpile no longer count a building installed in it once for every cell it covers.
- Production jobs with a reserve on an ingredient that is a building, as some mods' recipes may have, no longer count installed buildings toward the reserve. Bills can only use packed ones, so they could use up more of those than the reserve allows.

## [0.28.1] - 2026-12-21

### Fixed

- The threshold tooltip of a Production job that maintains stock no longer says to click for threshold details, which aren't available for those jobs.
- Switching a Production job from maintaining stock to consuming surplus now makes its existing bills repeat forever. They kept their old repeat count and stopped once it ran out.
- Trading jobs can now be exported and saved in templates, so your sell and buy entries and other trading settings can be brought to other saves. If the map you import into already has trade entries, they're kept, and only entries for things or categories it doesn't trade yet are added.
- Exported Livestock jobs and templates now include their training settings: which skills to train, and options such as training young animals and the training limit. They were left out, so imported jobs had all training turned off. Exports and templates saved before this update don't contain these settings, so save them again to include them.

## [0.28.0] - 2026-12-21

### Added

- Integration with TD Enhancement Pack - Continued: areas it marks as 'not for colonists' or 'not for animals' are hidden from the manager's matching area pickers while its 'area for types' setting is on.
- For mod authors: area filters (AreaFilterDef) can hide areas from the manager's area pickers, depending on who the area is for. See the wiki's AreaFilter page.
- For mod authors: UpdateInterval can take a function for its label, called each time the label is read, so a translated label follows the player's language. See the wiki's ManagerJob page.
- Livestock jobs that butcher their excess animals have a new 'Meat' section with a meat target, counting stored meat (you choose which kinds) plus the meat expected from their corpses and from animals marked for slaughter. 'Only butcher when low on meat' lets the herd grow past its target counts while there's enough meat; 'Also butcher for meat' also butchers animals below the target counts while meat is low, down to per-age/sex minimum counts. The Livestock manager settings have matching defaults for new jobs, for all animals or per animal.
- A 'Copy as CSV' option in the history graph's options menu, which copies the values of the period shown to the clipboard for use in a spreadsheet. The Power tab's graphs have it too.
- A 'Purge manager history' button at the bottom of the Logs tab clears the history graphs of every job on the map at once, after asking for confirmation.
- A 'Copy' button next to 'Delete' on the Hunting, Forestry, Foraging, Mining and Production tabs starts a new job with the selected job's settings. Areas are kept, but the job's history, priority and designations aren't.
- With AAAA evacuation turned on, a job now logs when AAAA danger mode starts and ends, listing the areas it moved and any left as they are for lack of a safe version.
- AAAA integration: the Job Defaults tab now has an 'AAAA evacuation' section for each job type with area settings, setting which areas new jobs use AAAA evacuation for.
- AAAA integration: Forestry and Livestock jobs get a 'Use AAAA evacuation for all areas' toggle that turns evacuation on or off at once for every area the job currently shows a toggle for.
- For mod authors: job comps can have default settings of their own, shown in the Job Defaults tab and applied to new jobs. See the wiki's ManagerJobCompDefaultSettings page.
- For mod authors: the AAAA integration's job comp fields have showIfFieldWithName and showIfFieldValue settings, showing an area's evacuation toggle only while a job field has a given value, such as a job type. See the wiki's AAAA integration page.
- For mod authors: the AAAA integration's hideIfFieldWithNameIsFalse and hideIfFieldWithNameIsTrue settings can also name a bool property of the job. See the wiki's AAAA integration page.
- Animal Genetics integration: the Livestock page of the Job Defaults tab can set whether new Livestock jobs use Animal Genetics for taming and culling, and the gene bias they start with.
- A 'Mod integrations' section in the mod settings' Shared tab lists each supported mod, with a button that opens its Steam Workshop page, whether it's installed and active, and any problems loading its integration.
- The Animal Genetics gene bias sliders show each gene's weight as a percentage, and a 'Reset to equal weights' button sets every gene back to the same weight.
- Livestock jobs have a new 'Trade' culling strategy. It marks excess animals for trade, and the Trading manager sells exactly those to any visiting or orbital trader that buys them, wherever they are on the map and without needing a sell entry. The map's Trading job is created if it doesn't exist yet.

### Changed

- AAAA integration: each Forestry area and the Livestock taming area now have their own evacuation toggle label, naming the area they're for.
- AAAA integration: danger mode no longer moves the areas of settings a job currently doesn't use, such as a Livestock job's milking area while 'Send to milking area' is off, or the restriction areas of animals that can't be restricted.
- The gravship's manager database now takes up a single cell instead of 2x2, and has a new graphic. Databases you've already built shrink to one cell.
- The 'simple managing desk' research, which unlocks the basic manager desk, is now medieval instead of industrial, so it fits medieval modlists. Tribal colonies that haven't finished it yet also research it faster. Research you've already done in existing saves is unaffected.
- The silver balance graph on the Trading tab no longer adds 'silver' after every number.
- The tooltips of the reorder arrows on the Trading tab's Sell and Buy lists now explain that entries higher in the list are traded first when there isn't enough silver for everything.
- The alert about a missing manager workspace now names what your colony can build, based on its research, such as 'Need managing spot'. An AI manager is only mentioned, there and in the 'Need manager' alert, once it's researched. Clicking the workspace alert selects the AI manager only if there's an AI persona core on the map.

### Fixed

- After loading a save, the Power job could show too few (or 0) producers, consumers and batteries until its next run.
- The Production tab no longer shows an empty Ingredients section for recipes whose ingredients are all fixed, such as 'Make component'; it shows a short note instead.
- The Livestock tab's 'Culling exceptions' section is no longer an empty box while culling is set to 'None'; it now says why the exceptions are disabled.
- Update interval labels now follow a change of language in the game's options without a restart.
- New Livestock jobs now start with the milkable and shearable culling exceptions set in the Livestock manager's default settings.
- On a new install, the Livestock job defaults use 'Butcher' as their culling strategy, as they do for existing settings, instead of 'None'.
- AAAA integration: Livestock jobs for animals that can't be restricted to an area, like cows, no longer show AAAA evacuation toggles for their area restrictions.
- A job that was suspended because of an error still shows that error after saving and loading the game, including in the alert for jobs suspended by an error.
- Changing a Livestock job's culling strategy left the animals it had already marked to still be slaughtered or released. Marks from the previous strategy are now removed the next time a manager works the job, and excess animals are marked for the new strategy if there is one.
- Changing a Livestock job's culling strategy from 'Sterilize' to something else now cancels the sterilization surgeries the job had queued. The job no longer cancels sterilization surgeries you queued yourself. Surgeries queued before this update count as your own, so cancel those by hand if you don't want them.
- Turning off 'Auto-designate animals to be tamed' on a Livestock job left the animals it had already marked to still be tamed. Those marks are now removed the next time a manager works the job, and taming marks you place yourself while the option is off are left alone. In existing saves, jobs with the option off remove all taming marks on their kind of animal once, including your own; place those again if needed.
- Deleting a Livestock job that sterilizes its excess animals now cancels the sterilization surgeries it had queued. Surgeries you queued yourself are kept.
- After loading a save, a job could mistake another mark on the same animal, plant or item, such as a slaughter mark you placed yourself, for its own, and later remove it. Jobs now keep track of only their own marks.
- After loading a save, a Mining job no longer recognised the mining marks it had placed unless 'Take ownership of other mining designations' was on, so it didn't count them toward its target and left them behind when it was finished or deleted.

## [0.27.0] - 2026-12-20

### Added

- The job lists of the Hunting, Forestry, Foraging, Mining, Production, Livestock and Logs tabs have a search box, to find a job by the text shown for it in the list.
- Each tab of the mod settings has a button to reset that tab's settings to their defaults, and a 'Reset all settings' button resets every tab at once. The Job Defaults tab can reset the selected job type or all job types. Each reset asks for confirmation first.
- For mod authors: Utilities.DrawToggleDefList has an overload whose drawExtraIcons returns the x of the leftmost icon it drew, so each row's label ends before those icons.

### Changed

- Managing now trains a manager's Intellectual skill at the game's standard learning rate, slightly slower than before.
- For mod authors: in the AAAA integration's job comp, a jobAreaFieldName, hideIfFieldWithNameIsFalse or hideIfFieldWithNameIsTrue that isn't a field on the ManagerDef's job class, or whose field has the wrong type, is now reported as a config error at startup instead of causing errors in game. The config errors for a missing or duplicate scribeLabelPrefix now name that field correctly.
- Jobs whose target count is limited to one stockpile count it faster, especially on maps with many items.
- For mod authors: Trigger_Threshold.StockpileRef is obsolete and will be removed in a future version. Set Trigger_Threshold.Stockpile instead, which also updates the trigger's count.
- Faster: the Hunting tab's animal list, the Livestock tab's animal list with Ideology, the job tabs showing Allowed Area Automatic Adapter (AAAA) evacuation settings, and the Power job's count of powered buildings and batteries.
- If a game update changes the bill buttons that a Production job hides on the bills it manages, an error naming the affected buttons is now logged, rather than those buttons silently showing again.

### Fixed

- In the Hunting tab's animal tooltips, a butchering yield that only males give (from modded animals) showed the female name (or nothing) instead of the male name.
- A Hunting job's list of designated animals showed each animal's meat yield, even when the job hunts for leather. It now shows the yield of the resource the job targets, and no longer causes an error for (modded) animals that don't give that resource.
- A Production job no longer adds a bill to a workbench that was deconstructed or moved since the job last checked, and no longer changes a bill you deleted in the meantime. Its log entries now list every change it makes to its bills (removed, suspended, resumed, repeat count, skill range, ingredient radius, storage and allowed ingredients), not just the bills it adds.
- Saving a job template or an export file no longer fails because one job (for example from another mod) causes an error while being prepared for export; the error is logged and the other jobs are still saved. If saving does fail, any existing file with that name is kept as it was, rather than being replaced with a broken, half-written file.
- On RimWorld 1.6 and 1.7, the error details of a job that stopped because of an error (shown in its tab and in the job list tooltips) caused another error instead of showing what went wrong.
- The 'Copy to clipboard' button above a job's error details, and the message shown after clicking it, couldn't be translated.
- In the Overview and Logs tabs, the tooltip of a disabled manager's icon had no space between the manager's name and the reason it is disabled.
- Fixed spelling mistakes in the descriptions of the manager desks and the AI manager, and in the tooltip of the Livestock tab's AAAA evacuation setting for the trained area.
- With Allowed Area Automatic Adapter (AAAA), if an error interrupted putting a job's areas back after danger mode, the job could be left with only some of its areas. It now stays on its safe areas and tries again the next time danger mode ends.
- With Animal Genetics, showing the Livestock tab's gene bias section made the text drawn after it in the tab use the tiny font.
- A default template set or cleared from the Import/Export tab is now saved straight away, instead of being lost on restart unless you reopened the mod settings.
- When a Trading job's Auto-trade falls through (the colony or trader can't pay, or the game refuses the trade, such as an organ trade the negotiator's ideoligion forbids), a message and a manager log entry now say why, instead of the trader being silently skipped.
- Custom update intervals no longer accept zero or an interval already on the list; such entries already in your settings are removed. Deleting a custom interval no longer switches the jobs using it, or a default interval set to it, to another interval.
- Deleting a job whose clean-up of its designations causes an error (for example a job from another mod) now still deletes it; the error is logged.
- Deleting an area while a job (for example one from another mod) causes an error reacting to it no longer stops the other jobs from letting go of that area, and no longer interrupts the game's own handling of the deletion; the error is logged.
- A job from another mod whose history graph is missing a value no longer fills the log with the same warning on every history update; the warning is logged once per job type, value and graph line.
- The manager tabs no longer stutter every few seconds while showing many jobs with a target count; the shown counts are now updated in the background. A count still updates right away when you change what a job counts.
- Choosing a different stockpile for a job's target count now updates its count, and whether the job works, right away, even while paused.
- The Overview tab's search now matches the text shown under each job's name (such as a Production job's mode or a Trading job's status), instead of a hidden list where, for example, 'none' matched every Power and Trading job.
- The 'Need manager workspace or AI manager' alert's tooltip said 'None have not been researched yet' when no manager workspace had been researched; it now says 'None have been researched yet'.
- After removing a mod that adds a manager feature of its own, the game no longer logs errors about that feature's mod settings every time it starts.
- With Allowed Area Automatic Adapter (AAAA), a job from another mod whose number of areas changed during danger mode (for example after loading a save made during danger mode with a newer version of that mod) no longer causes an error and keeps some of its safe areas when danger mode ends. The areas it still has are put back, and a warning is logged.
- Landing a gravship: unused automatically created jobs (such as an untouched Power job) no longer trigger the job conflict question, delete the map's jobs, or show up in the conflict dialog, which now counts only conflicting jobs. 'Keep both' replaces such a job on the map with the gravship's job of the same type, as 'Merge jobs' does.
- Allowing an animal that yields no meat or leather (such as Odyssey's small birds) in a Hunting job for that resource no longer throws an error in the manager window. The animal list now marks animals that yield none of the job's target resource.
- The Hunting page of the Job Defaults settings tab no longer shows the 'Default threshold settings' header twice; all its threshold settings now sit in one section.
- Long names in the Hunting tab's animal list and the Production tab's ingredient list no longer run under the icons at the right of their row. A name that doesn't fit is cut short, with the full name in its tooltip.

## [0.26.1] - 2026-12-17

### Fixed

- Loading a save made with an earlier version mixed up the colonists' work priorities: from the 'manage' work type onwards, including work types added by mods loaded after this one, every work type got the priority of the one after it. Such saves now load with every priority on its own work type, and the new 'trade' work type turned off. If you already loaded such a save with 0.26.0 and saved it again, the mod settings now have a 'Repair work priorities' button (shown while a game is loaded) that puts them back. Use it only once, and only on such a save.

## [0.26.0] - 2026-12-17

### Added

- A new Trading manager job automatically buys and sells goods with visiting caravans and orbital traders. On its Sell and Buy tabs, add entries for a specific thing or a whole category, each with a 'sell over' or 'buy under' amount, and reorder them to set selling or spending priority. Entries for items with quality or hit points can be limited to a range of each, much like a stockpile, so you can, for example, sell poor, tattered dusters while buying good, new ones. A thing or category can have several entries with different ranges. Conflicting or overlapping entries are flagged. Selling and buying happen in the same trade, so what you sell can help pay for what you buy. Choose between Auto-trade, which trades automatically and tells you what was traded, and Pre-trade, which opens the trade dialog pre-filled for you to review, and set a reserve of silver that auto-buying won't dip below. A colonist with the new trading work type goes to the trader, or to the comms console for orbital traders, to negotiate, and only traders that deal in something your entries cover are approached. The job can be restricted to an area, and never sells forbidden items or installed buildings or spends forbidden silver. The Trading tab tracks silver and the stock of traded items over time, and completed trades are recorded in the manager log.
- The Trading job works with Realistic Orbital Trade: an orbital auto-trade becomes a regular agreement whose goods are exchanged by shuttle, and goods already agreed on aren't traded for again while they wait to be delivered. Goods and silver promised to a trader aren't sold or spent in other trades before its shuttle collects them.
- A new 'Manager jobs suspended by an error' alert lists the jobs on any of your home maps that were suspended because they ran into an error, so they no longer stop working without notice. Clicking it opens the affected job's tab, cycling through them if there are several. It can be turned off in the mod's alert settings.
- The animal, plant, tree, mineral and building lists on the Hunting, Foraging, Forestry and Mining tabs now have a search box, so you can find an entry by name in a long list.

### Changed

- The Delete button in the job tabs now asks for confirmation before deleting a job. Shift-click it to delete right away.
- The manager alerts now check every home map, like the game's own alerts, instead of only the map you're looking at, so a missing manager or manager workspace, jobs that aren't updating, a superfluous manager workspace or an auto-slaughter overlap at another colony or a landed gravship is reported too. With more than one home map, an alert's tooltip names the affected maps, and clicking it switches to an affected map before opening the window, cycling through the maps if there are several.
- Clicking the auto-slaughter overlap alert opens the conflicting Livestock job, cycling through them if there are several.

### Fixed

- After a gravship landing replaced the map's Power job with the one it carried, the Power tab kept showing the old, removed job, and used it to decide whether the tab could be opened at all. It now shows the gravship's job.
- Launching a gravship without a manager database no longer warns that manager jobs will be left behind when the only jobs on the map are ones the mod created automatically and that were never used, such as a Power job that hasn't run yet.
- When several Livestock jobs were imported together, or carried along on a gravship, their age and sex area restrictions got mixed up: the first job got the last job's areas and the others lost theirs. Each job now keeps its own.
- With Animal Genetics, turning on its taming or culling override for a Livestock job saved before Animal Genetics was added, or before it added a new gene, caused errors every frame on the Livestock tab. Such jobs now load with a gene bias weight for every gene, starting equal for any that were missing.
- Reordering a new Mining job's task priority order also reordered the default set in the mod settings and the order of every other Mining job created since the game started. Each job now has its own order.
- Importing a job save or template from a damaged or incompatible file did nothing at all, with no hint of what went wrong. It now shows an error dialog and logs the error. A failed export also no longer shows a success message after the error dialog.
- The AI manager drew only its idle power almost all the time, even while it was working, and its power readout flickered between the two. It now draws full power while it works.
- The tooltips on the Livestock tab's Manage and Delete buttons showed untranslated text.
- The Power job's count of producers, consumers and batteries, shown under its name in the job lists, couldn't be translated.
- With more than one AI manager, whenever one changed the colour of its light, every AI manager's light changed to the same colour. Each AI manager's light now shows its own status.
- The Manager window could open on the tab of a manager turned off in the mod settings, with none of the tab icons selected. It now opens on the first manager that is turned on, and shows a message when every manager is turned off.
- With AAAA, turning a job's evacuation option off while the colony was in danger left the job on the '(Safe)' areas for good. The job now returns to its usual areas when the danger ends, whatever the option is set to.
- With AAAA, turning a Forestry or Livestock job's evacuation option on while the colony was in danger cleared the job's areas when the danger ended, or caused an error. The job's areas are now left as they are.
- With AAAA, if danger mode started twice without ending in between, a Forestry job kept the '(Safe)' areas alongside its usual areas after the danger ended.
- With AAAA, deleting one of a job's usual areas while the colony was in danger put the deleted area back into the job when the danger ended. The job now drops it.
- With more than one manager station, or more than one AI manager, on a map, several colonists and AI managers could do managing work at once and get in each other's way. Now only one does it at a time: colonists wait until no one else is managing, with 'someone else is already doing managing work on this map' as the reason, and an AI manager waits until the colonist or other AI manager is done.
- An AI manager that lost power, or was deconstructed or destroyed, finished the managing work it had started anyway, and kept colonists from doing managing work until then. It now stops right away, like a colonist who is interrupted.
- For mod authors: a ManagerDef without a managerTabClass, or with an abstract job, tab, settings or default settings class, is now reported as a config error at startup instead of causing errors when a map is created. Two ManagerDefs using the same managerTabClass are also reported as a config error.
- For mod authors: ManagerJobTemplates.TryLoadTemplateJobs and ApplyTemplate returned nothing for a template saved with a different mod list, and threw its jobs away if the player then confirmed loading it. The new ManagerJobTemplates.LoadTemplateJobs, and an ApplyTemplate overload, take callbacks that run once the template has loaded, including after the player confirms. TryLoadTemplateJobs and the old ApplyTemplate are now obsolete; the old ApplyTemplate applies the jobs once the player confirms, but still returns nothing.
- The Mining job's room division check no longer counts walking through a closed door as a way around the wall it's checking, so a wall is now kept when the only short way around it leads through a door.
- For mod authors: the FindPathCmr pathfinding helper ignored the traversal parameters and path end mode passed to it, and always pathed as if through doors to a touching cell. It now uses the ones it's given.

## [0.25.0] - 2026-12-11

### Dependencies

- ilyvion's Laboratory: v0.31.0

> [!IMPORTANT]  
> This release requires an update to ilyvion's Laboratory!

### Added

- The padlock and refresh buttons above the target lists on the Hunting, Mining, Forestry and Foraging tabs now have tooltips explaining what they do. The padlock's tooltip also says whether the list is currently locked to the map's own targets or shows every target in the game.

### Changed

- The 'Creating new settings instance' messages, which a fresh install or a newly added manager feature printed once per manager, now only appear with verbose logging turned on.
- The 'No power job found, creating a new one' message, printed when the Power tab first creates its job, now only appears with verbose logging turned on.
- The mod's verbose log messages now follow RimWorld's own 'Verbose logging' developer option. The mod's separate 'DEV: Enable verbose logging' setting is gone.
- With verbose logging turned on, the log now also shows when a job history is created, saved or loaded, and why a colonist can or can't manage at a given manager station.

### Fixed

- A manager job that runs into an error partway through its work is now suspended, with the error shown in its tab, instead of carrying on with incomplete information about the colony. This could, for example, make a production job plan against a wrong stock count, or make a livestock job think all training was already set.
- A history update that runs into an error now logs it and records nothing for that update, instead of recording a wrong value in the job's history graph.
- An error while refreshing the Power job's building lists after loading a save or importing a job is now logged as an error naming the job.
- If counting fails for one of a job's numbers (its threshold items, or the designated, chunk and corpse counts shown by foraging, forestry, mining and hunting jobs), the UI now shows the last count that worked, marked with a red '?' and explained in the tooltip. The error is logged once rather than every time the count is refreshed, and the same applies to livestock jobs' training check.
- After leaving a game while a job history update was in progress, starting a new game or loading a save no longer skips each job's first history update with a warning, and later slow history updates are reported again.
- A job history with an entry from a mod that's no longer installed no longer throws errors when its graph is drawn, or when a save with it is loaded with verbose logging turned on. The entry is labelled '<null>' instead.
- Unlocking the Hunting tab's animal list from the map now lists every animal in alphabetical order, like the other tabs do.

## [0.24.2] - 2026-11-16

### Changed

- When a gravship lands on a map whose only manager job is the Power job the mod created there automatically, and that job hasn't run yet, you're no longer asked which jobs to keep. The gravship's jobs are imported, and its Power job, if it carries one, replaces the automatically created one.

## [0.24.1] - 2026-11-02

### Fixed

- Minerals found by a ground-penetrating scanner can now be chosen in the resource gathering tab when a job's mineral list is locked to the map, even if the map has no surface veins of that mineral.

## [0.24.0] - 2026-11-01

### Dependencies

- ilyvion's Laboratory: v0.27.0

> [!IMPORTANT]  
> This release requires an update to ilyvion's Laboratory!

### Added

- Resource gathering jobs have a new 'Count products from processing chunks' option in their Chunks section, with a matching default in the mod settings. Turn it off if you can't smelt or stonecut chunks yet: chunks in storage or designated for hauling no longer count towards the threshold, the job stops hauling chunks, and it doesn't mine rock that only yields chunks.

### Changed

- For mod authors: a coroutine method marked with [CoroutineSettingsMethod] that turns off both of its settings is now logged as an error and left out of the advanced performance settings.

### Fixed

- The mod now always loads after RimWorld's Core, so a mod list sorted with it above Core no longer causes parent def not found errors and manager desks that appear on the map but cannot be selected.

## [0.23.0] - 2026-10-25

### Added

- Integration with Nice Bill Tab: bills managed by a Production job are locked in its bills tab like they are in the vanilla one. Their suspend, delete, repeat mode, count, details and material controls, and the copy and paste settings options in their right-click menu, are hidden, and the bill shows the Colony Manager icon instead. They can still be reordered.

### Fixed

- In the Livestock tab's list of available animals, long names and counts no longer run over the icons on the right. They are shortened with an ellipsis and show the full text in a tooltip.

## [0.22.2] - 2026-10-23

### Fixed

- Forestry and Foraging jobs could do nothing, logging a sorting error, because the yield of the plants being ranked was re-rolled during sorting.

## [0.22.1] - 2026-10-21

### Fixed

- On RimWorld 1.7, the shaded backgrounds behind the sections of the manager tabs and the settings were the wrong size, leaving parts of the sections without a background.

## [0.22.0] - 2026-10-21

### Added

- The Production job's Maintain stock mode has a quality range for recipes whose products have a quality. Only items within the range count toward the target, so e.g. a job can keep 10 knives of good quality or better in stock.

### Fixed

- Switching a Production job from Consume surplus back to Maintain stock logged a warning about an unsupported operator.
- Loading a save where a Production job's bills, work tables or linked jobs no longer existed could make the manager window throw errors every frame and fail to show the job list.
- After a Production job's bill was deleted or its workbench was destroyed, the job kept counting that bill's remaining items as expected and kept listing the workbench in the Production tab until the job next ran. Saving during that time also made loading the save log a warning about the missing bill.

## [0.21.0] - 2026-10-21

### Added

- Integration with EndlessGrowth: the Production job's allowed skill range goes up to EndlessGrowth's maximum bill skill level, the same as vanilla's bill window does with it, and new Production jobs allow every level by default. As colonists reach higher skill levels and EndlessGrowth raises that maximum, jobs whose range was set to the maximum are raised along with it.

### Fixed

- Grouping the Production tab's recipe list by workbench caused a severe frame rate drop for as long as the list was shown.

## [0.20.0] - 2026-10-20

### Dependencies

- ilyvion's Laboratory: v0.26.0

> [!IMPORTANT]  
> This release requires an update to ilyvion's Laboratory!

### Added

- The Livestock job's Training section can now limit training to a set number of animals. Animals that already have (or have finished) one of the training targets count toward the limit and keep their slot; once the limit is reached, no other animals are assigned training. When there's room, choose whether to pick the oldest or youngest animals first, and optionally prefer named animals and/or animals bonded to a colonist. You can also have the limit ignore animals nearing the end of their lifespan (at a configurable percentage of their life expectancy): they no longer take up a slot, so younger animals can be trained in their place, and their existing training is left alone.
- The Foraging job's plant shortcuts now include Medicinal plants, Drug plants, Textile plants and Non-edible plants, so herbal medicine or cloth plants can be selected without ticking each one by hand. Plants that only yield animal feed or plant matter people can't eat, such as hay, hops, smokeleaf and psychoid, count as non-edible.
- The Hunting job's animal shortcuts now include Insects, Non-flesh, Has meat and Has leather, as well as Venerated (animals venerated by at least one colonist, with Ideology).
- The Mining job's building list now has one shortcut row per building category (Structure, Furniture, Production, Power, and so on) in addition to All.
- The Mining job's mineral shortcuts now include Deep (minerals a deep drill can also find), Chunks (minerals that yield chunks) and Direct (minerals that yield their resource directly).
- Shortcut rows can now be modifier-clicked: Ctrl+click allows only that row's options (turning everything else off), Shift+click also allows them and Alt+click stops allowing them, leaving everything else as it is. This makes combinations like 'everything except aggressive animals' quicker to set up. The row tooltips list the modifiers.
- The Mining job's building list tooltips now show the expected deconstruction yield of each building, using 'stuff' for the part that depends on what the building is made of (e.g. '5x stuff').
- The Production job's Consume surplus mode has a new 'Check each ingredient' option. When on, the threshold is checked against each of the recipe's ingredients separately and the job only runs when every one meets it, instead of checking the combined total.
- Support for RimWorld 1.7.

### Changed

- Shortcut rows (All, Stone, Predators, and so on) in the Hunting, Foraging, Forestry, Mining and Production tabs now consistently have tooltips, including the All rows, the Forestry Mini, Full and Super rows and the Production ingredient category rows. A shortcut row that would not toggle anything, or that would toggle exactly the same options as the All row, is now always hidden.

### Fixed

- A manager job that had recorded no history yet could fail to load its history when the save was loaded.
- Jobs that sort targets by distance from your base could throw an error on a map with no colonists and no home area.
- Colonists could be stopped from working at a manager station by a powered AI manager on the map you were viewing, rather than the one on their own map.
- Landing a gravship with a Power job could log an error when the job was replaced.
- The Power job's producer, consumer and battery counts, and its history graph, could show as empty or throw an error for a short while after the job was created.
- A job with a zero-length custom update interval could draw its update-interval clock in an invalid colour once it was due.
- The Import button in the import jobs dialog could be enabled while no job was fully selected, importing nothing when clicked.
- Dragging an Animal Genetics gene slider while all the other genes were weighted at zero could set the other genes to invalid values.
- The error dialog shown when a job template could not be saved had a garbled message, and the failed save logged an extra error.
- The Mining job could leave more deconstruct or haul designations in place than needed when it stopped removing mining designations part way through reducing them.
- The Mining job's 'Allow mining' default in the Job Defaults tab was reset to on every time the game was loaded.
- Loading a Livestock job default settings entry that was missing its saved values could cause an error.
- Landing a gravship whose manager database held unreadable job data could throw an unhandled error and leave the data behind instead of logging it and carrying on.
- The gravship launch warning about a missing manager database now only appears when there are jobs that the database would have taken along.
- An error in one of the manager's map overlays (such as the stockpile hover highlight) could stop other overlays from drawing and repeat the same error every frame. It is now logged once.
- The Hunting job's expected meat or leather from corpses skipped corpses of animals it wasn't hunting when 'unforbid all corpses' was off, and human corpses unless 'including human corpses' was checked, even when the threshold filter allowed their meat or leather. Which corpses get unforbidden no longer changes which corpses are counted.
- The Hunting job counted the meat or leather of corpses it unforbade towards its target even when the threshold filter didn't allow it, for example human corpses when human meat isn't allowed, which could make it stop hunting too early. Such corpses are still unforbidden, but no longer count. The corpse tooltips now say that only what the threshold filter allows counts.
- A Production job could fail and get suspended while setting its target or ingredients from linked jobs if one of those jobs had no recipe chosen yet.
- The Livestock tab's milk fullness and wool progress columns treated animals that differed by less than one percentage point as equal, so sorting by them was inexact.
- The Livestock tab's list of animals to add a job for was ordered by a comparison that depends on letter case and the system's language; it now ignores case.
- The Power tab's detailed legend could draw bars with an invalid width when the largest value was zero, or a negative or overlong bar when a value fell outside the scale; bars are now kept between empty and full.
- Shortcut toggles for an empty group of options, such as a Mining, Forestry or Hunting group with nothing in it, and the header toggles in the gravship job picker, showed as checked when there was nothing to check.
- The Hunting, Foraging, Forestry and Mining jobs could log a 'double-add designation' error, or designate an animal that had died or a target that had left the map, when the target was designated or removed between the job planning its work and carrying it out. Such targets are now skipped.
- The stockpile selector kept showing the old colour swatches when a stockpile was replaced by one of a different colour.
- Adding a per-animal override in the Livestock job's Job Defaults tab showed 5 in every target count box and reset the copied counts to 5 as soon as the tab was drawn, instead of keeping the counts copied from the default settings.
- The Mining job's 'Designate chunks on the map for hauling' setting now designates chunks for hauling as colonists mine them.
- A newly created job could immediately trigger the 'jobs not updating' alert, as if it had been waiting since the game was started or loaded, before a manager had a chance to update it.
- The Foraging, Forestry, Hunting and Mining jobs kept their designations on plants, trees, animals, minerals and buildings you had stopped allowing, and could count their yield toward the job's target, so the job might decide it had nothing to do. They now remove those designations the next time they run.

## [0.19.1] - 2026-09-20

### Fixed

- The mod's settings could fail to load with an error for some players, caused by leftover invalid entries from migrating an old save's job default settings to the newer format.
- The Power tab's production/consumption breakdown could show a building's count and wattage next to the wrong building's name, most noticeably after adding, removing, or reordering mods that add power-consuming or power-producing buildings.
- In the Production tab's recipe list, a recipe usable at many workbenches could list more workbenches than its row had room for, spilling its text into the row below instead of growing the row to fit.
- Saving the game after deleting manager jobs could log a warning about a manager job being referenced but not saved, caused by log entries still pointing at the deleted job.

## [0.19.0] - 2026-09-14

### Added

- On a job that's been queued for a forced update and is waiting to run, the update-interval icon now shows a distinct '- ! -' indicator, with its own tooltip, instead of looking the same as a job that has never updated at all.
- Production jobs can now reserve a minimum stock of a raw material that bills should never dip into, e.g. always leaving at least 500 steel available for other things besides production. Set a default amount for a resource in the Production manager's new settings tab, applying it to every job that consumes that resource; a job can also set its own reserve amount for a specific ingredient in its 'Reserved stock' section, overriding the default (or reserving stock of an ingredient that has no default at all).
- The Production tab's recipe list can now be grouped by workbench with a new 'Group by workbench' button, making it easier to find a recipe in a long list. A recipe usable at more than one workbench is listed under each of them.
- When the Overview tab's job list is grouped (by job type, status, or manual group), each group header now has its own suspend/resume, force update, and update interval buttons, letting you apply that action to every job in the group at once instead of one job at a time.
- Manual groups on the Overview tab can now be renamed from a button on their group header, instead of only being nameable when first created.

### Fixed

- Force-updating a job (via the update-interval icon's right-click menu) that had been dormant for a long time immediately triggered a red 'Manager jobs are not updating' alert claiming it hadn't been updated in years, even though it was about to run right away.
- The 'previous update hasn't finished yet' history warning didn't say which job it was about, and could get permanently stuck firing after loading a save, even with nothing actually wrong. The message now names the affected job, and loading a save no longer leaves it falsely believing an update is still in progress.
- Opening the Overview tab drew every job's row every frame regardless of whether it was actually visible in the scrolled list, so a large number of jobs could tank your framerate just from having the tab open. Off-screen rows are no longer drawn.
- Clicking outside of most of the mod's text boxes (target counts, livestock counts, reserved stock amounts, the export/template save name) didn't remove focus from them, unlike vanilla text boxes. They now lose focus when you click elsewhere, matching expected behavior.

## [0.18.0] - 2026-09-04

### Added

- The Overview tab can now be searched and filtered: a search box at the top matches against a job's name and targets, and a row of job-type icons lets you hide job types you don't want to see. A new 'Group by' option organizes the list into collapsible sections by job type, by status (needing attention, active, or suspended), or by your own manual groups. Each job now has a small tag button that lets you assign it to a manual group of your choosing, or create a new one.
- If Easy Upgrades is active, the basic manager desk can now be upgraded in place into the powered manager desk (and downgraded back again), instead of having to be deconstructed and rebuilt from scratch.

### Changed

- Default settings for new jobs (e.g. default target counts, culling, and threshold settings) have been moved out of each job's own settings tab and into a new, single 'Job Defaults' tab, right after the 'Shared' tab. Pick a job type from the list on the left to edit its defaults on the right, the same way you pick a job in a manager tab. This makes the settings window considerably less cluttered, since the Foraging, Forestry, Hunting, Mining, and Livestock settings tabs, which contained nothing but new-job defaults, no longer appear at all. Any settings previously configured carry over automatically to their new Job Defaults entries the first time you load the mod after updating.

### Fixed

- The Power manager job's 'Auto-suspend Power job on non-home maps' setting failed to suspend the job on any map a gravship had landed on, even a hostile quest/event site with no colony of yours on it, because RimWorld itself always reports such maps as a 'player home,' which the setting relied on. It now checks the map's actual ownership (and whether your grav engine is physically there) instead, so the job starts suspended and the 'need manager workspace or AI manager' alert stays quiet on maps like that.
- The 'Advanced: Enable per-operation performance settings' section of the Performance settings tab showed raw, untranslated entries for some previously refactored operations, and included a handful of leftover entries for operations that no longer exist. Now every current operation now has a proper label, and the stale entries are gone.

## [0.17.3] - 2026-08-29

### Fixed

- A Production job's managed bills were saved unconditionally, even though the underlying bill references only mean anything on the map they were created on. This baked the source map's real bill IDs into exported job templates and left a broken reference behind when a gravship carrying such a job took off or landed, crashing the Manager tab whenever it tried to draw that job's progress bar.

## [0.17.2] - 2026-08-28

### Fixed

- The 'count everything on the map' option on a job's threshold could report fewer items than leaving it off, instead of only ever adding to the count. This happened for resource-type items such as steel, since enabling it switched to a stricter counting method that also excluded forbidden items, instead of adding unstored items on top of what was already in storage.
- The same 'count everything on the map' option still undercounted for items whose hit points were never saved (e.g. some map-generated resource stacks), because they load with a placeholder hit-points value that produced a negative hit-points percentage and failed the threshold's hit-points filter even at its default, unrestricted setting.

## [0.17.1] - 2026-08-26

### Fixed

- The Hunting job's 'Also unforbid corpses of disallowed animals' setting used to also unforbid human corpses, since it didn't check whether a corpse belonged to a colonist, raider, or other human first. It now leaves human corpses forbidden unless you also check the new 'including human corpses' checkbox that appears underneath it, which is unchecked by default.
- Maps that don't yet have a proper world tile assigned, such as camp maps still being generated or loaded (reported alongside other mods that add camp-like maps), could fail to load with an out-of-range error, potentially corrupting the save. The Hunting job now treats such a map as having no wild animals instead of crashing.

## [0.17.0] - 2026-08-06

### Dependencies

- ilyvion's Laboratory: v0.23

> [!IMPORTANT]  
> This release requires an update to ilyvion's Laboratory!

### Added

- The manager database facility now also links to Vanilla Gravship Expanded's gravjumper and gravhulk engines.
- When a gravship carrying manager jobs of its own lands on a map that already has manager jobs configured, you're now asked which jobs to keep: the map's existing jobs, the gravship's jobs, both, or a job-by-job pick of your own choosing. A new 'Gravship settings' section in the mod settings lets you force a specific choice ('only keep local jobs', 'only keep gravship jobs', or 'always keep both') instead of being asked every time; when a forced choice is in effect, an in-game message tells you which jobs were kept as a reminder of why it's happening that way.

### Fixed

- Importing a Mining job could silently uncheck some of its allowed minerals or deconstructible buildings on import, even though they were correctly marked as allowed in the exported file — this mostly showed up with minerals that weren't currently present as unmined rock on the map you imported into, such as biome-restricted stone types. Importing a Mining job now always restores its full allowed list as saved.
- A gravship landing on a map that already had its own manager jobs used to always merge both sets together, which could duplicate jobs (e.g. two mining jobs for the same resource) and trigger spurious history-update warnings in the log. See the 'Added' entry above for the new behavior.
- Hovering over a mineral in the Mining tab's mineral list would crash every frame if the mineral's chunk had no 'butcher products', as happens with some modded minerals whose chunks instead have smelt products (e.g. Alpha Biomes' Ancient Metal returning steel chunks).
- Toggling the 'lock to map' padlock on a Foraging or Hunting job's plant/animal list could let you allow entries in the trigger threshold that had no matching item in the threshold's own allow list, since the threshold's parent filter wasn't kept in sync with the lock state. The same padlocks on Foraging, Hunting, Forestry, and Mining jobs also now immediately refresh their plant/animal/mineral/building lists and threshold allow list when toggled, instead of only doing so on the next manual refresh.

## [0.16.0] - 2026-07-17

### Added

- The Power manager job (auto-created as soon as you research Power Management) no longer triggers the 'no manager' or 'no manager station' alerts while it's suspended, which can help silence alert noise on new maps after researching Power Management. That job now also starts out suspended automatically on any map that isn't one of your home colonies, so you're no longer nagged about it on quest sites, ambushes, or other maps you're just visiting — you can still un-suspend it manually from the Overview tab if you do want it active there. If you'd rather the job always start active like it used to, there's a new setting in the Power tab's settings section to turn this off. Implements [#18](https://github.com/ilyvion/colony-manager-redux/issues/18).
- A job's history graph now has a 'Clear history for this job' option in its right-click menu, letting you wipe its recorded history data without affecting the job itself. Implements [#20](https://github.com/ilyvion/colony-manager-redux/issues/20).
- Mining, Hunting, Forestry (logging), Foraging, and Livestock's taming job now have an 'Invert area' checkbox next to their area of operation selector. Enable it to flip the restriction around, so the job only operates _outside_ the selected area instead of inside it — e.g. mine everywhere except the Home area, rather than having to draw and maintain a separate area covering everywhere but Home. Implements [#25](https://github.com/ilyvion/colony-manager-redux/issues/25).
- Mining, Hunting, Forestry (logging), and Foraging's progress bars (both in the job list and on the Overview tab) now show a dimmer overlay past the current stock level, representing what's already designated but not yet collected — mined chunks, downed corpses, or trees marked for felling. This makes it easier to tell at a glance whether a job is already on track to meet its target without opening its settings.
- Livestock jobs now have an 'avoid culling named animals' toggle next to the existing Trained/Pregnant/Bonded culling options, letting the manager skip animals that have been given a real name (such as a previously bonded animal) rather than an auto-generated one, so they don't get accidentally marked for slaughter when culling excess livestock. Off by default; there's also a matching default in the mod settings' per-animal-type defaults. Implements [#29](https://github.com/ilyvion/colony-manager-redux/issues/29).
- Added a Production manager job: pick a recipe and the manager will keep an eligible work table running it for you instead of you having to babysit individual bills. It has two modes: 'Maintain stock' keeps a target amount of the recipe's own product in stock, splitting whatever's still needed exactly across every eligible work table so several benches working at once don't overshoot your target; 'Consume surplus' instead runs the recipe whenever some other resource of your choosing crosses a threshold, independent of what the recipe actually produces — e.g. only turn cotton into dusters once you're sitting on a surplus of cotton. You can restrict which work tables the job uses (all of them, an area, or a hand-picked list), and set a skill range, ingredient search radius, and storage destination for its bills the same way you would configure an ordinary bill, plus separately restrict which raw materials it's allowed to consume. Recipes without one single fixed product — butchery, stonecutting, smelting — are fully supported, and the recipe picker only ever offers recipes you can currently actually build (i.e. already unlocked via research/ideology/faction, with a work table for it built). You can also run more than one job against the same recipe, e.g. maintaining a stock of steel knives while a separate job turns surplus cotton into dusters on the same tailoring bench. Bills a Production job places are shown as read-only in the vanilla bill configuration window (with a small icon marking them as manager-controlled) so you don't accidentally change settings there that the manager will just overwrite again; the bill reordering buttons stay usable, since bill order doesn't conflict with anything the manager manages. Implements [#5](https://github.com/ilyvion/colony-manager-redux/issues/5).
- A Production job can offer to swap to a different recipe that produces the same thing, via an 'Other recipes available' button in its recipe panel — handy when you unlock a better recipe for the same item later and want to switch to it without losing the job's target count or history.
- Production jobs can be linked together so raw materials flow automatically down a production chain: click the chain-link icon next to an ingredient on a job's ingredient list to link it to an existing production job that makes it, or create a new one on the spot. A linked producer job can then be set to automatically size its own target to match what its linked consumer(s) actually need — choosing whether to add every consumer's demand together or just match the hungriest one — and to automatically restrict its own ingredients to only what's actually wanted downstream. For example, linking a 'cook simple meals' job's meat ingredient to a 'butcher creature' job keeps the butcher job's target in sync with how much meat your meal production actually needs, without you having to retune it by hand.

### Changed

- The Livestock job tab's 'Culling' section has been split in two: 'Culling' now only holds the None/Butcher/Release/Sterilize strategy choice, while a new 'Culling exceptions' section below it holds the Trained/Pregnant/Bonded/Named and Avoid culling milkable/shearable toggles. The same split applies to the per-animal-type defaults in the mod settings.
- Manager jobs are now divided into two separate phases: a 'gather information' phase and an 'execute the changes' phase. A pawn sent to work at a manager station now starts on the gather phase the moment they arrive, instead of standing around doing nothing for roughly the first half of the job's time. The execution phase doesn't happen until near the very end of that timer, though, so cancelling the job early or a pawn getting knocked out partway through no longer lets any of that work slip through. Once the real work is ready to go, it's now applied instantly and the job finishes right away instead of making the pawn keep standing at the station for the rest of the timer. Implements [#27](https://github.com/ilyvion/colony-manager-redux/issues/27).
- Mining, Hunting, Forestry (logging), and Foraging's threshold settings no longer offer 'greater than' as an operator choice, since none of these jobs have any way to actively reduce stock that's already been collected — the option never did anything useful for them. Existing jobs already set to 'greater than' will fall back to 'less than' automatically.
- Mining's 'would this roof collapse' safety check (used by the advanced roof support setting) now briefly caches its result per cell instead of recalculating it from scratch for every candidate on every planning pass, which should help mining job planning run a bit smoother on maps with a lot of roofed area to check.
- The manager's internal job list is now kept in priority order at all times instead of being re-sorted from scratch every single game tick, which should shave a small but constant amount of CPU overhead off every tick on maps with several manager jobs configured. There's no change to job ordering or priority behavior — this is purely an internal efficiency improvement.
- Mining, Hunting, Forestry (logging), and Foraging's 'can a colonist actually reach this' check now briefly caches its result per location instead of scanning every free colonist again for every candidate on every planning pass, which should help job planning run a bit smoother on maps with a lot of colonists and a lot of candidates to check.
- The area-of-operation selector shown in Mining, Hunting, Forestry (logging), and Livestock job settings no longer checks which areas are selectable twice every frame it's drawn.

### Fixed

- The 'no manager station' alert's own show/hide toggle in the mod settings wasn't actually being used to decide whether to show it — it was checking the unrelated 'no manager' alert's toggle instead. Turning off just the 'no manager station' alert while leaving 'no manager' enabled (or vice versa) now works as expected.
- Mining, Hunting, Forestry (logging), and Foraging jobs using a threshold type other than 'at least' (e.g. 'exactly' or 'not equal to') could end up trying to add more designations when they should have been reducing them, or vice versa, because the decision was based on a single 'is the target met' check that doesn't carry directional information. The threshold tracker now exposes a proper increase/decrease/hold directive that jobs use instead. Implements [#26](https://github.com/ilyvion/colony-manager-redux/issues/26).
- Applying a job template or job save (or building your first manager station on a map with an auto-apply default template configured) that was created under a different set of mods no longer pops up RimWorld's save-game 'Mods mismatch' screen, which was confusing since it looks and reads like you're loading an actual save. Manually applying a template/save through the Import/Export tab now shows a Colony Manager Redux-specific warning instead, still listing the added/missing/shared mods so you know what might be affected. A default template that would trigger this warning is no longer applied automatically when you place your first manager station — you'll instead get a message telling you it was skipped, with a pointer to apply it manually if you still want it.
- If you use AAAA with the danger/evacuation area feature turned on, an area switching back to normal from danger mode could, in rare cases, throw an error and silently stop restoring areas for the rest of that update instead of just for the affected job.

## [0.15.0] - 2026-07-12

### Added

- Mining jobs now have 'lock to map' toggles for the allowed minerals and allowed buildings lists, matching Foraging, Forestry, and Hunting. Enable them to only show mineral/building types actually present on the current map instead of every one known to the game.
- Job templates: the Import/Export manager tab now has a 'Templates' mode alongside the existing job saves, letting you save a set of manager jobs as a named, reusable template and apply it to any map later. One template can be marked as the default from either the Templates list or the mod settings; if 'automatically apply default template on first manager station' is enabled (on by default), that template's jobs are added automatically the first time a manager station is built on a map, so you don't have to set everything up from scratch in a new colony.

### Changed

- In the mod settings, the adjustment buttons for building a custom update interval now stay right-aligned instead of shifting left or right as the duration text next to them changes width.
- Mining jobs with 'avoid dividing rooms' enabled should run faster when scanning maps with lots of mining/deconstruction candidates. The room-division safety check no longer redoes its (potentially expensive) pathfinding from scratch for every candidate on every scan.

### Fixed

- Adjusting a gene bias slider in the animal genetics settings could cause the other genes' sliders to no longer add up to a full 100% share over repeated adjustments, subtly skewing which genes got preference over time. Rebalancing now keeps the full set of sliders summing to 100% correctly.
- Threshold jobs with a hit points filter set (e.g. 'count only items above 75% condition') were counting items backwards: damaged items matching the filter were skipped, while items that didn't match were counted. Stockpile counts using an HP filter should now reflect the items you actually configured it to count.
- Custom update interval durations shown in the mod settings could silently drop smaller units once a bigger one was involved — e.g. displaying '1 year, 2 quadrums' when the actual interval was 1 year, 2 quadrums, 3 days, and 4 hours. Durations are now shown in full so you can always tell exactly what interval you've configured.
- Slider widgets no longer lag when rendering.
- A livestock job's cached 'should this job be active' check was discarding its own cached result and always reporting 'yes, still needs to run' instead, even once animal targets were fully met and training was set up. It now correctly reports the cached result.
- Importing a save that resulted in three or more power manager jobs ending up on the same map (e.g. after merging colonies) could crash the import instead of quietly deduplicating down to one job, as intended.
- AAAA-integrated danger-mode jobs could crash when switching danger levels if the previous allowed area's name contained characters like parentheses or brackets (e.g. an area named 'Zone (1)').
- Fixed an AAAA-integration error log that named the wrong field when warning about a misconfigured boolean field, which could send anyone troubleshooting a bad AAAA patch chasing the wrong setting.
- If AAAA area-evacuation hit an unexpected error partway through swapping a job's allowed areas, the job could be left with an incomplete, corrupted set of allowed areas instead of either the old or new set. It's now restored to its previous areas if the swap fails.
- Hardened code against buggy manager-related mod code so a job, tab, or component can no longer crash the whole mod: creating a new job or tab, loading/finalizing a save, deleting a job, sending jobs through a gravship takeoff/landing, and refreshing job lists after your colonist roster changes will now log the error and continue instead of crashing. Fixes [#12](https://github.com/ilyvion/colony-manager-redux/issues/12).
- Hardened the internal ID assignment jobs use for save/load: two safety-net cases (an ID being requested before a manager had properly finished loading, and the internal ID counter wrapping back around to 0 after an extremely long time) could previously have handed out a duplicate ID, which risked a job failing to load correctly on a future save/reload. Neither case is known to occur in normal play, but both are now handled by finding a genuinely unused ID instead.
- Manager tabs with long scrollable lists were drawing every single row every frame, even the ones scrolled out of view. On a list with a few dozen entries, this could make the whole window noticeably laggy. Rows outside the visible area are no longer drawn until you scroll them into view.
- Jobs with a very large allowed-targets list (e.g. a hunting or forestry job allowing most or all animals/trees) could make the manager window noticeably laggy just from having it open, since the full comma-separated target list shown under the job's name was being rebuilt and re-measured for ellipsis-truncation from scratch every single frame. That text is now cached and only rebuilt when the allowed targets actually change.

## [0.14.7] - 2026-07-09

### Fixed

- Mining jobs using a threshold type other than 'at least' (e.g. 'exactly', 'more than', or 'not equal to') would keep removing haul-to-storage designations for mined chunks well past the intended target count, since the check that stops removal only understood 'at least' thresholds.
- The power manager could crash (or silently drop a valid power trader/battery building) after removing the last building of a given type, or after a mod list change reduced the number of relevant building types, due to an off-by-one error when trimming its internal building lists.
- Fixed a potential crash for manager jobs added by other mods that don't attach any extra job components.
- Importing jobs would attach them to whichever map was currently active instead of the map whose manager tab you opened the import dialog from, if you switched maps while the import dialog was still open.
- The livestock manager was quietly accumulating a small memory leak the longer you kept playing: internal caches used to speed up master/milking/shearing/follower lookups kept an entry for every animal or colonist ever tracked, even after they died, instead of cleaning those up. They're now pruned periodically so long play sessions don't keep growing in memory usage from this.
- In the mod settings, deleting a custom update interval from the list could cause the entry right below it to briefly not show up until you reopened the settings menu.
- Deep drill mining jobs would stop managing newly built deep drills once the resource quota was already met: any drill placed on a fresh deposit after that point would keep running instead of being switched off, letting stockpiles overshoot the quota until it dropped back below target on its own. Fixes [#35](https://github.com/ilyvion/colony-manager-redux/issues/35).
- Livestock 'send to culling area' was moving the entire herd of a given age/sex group into the culling area, including bonded pets, pregnant animals, and milkers/shearers you'd explicitly told it to avoid culling — instead of only the specific animals actually selected for culling. Fixes [#33](https://github.com/ilyvion/colony-manager-redux/issues/33).

## [0.14.6] - 2026-04-03

### Fixed

- Power manager should no longer risk being interrupted while enumerating buildings and batteries, which caused an exception when it happened.

## [0.14.5] - 2025-09-10

### Fixed

- Jobs imported after gravship landing weren't properly initialized.

## [0.14.4] - 2025-09-03

### Fixed

- Don't include gravship component on 1.5 and remove superfluous workTableRoomRole which is already set by BenchBase parent.

## [0.14.3] - 2025-09-02

### Fixed

- Properly handle when 'keep log count' setting is zero.

## [0.14.2] - 2025-09-01

### Fixed

- Add translation text for setting to show info card buttons

## [0.14.1] - 2025-09-01

### Fixed

- Restore accidentally broken Manager Database gravship facility functionality.

## [0.14.0] - 2025-08-31

### Added

- Compatibility with the AAAA mod: If the AAAA mod is loaded, all area settings for jobs get a new toggle that lets them participate in AAAA's evacuation mode, i.e. changing areas named 'Area' to 'Area#safe' (it respects the suffix set in its settings; isn't hardcoded to '#safe'). Closes [#1](https://github.com/ilyvion/colony-manager-redux/issues/1).
- Task priority order for resource gathering jobs. Closes [#9](https://github.com/ilyvion/colony-manager-redux/issues/9).
- Info card buttons for plants, trees, animals, and minerals in the various manager tabs. Can be turned off again with a mod setting.
- When 'synchronize threshold' is enabled and a resource gathering job has the relevant resources marked in the threshold filter settings, enabling 'deconstruct buildings' will automatically select the buildings that contain resources that match the threshold settings. Closes [#10](https://github.com/ilyvion/colony-manager-redux/issues/10).
- Setting to restrict animals that are fully trained for livestock jobs. Closes [#13](https://github.com/ilyvion/colony-manager-redux/issues/13).
- Functionality to avoid culling milkable and shearable livestock with adjustable thresholds. Closes [#14](https://github.com/ilyvion/colony-manager-redux/issues/14).
- Culling by sterilization in Livestock manager. Culled animals are not counted towards the target, meaning that with this setting enabled, the target represents 'unsterilized' animals, not total animals. Closes [#15](https://github.com/ilyvion/colony-manager-redux/issues/15).

## [0.13.2] - 2025-08-29

### Fixed

- Handle null harvestedThingDef in forestry job processing (introduced when we restored plants without harvest yield in 0.13.0)

## [0.13.1] - 2025-08-29

### Fixed

- Adjust row position for Take Ownership of Mining Jobs toggle in settings so it doesn't overlap with the Allow Mining toggle.

## [0.13.0] - 2025-08-28

### Added

- Added deep drill controlling to resource gathering job. When enabled, these jobs will now flick drills on to increase their resource counts and off when the resource counts are met. Closes [#6](https://github.com/ilyvion/colony-manager-redux/issues/6).
- Along with the above, also added a setting to make it possible to turn off mining on resource jobs.
- Managing spot for being able to do managing tasks even without having any resources. It's very slow compared to the better options. It's researchable and finished at start by neolithic and 'classic' factions. Logic has been added to retroactively grant this research to existing saves. Closes [#28](https://github.com/ilyvion/colony-manager-redux/issues/28).

### Changed

- Make separate section for deconstructible buildings in Resource Gathering UI.
- Resource gathering job won't mark things for mining or deconstruction that isn't reachable (i.e. no more marking things in 'inner corners' for mining/deconstruction.)
- The basic managing desk is now researchable and finished at start by 'classic' factions. Logic has been added to retroactively grant this research to existing saves.
- Managing workspaces now support tool cabinets for a small boost in productivity.
- Managing desks are now paintable.
- Because it's now possible to be without any possible researched manager workspaces, the alert for missing a manager desk now offers to take you to the research tab if you're in that situation.

### Fixed

- Prevent overflow when sum of power production/consumption/battery storage exceeds int.MaxValue. Presumably fixes [#21](https://github.com/ilyvion/colony-manager-redux/issues/21).
- Plants without harvest yield had accidentally been removed from the clear areas forestry job. These are now back. Fixes [#22](https://github.com/ilyvion/colony-manager-redux/issues/22).
- Remove destroyed or dead pawns from livestock caches before considering them for various operations.
- When choosing masters for animals, don't use cached follower numbers. Also, sort the list randomly to make the selection less regular. Fixes [#24](https://github.com/ilyvion/colony-manager-redux/issues/24).
- The logic was inverted for 'equals' and 'not equals' job threshold conditions.
- Manager workspace managing speed is now affected by worktable efficiency factor, such as being built outdoors or being in uncomfortable temperatures. This wasn't properly accounted for up until this point.

## [0.12.4] - 2025-08-13

### Fixed

- Respect setting for verbose logging

## [0.12.3] - 2025-08-04

### Fixed

- Improve error handling for removed PawnKindDefs in Livestock jobs.

## [0.12.2] - 2025-07-30

### Fixed

- Fix logic error in GetForestryPlants.
- Check for null ThingDef in CountProductsCoroutine. I don't think it's supposed to happen, but I got a bug report where it did, so it doesn't hurt to add a check against.
- Cache the result of the query over CompPowerTraders in RefreshCompLists, so we're not enumerating over it across multiple ticks.

## [0.12.1] - 2025-07-30

### Fixed

- Make sure that when the power job gets interrupted, its flag for avoiding doing a subtask multiple time gets properly cleared. This should hopefully remedy the jobs-never-finishing bug that's been plaguing us lately.

## [0.12.0] - 2025-07-29

### Added

- Setting and logic for printing verbose information about manager jobs in an attempt to figure out a bug with jobs never finishing.

### Fixed

- Add explicit 'loadAfter' rule for Odyssey.

## [0.11.1] - 2025-07-27

### Fixed

- Don't throw an exception if the request for 'give me all the buildings on the map' returns a null for whatever reason.

## [0.11.0] - 2025-07-26

### Added

- Performance settings. Players can now configure how many operations a management job should do each tick, as well as add a number of ticks to pause between each set of operations to reduce the load on the game. In addition to global/default settings, advanced settings can also be accessed where these can be configured on a per-task basis.

### Fixed

- Colonists now fill the cell in the manager job overview table.
- Can be trained logic updated to work with Odyssey's new specialty trainables.

## [0.10.0] - 2025-07-20

### Fixed

- Power tracking history bug fixed; should no longer constantly warn about history being updated with an incorrect number of chapters.

## [0.9.0] - 2025-07-19

### Added

- The forestry tab now has shortcuts that lets you filter trees by their tree category: mini, full and super.
- The foraging, forestry and hunting jobs now allow you to unlock all resources instead of only showing those that are relevant to the map.

### Changed

- Areas are now saved by name when transferred (import/export and gravship map change). This means that jobs with areas loaded in maps with the same areas present will be re-assigned these new areas by name instead of always being set to 'Unrestricted.'

### Fixed

- Power tracking now works correctly on a per-map basis and also tolerates map changes properly.

## [0.8.0] - 2025-07-18

### Added

- Restored an improved version of the original Colony Manager's threshold filter. You can now enable a setting to filter not only on items directly relevant to the job, but on any item. This lets you set up jobs based on criteria not directly related to the job's outcome, such as enabling jobs when a secondary product runs low instead of when the raw ingredient runs low.
- Concurrently with the above, the threshold comparison operator has been restored from the original Colony Manager. You can now enable jobs not just based on having less than a target, but also more than a target, equal to a target or not equal to a target.
- Settings for disabling alerts and for configuring the parameters of the outdated jobs alert.
- Setting for defining your own custom update intervals for jobs.

### Changed

- Use built-in verbose time string display system instead of custom one.

### Fixed

- "Any stockpile" is now a localizable string.
- Mining filter is properly limited now unless the any item mode from above is enabled.
- Livestock training selector region doesn't have a bunch of empty space anymore.

## [0.7.0] - 2025-07-15

### Added

- Manager Database gravship component has been added which upon the gravship's launch copies a map's manager jobs onto the ship, and upon the gravship's landing, copies the ship's stored jobs back to the new map.

### Changed

- Shrink the icon for the AI Manager in the production menu so it fits within the box.

## [0.6.1] - 2025-07-13

### Fixed

- The AI Manager Station would clip through things behind it due to its abnormal size. The building has been changed from a 2x1 to a 2x2 building.
- Attempt to fix issue with Gathering Resource tab.

## [0.6.0] - 2025-06-29

### Added

- When the Animal Genetics mod is active, allow overriding Colony Manager's usual mechanism for choosing which animal(s) to tame or cull with using preferences around its genetics to decide.
- Rimworld 1.6 support.

## [0.5.4] - 2024-09-27

### Fixed

- Add an additional check for humanlike races that claim to produce meat actually do. Believing the race properties without checking explicitly it can lead to a NullReferenceException.

## [0.5.3] - 2024-09-24

### Fixed

- Add a check for whether a humanlike race that has organic flesh actually produces meat. The assumption that that's the case is apparently not universal and failing to check it can lead to a NullReferenceException.

## [0.5.2] - 2024-09-22

### Fixed

- Don't keep iterating over listerThings.AllThings across multiple ticks; there's a high risk that it could change from one tick to the next, which would cause 'Collection was modified' exceptions.

## [0.5.1] - 2024-09-18

### Fixed

- Removing mods that have buildings consuming/producing power lead to a constant stream of warnings in the log due to a mismatch between the expected building type count and the actual building type count. Colony Manager now properly discards buildings that no longer exist, which should fix the issue.

## [0.5.0] - 2024-09-15

### Dependencies

- ilyvion's Laboratory: v0.13

> [!IMPORTANT]  
> This release requires an update to ilyvion's Laboratory!

### Added

- Catch exceptions that happen when MangerSettings are instantiated.
- Setting for limiting the number of designations a job can manage at one time.
- Properly count the resources produced by buildings in the active designations list on the resource gathering tab.
- Added nuzzle icon to the available livestock animal list when a given animal has nuzzle behavior, with information about how often it nuzzles.
- Added twisted meat quick toggle to the hunting job to go along with insect meat and human meat when the Anomaly DLC is active.
- Animation/effect when working the manager's desk (same as when doing research).
- Explicit support for Survivalist's Additions' turnip plants. The way these plants work is really odd and they need special handling to be useful when managed by Colony Manager. A player requested support, so it's been added.

### Changed

- Made more counting logic (i.e. current designations and relevant resources for a given job type) multi-tick operations to reduce per-tick performance cost.
- Hard code the presence of human meat, insect meat and, if the anomaly DLC is present, twisted meat in the hunting threshold filter.

### Fixed

- The code responsible for not deconstructing ancient dangers wasn't working at all. Works now!
- The logic behind the "count human meat" and "count insect meat" toggles for hunting jobs wasn't quite right. Now it works like it should.
- Only show huntable pawns in the hunting tab list

## [0.4.4] - 2024-09-14

### Fixed

- Handle the situation where a ThingDef used as a HistoryLabel doesn't have a valid label.

## [0.4.3] - 2024-09-11

### Fixed

- Don't list non-huntable pawns in the hunting tab animal list.
- No meats or leathers were being listed in the threshold filters on the hunting tab due to a bug.
- Hunting tab animal list tooltips were showing meat yields even when leather was the chosen resource.
- Butchered body parts can be misconfigured to produce a null thing. While technically a bug in the other mod, it causes us to throw an exception, so handle it.

## [0.4.2] - 2024-09-07

### Fixed

- There was some error in the logic for designating in the resource gathering job which led to various bizarre behaviors like marking unmined stone for deconstruction and constantly re-designating already existing desigations for hauling/deconstruction/mining that have now been corrected.

## [0.4.1] - 2024-09-07

### Fixed

- Attempt to fix bug reported by player who experienced that the hunting job started causing exceptions. It appears to have been caused by either meatDef or leatherDef being null on some animals, so make a null check before setting either as allowed.

## [0.4.0] - 2024-09-04

### Added

- Colony Manager Redux research tab now has a title and description.
- Show an alert if jobs aren't being updated in a reasonable amount of time.
- Added a gizmo to the manager buildings that takes you to the manager tab.
- When the Ideology DLC is active, the hunting and livestock tabs will show warnings on animals who at least one colonist venerates.
- Refresh button added to forestry tab.
- Setting to allow the resource gathering job to assume ownership of mining jobs. Disabled by default as it could be very frustrating behavior for somebody not prepared for it.

### Changed

- Make the sorting of potential targets for various jobs a multi-tick operation. This should help substantially with performance when on large maps or when enabling the 'Calculate distance based on actual path' setting.
- The way job exceptions were rendered wasn't very nice. It's been improved substantially now, and also includes a "copy to clipboard" button now.
- Livestock jobs no longer get marked as complete. They are a bit complicated to reasonably determine completeness for, and the earlier logic was definitely not right.
- Jobs will now reduce the number of designations so that the number achieved at the end is only slightly higher than the target.

### Fixed

- Livestock tab's main section was blank when no animal was selected; made it look a bit nicer.
- Due to an oversight, chunks that are processed by smelting (such as steel slag chunks) were not being marked for collection when the 'Designate chunks on the map for hauling' setting was enabled.
- The mechanism to skip a history update was missing the escape hatch so it queued them up anyway.
- Animals and plants weren't being sorted properly in their respective lists. Animals could also show up as duplicated.
- When using path based distance, a thing's map can sometimes be null; this would cause an exception.
- Include all pawn kinds, not just ones from animals, otherwise players can't select things like human meat when said pawn kinds are available.
- Recalculate treshold filters on refresh. By not doing this, any new kinds of resources that became available would not show up in lists and threshold filters.
- Only count corpses' resources when they match the threshold filter for hunting jobs.
- When leather was chosen as the target resource, the Hunting tab was still showing counts for meat.
- The resource gathering job for detecting designations didn't catch designations that weren't initiated by its own processes.
- Don't attempt to count the yield of plants that have despawned.

## [0.3.0] - 2024-08-24

### Dependencies

- ilyvion's Laboratory: v0.11

> [!IMPORTANT]  
> This release requires an update to ilyvion's Laboratory!

### Added

- FinalizeInit methods added to jobs and manager comps
- You can now cull your excess animals by releasing them into the wild instead of slaughtering them. This can be handy if you're playing with an ideoligion that causes your pawns to frown upon animal cruelty of any kind or one that celebrates releasing animals.
- Managers can now be hidden in the settings. This is only visual; their functionality will still remain even if hidden.
- Setting in hunting jobs to unforbid all corpses, not just animals selected for hunting. Since corpes (typically) can't fight back, it can often be safe to collect those even when hunting the same animals isn't.

### Fixed

- Jobs whose managers get interrupted in their work for whatever reasons now stop running as soon as it happens; before this they would run to completion even when interrupted, which isn't very appropriate.
- The synchronize logic fix from 0.2.0 wasn't correctly implemented for the resource gathering job, but has been fixed now.

## [0.2.4] - 2024-08-21

### Fixed

- A player has reported an error where one of their jobs had become null after a load. This shouldn't be possible, but since it happened anyway, let's code so that we can at least recover from it if it does happen.

## [0.2.3] - 2024-08-21

### Fixed

- A player has reported an error where their jobs list had become null. This shouldn't be possible, but since it happened anyway, let's code so that we can at least recover from it if it does happen.
- When the setting 'Mine thick roofs' was disabled, attempting to check whether or not the mod could mine cells without roofs would cause an exception. This has been remedied.

## [0.2.2] - 2024-08-21

### Fixed

- Discovered and fixed another source of exceptions in Forestry jobs. Hopefully this is the last one. 🤞

## [0.2.1] - 2024-08-21

### Fixed

- Forgot to make sure a certain operation doesn't happen during load which caused an exception in any Forestry jobs on load.

## [0.2.0] - 2024-08-20

### Dependencies

- ilyvion's Laboratory: v0.6

> [!IMPORTANT]  
> This release requires an update to ilyvion's Laboratory!

### Added

- Major performance optimization/overhaul #1: Manager jobs now spread their work across multiple ticks rather than trying to do everything in a single tick. This should massively improve any hiccups/TPS issues that were caused by these jobs trying to do too much at a time.
- Major performance optimization/overhaul #2: Manager job history trackers now spread their work across multiple ticks rather than trying to do everything in a single tick. This should massively improve any hiccups/TPS issues that were caused by these history trackers trying to do too much at a time.
- The hunting job can now focus on leather as the target resource instad of meat.

### Changed

- Don't hard code wood as the only possible resource produced by the forestry job. It now handles multiple different kinds of tree products by reading them out of the actual plants on the map rather than just hardcoding it.

### Fixed

- When looking at the yields of things that had multiple resources, there'd be an extra dash at the beginning of the list. This is now gone.
- If you opened the overview tab before your colonists had landed in a new game, you'd get an exception. This has been fixed.
- Synchronize threshold logic wasn't quite right; if you allowed one thing and disallowed another that produced the same resource, the filter would be removed. Now the logic only removes the filter if _no_ selected things produce a given resource.

## [0.1.5] - 2024-08-18

### Changed

- Make use of the culling feature of GUIScope.ScrollView so we don't spend resources on rendering something that isn't even on screen. This improves performance a lot when there are a large number of logs in the log list.

### Fixed

- The log message produced when the Livestock job was taming past targets was incorrect and has been corrected.

## [0.1.4] - 2024-08-18

### Added

- Added iconPath to MainButtonDef for better compatibility with Vanilla Texture Expanded's usage of icons on main buttons.

### Fixed

- Assumed that a map could only have zero or one ancient dangers; that was an incorrect assumption and caused exceptions. Now supports any number of ancient dangers.

## [0.1.3] - 2024-08-16

### Changed

- With the new textures, it makes more sense for the AI manager building to be 2x1 instead of 2x2

## [0.1.2] - 2024-08-16

### Changed

- Using new textures for the work benches and AI manager based on the [[JGH] Colony Manager retexture](https://steamcommunity.com/sharedfiles/filedetails/?id=2603340242) mod. Used with permission; license unknown.

## [0.1.1] - 2024-08-16

### Removed

- Outdated translations were removed from the Languages directory and placed in OldLanguages as reference for any new translators.

## [0.1.0] - 2024-08-16

### Added

- Job designations are now saved in the save file so job histories don't get messed up each time the game is loaded.
- Every non-game-specific aspect (specific pawns, specific storage areas, etc.) of a manager job can now have its default values configured in the mod's settings.
- Reinvented/reimplemented import/export feature that existed in a very early version of the original Fluffy's Colony Manager.
- History now records targets as well, so they render with changes over time just like values do
- The inline legend in history graphs are now interactive and can be clicked to show/hide that chapter or be right-clicked to hide every chapter but the right-clicked one.
- Added trainability icons and aggression icons to the available livestock animal list.
- When a job is selected in the overview tab, show the workers for that job in the work panel.
- Show progress bars on livestock tab.
- Show an alert when an AI manager has been constructed and there are still manager's desks constructed.
- Made it so that you can have overrides of default values per animal type for the Livestock jobs.
- Added expected resource icons to the available livestock animal list.
- Mining jobs can now designate resulting chunks for hauling automatically. Whether to do this is controllable through a setting in the mining job.
- Jobs can be forced to update immediately.
- Show an alert if a player configures both auto-slaughter (RimWorld feature) and 'butcher excess' (Colony Manager feature) for the same animal type.
- Power management now adds its own job once it's been unlocked by research. This job is responsible for counting up the various buildings involved in power production/consumption/storage in the colony.
- Attempting to import an exported job list with a different mod list now produces the same kind of warning as other save/load features in the game.
- Recording historical data can now be disabled, which might help with performance.
- Setting for continuing to tame animals past targets for the Livestock jobs.
- Setting for mining thick roofs for Resource Gathering jobs.
- Jobs now log what they've done, which can be reviewed at a later time. Adds a new tab next to the overview tab for this purpose.
- Resource Gathering jobs now avoid deconstructing the ancient danger by default. This can be overridden with a setting.
- Manager job should fail if all jobs suddenly become paused for whatever reason.

### Changed

- Manager tabs are now defined using ManagerDefs; this makes it much easier for third party mods to add additional tabs without having to resort to patching.
- Newly created jobs are now marked as immediately needing to be updated by managers. This avoids having to wait as long as the update interval before it is tended to. A setting has been added to make it work as before, if desirable.
- Added comp support to ManagerDefs using the ManagerJobComp as the base comp class.
- Job history chapters are now defined using ManagerJobHistoryChapterDefs; this was done so that the ManagerDefs could have a CompManagerJobHistory be responsible for recording history.
- Use a proper PawnTable for rendering pawn details in the overview tab rather than a custom table.
- Suspended job stamp now has priority over job completed/not completed stamps.
- Show progress bars even when a job is suspended/completed.
- AI manager gives off a bit of heat.
- AI manager now costs 750 W when doing work, but only 250 W when idle.
- Use a proper PawnTable for rendering animal details in the livestock tab rather than a custom table.
- Manager job is now a higher priority job (placed between Warden and Handle). Managing is essential for running the colony well, so it being behind research in default priority makes it rather unlikely to happen in a busy colony. A player can always manually make it a lower priority job if they so desire.
- The list of stockpiles to pick from in the threshold trigger now splits them up into rows so you don't get an impossibly narrow selection box for each stockpile if you have more than a few.
- Mining jobs have been modified to handle chunks differently. They no longer directly allow using chunks as a resource to configure thresholds on, chunks are now instead considered a resource from which to gather stone, much like mining and building deconstruction already was. Among other changes, this means that mining jobs can now automatically mark chunks for hauling as the threshold requirements require.
- Mining has been renamed to Resource Gathering, which is a more broadly applying description of that job type.
- The UI layout of jobs has been reworked to be more flexible/less rigid.
- The rule for which suffix to use in graphs now differs between the y axis and the chapter values; this lets you do things like have both power producers/consumers (using W) and batteries (using Wd) in the same graph having the right units.
- New graphics for the basic manager desk.
- Guest animals are not included in target counts for livestock, but are still managed by job settings for things like training and area restrictions.
- Unforbid corpses before designating hunting; already dead animals are easier/faster/safer source of food and the unforbidding was previously gated behind the check for huntable animals, meaning that if there were no animals to hunt, no corpses would be unforbidden either.
- Job state changes (active/completed) now happens as part of managerial work and not magically whenever the threshold changes. This also means that jobs that enter their completed state can do cleanup of their designations, to prevent already set designations from making the stock going way above targets post-completion.
- The alerts for missing managers and work tables now feature useful actions on click.
- When we allow slaughtering trained animals, prioritize slaughtering the least trained ones first.
- Moved our own ManagerDef classes into its own project so they can't accidentally access internal features which would give them an advantage over third-party implementations. This way we make sure all the features required for making the various features are correctly accessible from the outside.
- Base the filters for the resource gathering job on the actual available minerals and materials on the map, not hard-coded thing categories.
- The list of areas to pick from in the area selectors now splits them up into rows so you don't get an impossibly narrow selection box for each area if you have more than a few.

### Fixed

- History labels now store translation keys instead of finished translations so that changing the UI language also changes the label values where appropriate.
- Threshold details window wasn't working properly, but is now fixed.
- Numerous minor interactivity and rendering bugs in the history graph and the power tab
- The power tab now properly saves and loads its history
- Render the training job selectors over multiple lines (3 jobs per line) so they're not so crowded, which is especially relevant if mods add additional TrainableDefs or uses a UI language more verbose than English.
- It is no longer possible to attempt to assign a master to animals that cannot be trained in guarding/obedience.
- Make all rendering work properly even if the "Disable tiny font" setting is enabled.
- Don't rely on a static field to know whether power has been researched. It causes issues if you start a new game without restarting the game first.
- Logic for detecting whether training had been assigned was backwards.
- Various caches used game-specific values that would persist between saves/loads and even different games that led to various odd/hard to understand bugs. These caches have been made to be per-game instance instead.
- Properly handle areas that are in use being deleted by setting them to null/unrestricted.

[Unreleased]: https://github.com/ilyvion/colony-manager-redux/compare/v0.31.1...HEAD
[0.31.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.31.0..v0.31.1
[0.31.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.30.0..v0.31.0
[0.30.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.29.0..v0.30.0
[0.29.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.28.1..v0.29.0
[0.28.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.28.0..v0.28.1
[0.28.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.27.0..v0.28.0
[0.27.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.26.1..v0.27.0
[0.26.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.26.0..v0.26.1
[0.26.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.25.0..v0.26.0
[0.25.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.24.2..v0.25.0
[0.24.2]: https://github.com/ilyvion/colony-manager-redux/compare/v0.24.1..v0.24.2
[0.24.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.24.0..v0.24.1
[0.24.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.23.0..v0.24.0
[0.23.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.22.2..v0.23.0
[0.22.2]: https://github.com/ilyvion/colony-manager-redux/compare/v0.22.1..v0.22.2
[0.22.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.22.0..v0.22.1
[0.22.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.21.0..v0.22.0
[0.21.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.20.0..v0.21.0
[0.20.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.19.1..v0.20.0
[0.19.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.19.0..v0.19.1
[0.19.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.18.0..v0.19.0
[0.18.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.17.3..v0.18.0
[0.17.3]: https://github.com/ilyvion/colony-manager-redux/compare/v0.17.2..v0.17.3
[0.17.2]: https://github.com/ilyvion/colony-manager-redux/compare/v0.17.1..v0.17.2
[0.17.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.17.0..v0.17.1
[0.17.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.16.0..v0.17.0
[0.16.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.15.0..v0.16.0
[0.15.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.14.7..v0.15.0
[0.14.7]: https://github.com/ilyvion/colony-manager-redux/compare/v0.14.6..v0.14.7
[0.14.6]: https://github.com/ilyvion/colony-manager-redux/compare/v0.14.5..v0.14.6
[0.14.5]: https://github.com/ilyvion/colony-manager-redux/compare/v0.14.4..v0.14.5
[0.14.4]: https://github.com/ilyvion/colony-manager-redux/compare/v0.14.3..v0.14.4
[0.14.3]: https://github.com/ilyvion/colony-manager-redux/compare/v0.14.2..v0.14.3
[0.14.2]: https://github.com/ilyvion/colony-manager-redux/compare/v0.14.1..v0.14.2
[0.14.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.14.0..v0.14.1
[0.14.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.13.2..v0.14.0
[0.13.2]: https://github.com/ilyvion/colony-manager-redux/compare/v0.13.1..v0.13.2
[0.13.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.13.0..v0.13.1
[0.13.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.12.4..v0.13.0
[0.12.4]: https://github.com/ilyvion/colony-manager-redux/compare/v0.12.3..v0.12.4
[0.12.3]: https://github.com/ilyvion/colony-manager-redux/compare/v0.12.2..v0.12.3
[0.12.2]: https://github.com/ilyvion/colony-manager-redux/compare/v0.12.1..v0.12.2
[0.12.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.12.0..v0.12.1
[0.12.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.11.1..v0.12.0
[0.11.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.11.0..v0.11.1
[0.11.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.10.0..v0.11.0
[0.10.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.9.0..v0.10.0
[0.9.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.8.0..v0.9.0
[0.8.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.7.0..v0.8.0
[0.7.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.6.1..v0.7.0
[0.6.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.6.0..v0.6.1
[0.6.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.5.4..v0.6.0
[0.5.4]: https://github.com/ilyvion/colony-manager-redux/compare/v0.5.3...v0.5.4
[0.5.3]: https://github.com/ilyvion/colony-manager-redux/compare/v0.5.2...v0.5.3
[0.5.2]: https://github.com/ilyvion/colony-manager-redux/compare/v0.5.1...v0.5.2
[0.5.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.5.0...v0.5.1
[0.5.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.4.4...v0.5.0
[0.4.4]: https://github.com/ilyvion/colony-manager-redux/compare/v0.4.3...v0.4.4
[0.4.3]: https://github.com/ilyvion/colony-manager-redux/compare/v0.4.2...v0.4.3
[0.4.2]: https://github.com/ilyvion/colony-manager-redux/compare/v0.4.1...v0.4.2
[0.4.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.4.0...v0.4.1
[0.4.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.2.4...v0.3.0
[0.2.4]: https://github.com/ilyvion/colony-manager-redux/compare/v0.2.3...v0.2.4
[0.2.3]: https://github.com/ilyvion/colony-manager-redux/compare/v0.2.2...v0.2.3
[0.2.2]: https://github.com/ilyvion/colony-manager-redux/compare/v0.2.1...v0.2.2
[0.2.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/ilyvion/colony-manager-redux/compare/v0.1.5...v0.2.0
[0.1.5]: https://github.com/ilyvion/colony-manager-redux/compare/v0.1.4...v0.1.5
[0.1.4]: https://github.com/ilyvion/colony-manager-redux/compare/v0.1.3...v0.1.4
[0.1.3]: https://github.com/ilyvion/colony-manager-redux/compare/v0.1.2...v0.1.3
[0.1.2]: https://github.com/ilyvion/colony-manager-redux/compare/v0.1.1...v0.1.2
[0.1.1]: https://github.com/ilyvion/colony-manager-redux/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/ilyvion/colony-manager-redux/compare/pre-redux...v0.1.0
