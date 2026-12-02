using Xunit;

namespace PickedSkills.Tests
{
    /// <summary>What the player sees and keeps when picking, locking again and earning skills.</summary>
    public class PickRulesTests
    {
        private const string PhaseBlast = "Skills.Commando.FireShotgunBlast";
        private const string TacticalSlide = "Skills.Commando.SlideJet";
        private const string RollingThunder = "Requires 'Commando: Rolling Thunder'\n<style=cStack>As Commando, land the killing blow on an Overloading Worm.</style>";

        // What the loadout panel shows for one skill, given the save and the mod's list.
        private static SkillButtonState Show(PickList list, string unlockable, bool earned = false, bool dlcMissing = false, bool isSkill = true)
            => PickRules.Classify(isSkill, earned, list.Contains(unlockable), dlcMissing);

        [Fact]
        public void RightClickingALockedSkillLetsYouSelectIt()
        {
            var list = PickList.Parse("");
            Assert.True(PickRules.CanToggle(Show(list, PhaseBlast)));
            Assert.True(list.Toggle(PhaseBlast));
            var after = Show(list, PhaseBlast);
            Assert.Equal(SkillButtonState.Picked, after);
            Assert.False(PickRules.StaysLockedInLoadout(gameSaysLocked: true, after));
        }

        [Fact]
        public void LockedSkillYouDidNotPickStaysLocked()
        {
            var state = Show(PickList.Parse(PhaseBlast), TacticalSlide);
            Assert.Equal(SkillButtonState.Locked, state);
            Assert.True(PickRules.StaysLockedInLoadout(gameSaysLocked: true, state));
        }

        [Fact]
        public void RightClickingAPickedSkillLocksItAgain()
        {
            var list = PickList.Parse(PhaseBlast);
            Assert.True(PickRules.CanToggle(Show(list, PhaseBlast)));
            Assert.False(list.Toggle(PhaseBlast));
            var after = Show(list, PhaseBlast);
            Assert.Equal(SkillButtonState.Locked, after);
            Assert.True(PickRules.StaysLockedInLoadout(gameSaysLocked: true, after));
        }

        [Fact]
        public void SkillYouEarnedYourselfLooksNormalAndCannotBeToggled()
        {
            var once = Show(PickList.Parse(PhaseBlast), PhaseBlast, earned: true);
            var never = Show(PickList.Parse(""), PhaseBlast, earned: true);
            Assert.Equal(SkillButtonState.Earned, once);
            Assert.Equal(SkillButtonState.Earned, never);
            Assert.False(PickRules.CanToggle(once));
        }

        [Fact]
        public void DefaultSkillWithoutAChallengeIsLeftAlone()
        {
            var state = PickRules.Classify(isSkillUnlockable: false, earned: false, picked: false, dlcMissing: false);
            Assert.Equal(SkillButtonState.Untouched, state);
            Assert.False(PickRules.CanToggle(state));
            Assert.False(PickRules.StaysLockedInLoadout(gameSaysLocked: false, state));
        }

        [Fact]
        public void SkinsAreNeverPicked()
        {
            // A skin's unlockable is not a skill unlockable, even if someone wrote it into the list by hand.
            var state = Show(PickList.Parse("Skins.Commando.Alt1"), "Skins.Commando.Alt1", isSkill: false);
            Assert.Equal(SkillButtonState.Untouched, state);
            Assert.False(PickRules.CanToggle(state));
            Assert.True(PickRules.StaysLockedInLoadout(gameSaysLocked: true, state));
        }

        [Fact]
        public void SkillFromADlcYouDontOwnCannotBePicked()
        {
            var plain = Show(PickList.Parse(""), PhaseBlast, dlcMissing: true);
            var handEdited = Show(PickList.Parse(PhaseBlast), PhaseBlast, dlcMissing: true);
            Assert.Equal(SkillButtonState.LockedByDlc, plain);
            Assert.Equal(SkillButtonState.LockedByDlc, handEdited);
            Assert.False(PickRules.CanToggle(plain));
            Assert.True(PickRules.StaysLockedInLoadout(gameSaysLocked: true, handEdited));
        }

        [Fact]
        public void PickedSkillsAreStillThereAfterARestart()
        {
            var list = PickList.Parse("");
            list.Toggle(PhaseBlast);
            list.Toggle(TacticalSlide);
            var reread = PickList.Parse(list.Serialize());
            Assert.True(reread.Contains(PhaseBlast));
            Assert.True(reread.Contains(TacticalSlide));
            Assert.Equal(2, reread.Names.Count);
        }

        [Fact]
        public void HandEditedListWithSpacesAndRepeatsStillReads()
        {
            var list = PickList.Parse($"  {PhaseBlast} ,, {TacticalSlide},{PhaseBlast} , ");
            Assert.True(list.Contains(PhaseBlast));
            Assert.True(list.Contains(TacticalSlide));
            Assert.Equal(2, list.Names.Count);
            Assert.False(list.Contains(""));
            Assert.False(list.Contains(" "));
        }

        [Fact]
        public void UnpickedSkillIsGoneFromTheSavedList()
        {
            var list = PickList.Parse($"{PhaseBlast},{TacticalSlide}");
            list.Toggle(PhaseBlast);
            var reread = PickList.Parse(list.Serialize());
            Assert.False(reread.Contains(PhaseBlast));
            Assert.True(reread.Contains(TacticalSlide));
        }

        [Fact]
        public void PickedSkillTooltipNamesTheRealChallengeThatIsStillOpen()
        {
            string extra = PickRules.TooltipExtra(SkillButtonState.Picked, RollingThunder);
            Assert.Contains("not earned", extra, System.StringComparison.Ordinal);
            Assert.Contains("Commando: Rolling Thunder", extra, System.StringComparison.Ordinal);
            Assert.Contains("Overloading Worm", extra, System.StringComparison.Ordinal);
        }

        [Fact]
        public void PickedSkillTooltipSaysRightClickLocksItAgain()
        {
            string extra = PickRules.TooltipExtra(SkillButtonState.Picked, RollingThunder);
            Assert.Contains("Right-click to lock it again", extra, System.StringComparison.Ordinal);
        }

        [Fact]
        public void LockedSkillTooltipSaysRightClickUnlocksIt()
        {
            string extra = PickRules.TooltipExtra(SkillButtonState.Locked, RollingThunder);
            Assert.Contains("Right-click to unlock it", extra, System.StringComparison.Ordinal);
            Assert.Contains("No achievement", extra, System.StringComparison.Ordinal);
        }

        [Fact]
        public void DlcSkillTooltipSaysWhyItCannotBePicked()
        {
            string extra = PickRules.TooltipExtra(SkillButtonState.LockedByDlc, RollingThunder);
            Assert.Contains("DLC", extra, System.StringComparison.Ordinal);
            Assert.DoesNotContain("Right-click", extra, System.StringComparison.Ordinal);
        }

        [Fact]
        public void EarnedSkillsAndSkinsKeepTheGamesTooltip()
        {
            Assert.Null(PickRules.TooltipExtra(SkillButtonState.Earned, RollingThunder));
            Assert.Null(PickRules.TooltipExtra(SkillButtonState.Untouched, RollingThunder));
        }
    }
}
