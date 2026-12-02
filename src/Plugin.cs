using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using RoR2;
using RoR2.EntitlementManagement;
using RoR2.Skills;
using RoR2.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PickedSkills
{
    /// <summary>
    /// Right-click a locked skill in the loadout panel to unlock it without its challenge; right-click
    /// again to lock it back. The list lives in this mod's config file, never in the save, so no
    /// achievement is granted and the real challenge stays open. Picked skills get a blue outline and
    /// a padlock badge, and their tooltip names the challenge. Skins are left alone.
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "isimp.PickedSkills";
        public const string Name = "PickedSkills";
        public const string Version = "0.1.0";

        // ColorCatalog.ColorIndex.LunarItem, the game's lunar blue.
        private static readonly Color PickedBlue = new Color32(48, 127, 255, 255);
        private static readonly Color BadgeFill = new Color32(20, 22, 27, 255);

        private static ManualLogSource log;
        // The patches stay for the whole game, so the instance is kept rather than disposed.
        private static Harmony harmony;
        private static ConfigEntry<string> pickedEntry;
        private static PickList picks;
        private static HashSet<string> skillUnlockables;

        // Game members that aren't public (Loadout.BodyLoadoutManager.BodyLoadout and LoadoutPanelController.Row
        // are private nested classes). Looked up once by name; the mod patches nothing if one is missing.
        private static MethodInfo getSkillFamily, getSkillVariant, rebuildPanel;
        private static FieldInfo rowUserProfile, rowButtonContainer, lockedIconField;

        // True while the game builds a skill row (Row.FromSkillSlot), so skin rows are never touched.
        [ThreadStatic] private static int buildingSkillRow;

        private void Awake()
        {
            log = Logger;
            pickedEntry = Config.Bind("General", "PickedSkills", "",
                "Unlockable names of the skills you unlocked with this mod, comma-separated. Right-click a locked skill in the loadout to add or remove one. These skills are not in your save and give no achievement.");
            picks = PickList.Parse(pickedEntry.Value);

            Type bodyLoadout = AccessTools.Inner(AccessTools.Inner(typeof(Loadout), "BodyLoadoutManager"), "BodyLoadout");
            Type row = AccessTools.Inner(typeof(LoadoutPanelController), "Row");
            MethodInfo isLocked = AccessTools.Method(bodyLoadout, "IsSkillVariantLocked", new[] { typeof(int), typeof(UserProfile) });
            MethodInfo fromSkillSlot = AccessTools.Method(row, "FromSkillSlot");
            MethodInfo addButton = AccessTools.Method(row, "AddButton");
            getSkillFamily = AccessTools.Method(bodyLoadout, "GetSkillFamily", new[] { typeof(int) });
            getSkillVariant = AccessTools.Method(bodyLoadout, "GetSkillVariant", new[] { typeof(int) });
            rebuildPanel = AccessTools.Method(typeof(LoadoutPanelController), "Rebuild");
            rowUserProfile = AccessTools.Field(row, "userProfile");
            rowButtonContainer = AccessTools.Field(row, "buttonContainerTransform");
            lockedIconField = AccessTools.Field(typeof(LoadoutPanelController), "lockedIcon");

            var needed = new (string, object)[]
            {
                ("BodyLoadout.IsSkillVariantLocked", isLocked), ("Row.FromSkillSlot", fromSkillSlot), ("Row.AddButton", addButton),
                ("BodyLoadout.GetSkillFamily", getSkillFamily), ("BodyLoadout.GetSkillVariant", getSkillVariant),
                ("LoadoutPanelController.Rebuild", rebuildPanel), ("Row.userProfile", rowUserProfile),
                ("Row.buttonContainerTransform", rowButtonContainer), ("LoadoutPanelController.lockedIcon", lockedIconField),
            };
            bool missing = false;
            foreach (var (what, member) in needed)
            {
                if (member != null) continue;
                Logger.LogError($"The game has no {what} any more; PickedSkills changes nothing.");
                missing = true;
            }
            if (missing) return;

            harmony = new Harmony(Guid);
            harmony.Patch(isLocked, postfix: new HarmonyMethod(typeof(Plugin), nameof(IsSkillVariantLockedPostfix)));
            harmony.Patch(fromSkillSlot,
                prefix: new HarmonyMethod(typeof(Plugin), nameof(FromSkillSlotPrefix)),
                finalizer: new HarmonyMethod(typeof(Plugin), nameof(FromSkillSlotFinalizer)));
            harmony.Patch(addButton,
                prefix: new HarmonyMethod(typeof(Plugin), nameof(AddButtonPrefix)),
                postfix: new HarmonyMethod(typeof(Plugin), nameof(AddButtonPostfix)));
            Logger.LogInfo($"{picks.Names.Count} picked skill(s) in the list.");
        }

        private static SkillButtonState StateFor(UnlockableDef def, UserProfile profile, bool isSkillRow)
        {
            if (skillUnlockables == null)
            {
                skillUnlockables = new HashSet<string>();
                foreach (SkillFamily family in SkillCatalog.allSkillFamilies)
                {
                    if (!family) continue;
                    foreach (SkillFamily.Variant variant in family.variants)
                        if (variant.unlockableDef) skillUnlockables.Add(variant.unlockableDef.cachedName);
                }
            }
            string name = def.cachedName;
            bool isSkill = isSkillRow && skillUnlockables.Contains(name);
            // The game's DLC rule for skills (BodyLoadout.IsSkillVariantLocked): an expansion it needs that no local user owns.
            bool dlcMissing = def.RequiresAnyExpansion()
                && !def.CheckRequiredExpansions(e => EntitlementManager.localUserEntitlementTracker.AnyUserHasEntitlement(e.requiredEntitlement));
            return PickRules.Classify(isSkill, profile.HasUnlockable(def), picks.Contains(name), dlcMissing);
        }

        // Character select resets locked skills to the default (Loadout.EnforceUnlockables, run only on the
        // player's own game); a picked skill counts as unlocked here, so it stays selected.
        private static void IsSkillVariantLockedPostfix(object __instance, int skillSlotIndex, UserProfile userProfile, ref bool __result)
        {
            if (!__result || userProfile == null) return;
            var family = (SkillFamily)getSkillFamily.Invoke(__instance, new object[] { skillSlotIndex });
            if (!family) return;
            uint variant = (uint)getSkillVariant.Invoke(__instance, new object[] { skillSlotIndex });
            if (variant >= family.variants.Length) return;
            UnlockableDef def = family.variants[variant].unlockableDef;
            if (!def) return;
            __result = PickRules.StaysLockedInLoadout(true, StateFor(def, userProfile, isSkillRow: true));
        }

        private static void FromSkillSlotPrefix() => buildingSkillRow++;

        private static Exception FromSkillSlotFinalizer(Exception __exception)
        {
            buildingSkillRow--;
            return __exception;
        }

        // Runs after the game made one loadout button. Locked or picked skills get the right-click handler;
        // picked ones become usable by the game's rules for an unlocked skill, and get the marker.
        // For a locked skill Row.AddButton overwrites its own icon argument with the padlock (icon = lockedIcon),
        // and a postfix reads the arguments after that. The skill's icon is kept here before the game runs.
        private static void AddButtonPrefix(Sprite icon, out Sprite __state) => __state = icon;

        private static void AddButtonPostfix(object __instance, LoadoutPanelController owner, Sprite __state, string titleToken,
            string bodyToken, Color tooltipColor, UnityAction callback, string unlockableName, bool isWIP)
        {
            Sprite icon = __state;
            if (buildingSkillRow <= 0 || isWIP || string.IsNullOrEmpty(unlockableName)) return;
            try
            {
                UnlockableDef def = UnlockableCatalog.GetUnlockableDef(unlockableName);
                var profile = rowUserProfile.GetValue(__instance) as UserProfile;
                if (!def || profile == null) return;
                SkillButtonState state = StateFor(def, profile, isSkillRow: true);
                string extra = PickRules.TooltipExtra(state, def.getHowToUnlockString());
                if (extra == null) return;

                var container = (RectTransform)rowButtonContainer.GetValue(__instance);
                HGButton button = container.GetChild(container.childCount - 1).GetComponent<HGButton>();
                if (PickRules.CanToggle(state))
                {
                    var click = button.gameObject.AddComponent<PickClick>();
                    click.owner = owner;
                    click.profile = profile;
                    click.unlockableName = unlockableName;
                }

                if (state == SkillButtonState.Picked)
                {
                    ShowAsPicked(button, icon, callback);
                    SetTooltip(button, tooltipColor, Language.GetString(titleToken), Language.GetString(bodyToken) + "\n\n" + extra);
                }
                else
                {
                    // Locked: keep the game's "UNIDENTIFIED" title and challenge text, add the hint below.
                    var tooltip = button.GetComponent<TooltipProvider>();
                    if (tooltip) SetTooltip(button, tooltip.titleColor, tooltip.overrideTitleText, tooltip.overrideBodyText + "\n\n" + extra);
                }
            }
            catch (Exception e)
            {
                log.LogError($"Could not set up the loadout button for {unlockableName}: {e}");
            }
        }

        // Both texts Row.AddButton fills: the tooltip box and the description panel shown on hover.
        private static void SetTooltip(HGButton button, Color titleColor, string title, string body)
        {
            var tooltip = button.GetComponent<TooltipProvider>();
            if (tooltip)
            {
                tooltip.titleColor = titleColor;
                tooltip.overrideTitleText = title;
                tooltip.overrideBodyText = body;
            }
            Color hover = titleColor;
            hover.a = 0.2f;
            button.hoverToken = Language.GetStringFormatted("LOGBOOK_HOVER_DESCRIPTION_FORMAT", title, body, ColorUtility.ToHtmlStringRGBA(hover));
        }

        private static void ShowAsPicked(HGButton button, Sprite icon, UnityAction callback)
        {
            // Usable by the game's rules for an unlocked skill: clickable with mouse and gamepad, showing its own
            // icon. The tooltip is set by the caller.
            button.onClick.AddListener(callback);
            button.interactable = true;
            button.disableGamepadClick = false;
            button.disablePointerClick = false;
            if (button.targetGraphic is Image image) image.sprite = icon;

            // The marker: blue outline and a padlock badge centered on the bottom-right corner.
            Transform outline = button.transform.Find("BaseOutline");
            if (outline && outline.GetComponent<Image>() is Image outlineImage) outlineImage.color = PickedBlue;
            AddBadge(button.transform);
        }

        private static void AddBadge(Transform button)
        {
            RectTransform rim = NewImage("PickedSkillsBadge", button, PickedBlue, null);
            rim.anchorMin = new Vector2(0.83f, -0.19f);
            rim.anchorMax = new Vector2(1.17f, 0.19f);
            rim.offsetMin = rim.offsetMax = Vector2.zero;

            RectTransform fill = NewImage("Fill", rim, BadgeFill, null);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(2f, 2f);
            fill.offsetMax = new Vector2(-2f, -2f);

            RectTransform padlock = NewImage("Padlock", rim, Color.white, lockedIconField.GetValue(null) as Sprite);
            padlock.anchorMin = new Vector2(0.18f, 0.14f);
            padlock.anchorMax = new Vector2(0.82f, 0.86f);
            padlock.offsetMin = padlock.offsetMax = Vector2.zero;
            padlock.GetComponent<Image>().preserveAspect = true;
        }

        private static RectTransform NewImage(string name, Transform parent, Color color, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.raycastTarget = false;
            return (RectTransform)go.transform;
        }

        internal static void Toggle(LoadoutPanelController owner, UserProfile profile, string unlockableName)
        {
            UnlockableDef def = UnlockableCatalog.GetUnlockableDef(unlockableName);
            if (!def || !PickRules.CanToggle(StateFor(def, profile, isSkillRow: true))) return;

            bool nowPicked = picks.Toggle(unlockableName);
            pickedEntry.Value = picks.Serialize();
            Util.PlaySound(nowPicked ? "Play_UI_artifactSelect" : "Play_UI_artifactDeselect", RoR2Application.instance.gameObject);
            log.LogInfo($"{(nowPicked ? "Picked" : "Locked again")}: {unlockableName}");

            if (!nowPicked)
            {
                // Puts the slot back to the default skill if the one just locked was selected.
                var loadout = new Loadout();
                profile.CopyLoadout(loadout);
                loadout.EnforceUnlockables(profile);
                profile.SetLoadout(loadout);
            }
            if (owner) rebuildPanel.Invoke(owner, null);
        }

        /// <summary>Right-click on a locked or picked skill button.</summary>
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812", Justification = "Unity creates it through AddComponent.")]
        private sealed class PickClick : MonoBehaviour, IPointerClickHandler
        {
            public LoadoutPanelController owner;
            public UserProfile profile;
            public string unlockableName;

            public void OnPointerClick(PointerEventData eventData)
            {
                if (eventData.button != PointerEventData.InputButton.Right) return;
                Toggle(owner, profile, unlockableName);
            }
        }
    }
}
