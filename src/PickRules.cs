using System.Collections.Generic;

namespace PickedSkills
{
    public enum SkillButtonState
    {
        /// <summary>No challenge behind it (a default skill) or not a skill at all (a skin): the mod leaves it alone.</summary>
        Untouched,
        /// <summary>Unlocked in the save by its challenge.</summary>
        Earned,
        /// <summary>Unlocked by the player with this mod, challenge still open.</summary>
        Picked,
        /// <summary>Locked; can be picked.</summary>
        Locked,
        /// <summary>Needs a DLC the player doesn't own; the mod never unlocks it.</summary>
        LockedByDlc,
    }

    public static class PickRules
    {
        public static SkillButtonState Classify(bool isSkillUnlockable, bool earned, bool picked, bool dlcMissing)
        {
            if (!isSkillUnlockable) return SkillButtonState.Untouched;
            if (earned) return SkillButtonState.Earned;
            if (dlcMissing) return SkillButtonState.LockedByDlc;
            return picked ? SkillButtonState.Picked : SkillButtonState.Locked;
        }

        public static bool CanToggle(SkillButtonState state)
            => state == SkillButtonState.Picked || state == SkillButtonState.Locked;

        /// <summary>The game's loadout check, with picked skills counted as unlocked.</summary>
        public static bool StaysLockedInLoadout(bool gameSaysLocked, SkillButtonState state)
            => gameSaysLocked && state != SkillButtonState.Picked;

        /// <summary>
        /// Text added under the game's tooltip text, or null to leave the game's tooltip as it is.
        /// howToUnlock is the game's own challenge text; a locked skill's tooltip shows it already.
        /// </summary>
        public static string TooltipExtra(SkillButtonState state, string howToUnlock)
        {
            switch (state)
            {
                case SkillButtonState.Locked:
                    return "<style=cSub>Right-click to unlock it with PickedSkills. No achievement; the challenge stays open.</style>";
                case SkillButtonState.Picked:
                    return "<color=#307FFF>Unlocked by you with PickedSkills, not earned yet.</color>\n" + howToUnlock
                        + "\n<style=cSub>Right-click to lock it again.</style>";
                case SkillButtonState.LockedByDlc:
                    return "<style=cSub>Needs a DLC you don't own, so PickedSkills can't unlock it.</style>";
                default:
                    return null;
            }
        }
    }

    /// <summary>The unlockable names the player picked, as stored in the config file (comma-separated).</summary>
    public sealed class PickList
    {
        private readonly List<string> names = new List<string>();

        public IReadOnlyList<string> Names => names;

        public static PickList Parse(string text)
        {
            var list = new PickList();
            if (string.IsNullOrEmpty(text)) return list;
            foreach (string part in text.Split(','))
            {
                string name = part.Trim();
                if (name.Length > 0 && !list.names.Contains(name)) list.names.Add(name);
            }
            return list;
        }

        public string Serialize() => string.Join(",", names);

        public bool Contains(string name) => !string.IsNullOrEmpty(name) && names.Contains(name);

        /// <summary>Adds or removes the name; returns true when it is picked afterwards.</summary>
        public bool Toggle(string name)
        {
            if (names.Remove(name)) return false;
            names.Add(name);
            return true;
        }
    }
}
