# Technical notes

## Where the picks live

The picked skills are the `PickedSkills` entry in `BepInEx/config/isimp.PickedSkills.cfg`, a comma-separated list of unlockable names such as `Skills.Commando.FireShotgunBlast`. Spaces and repeats are ignored when it is read. Nothing is written to the user profile, so the game's unlockables, achievements and stats never change, and the game's own achievement check (`UserAchievementManager`) never sees a picked skill as unlocked.

## What a skill button shows

`src/PickRules.cs` decides, from four facts, what a skill button is:

| State | When |
|---|---|
| `Untouched` | No unlockable behind it (a default skill), or not a skill at all (a skin). |
| `Earned` | The save has its unlockable. |
| `LockedByDlc` | Its unlockable needs a DLC no local user owns, by the game's rule in `BodyLoadout.IsSkillVariantLocked`. |
| `Picked` | In the list, otherwise locked. |
| `Locked` | Otherwise. |

Only `Picked` and `Locked` can be toggled. The same file holds the text added to each tooltip. The rules have no game types, and `tests/PickedSkills.Tests` checks them.

## How it changes the game

PickedSkills patches three of the game's methods with Harmony. The classes are private, so the members are looked up by name at start; if one is missing after a game update, the log names it and nothing is patched.

`Loadout.BodyLoadoutManager.BodyLoadout.IsSkillVariantLocked` gets a postfix that counts a picked skill as unlocked. It is called only from `Loadout.EnforceUnlockables`, which character select runs on the player's own game (`CharacterSelectController.RebuildLocal`), and it is what would otherwise reset a picked skill to the default. Nothing on the host checks a player's loadout against their unlocks, so other players do not need the mod.

`LoadoutPanelController.Row.FromSkillSlot` gets a prefix and finalizer that mark a skill row as being built, so `Row.AddButton`, which builds skin buttons too, only acts inside skill rows.

`LoadoutPanelController.Row.AddButton` gets a prefix and a postfix. For a locked skill the method replaces its own `icon` argument with the padlock before the postfix reads the arguments, so the prefix keeps the skill's icon. The postfix adds the right-click handler to locked and picked buttons, appends the tooltip line, and makes a picked skill's button usable by the game's rules for an unlocked skill: the click callback, pointer and gamepad clicks, its own icon and tooltip. It then colours the button's `BaseOutline` with the game's lunar item colour (48, 127, 255) and adds a padlock badge made from the game's `lockedIcon` sprite, centred on the bottom-right corner.

A right-click updates the list and saves the config. Locking a skill again also runs `Loadout.EnforceUnlockables` on the player's loadout, so a selected skill falls back to the default, and then rebuilds the panel.

## Limits

Right-click is the only way to toggle, so a controller cannot pick skills. Another mod that reads unlocks straight from the save sees picked skills as locked.

## Building

```powershell
dotnet build -c Release -p:Ror2Dir="D:\SteamLibrary\steamapps\common\Risk of Rain 2" -p:ProfileDir="$env:APPDATA\com.kesomannen.gale\riskofrain2\profiles\Default"
```

`Ror2Dir` falls back to the `ROR2_DIR` environment variable and then to the default Steam folder, `ProfileDir` to Gale's *Default* profile. A local build copies `PickedSkills.dll` into the profile's `BepInEx/plugins/isimp-PickedSkills`. With `-p:LibsDir=lib` it builds against the metadata-only stubs in `lib/` instead and deploys nothing, which is what CI does.

The unit tests run with `dotnet test tests/PickedSkills.Tests`.
