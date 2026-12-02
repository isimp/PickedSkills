# PickedSkills

Unlock single locked skills in the loadout without doing their challenge, and lock them again whenever you like. Your save and your achievements are never touched, and a picked skill stays marked, so you always know which skills you earned yourself.

## AI notice

Most of PickedSkills was written by Claude Code (Anthropic), which did the heavy lifting on implementation and design. Heads-up so you can judge for yourself.

## Using it

In character select, open the *Loadout* tab and right-click a locked skill to unlock it. Right-click it again to lock it back, and if it was selected, the slot returns to the default skill. The tooltip of every locked skill says so as well.

A picked skill has a blue outline and a padlock on its corner, and its tooltip names the challenge that still unlocks it for real. Once you complete that challenge, the skill is a normal unlock and the marker goes away. Skins are left alone, and so are skills from a DLC you don't own. Picking needs a mouse, as a controller has no right-click.

## Your save and achievements

PickedSkills keeps its list in its own config file and never writes to your save, so picking a skill grants no achievement, on Steam or in the game, and changes nothing in the logbook. Without the mod, picked skills are locked again and character select puts their slots back to the default skill.

## Multiplayer

Only the player who wants it needs it. The game checks loadout unlocks on each player's own computer, so you can join or host lobbies where nobody else has it.

## Settings

The picked skills are listed in `BepInEx/config/isimp.PickedSkills.cfg` by their unlockable names, separated by commas. Right-clicking keeps the list up to date, and editing it by hand works too.

## More

Technical notes and build instructions are on GitHub at https://github.com/isimp/PickedSkills
