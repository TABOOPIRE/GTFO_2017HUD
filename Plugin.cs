using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace GTFO_2017OldHUD
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BasePlugin
    {
        public const string PluginGuid = "com.gtfo.oldhud2017";
        public const string PluginName = "GTFO 2017HUD";
        public const string PluginVersion = "1.0.2";

        internal static ManualLogSource Logger;
        internal static Harmony HarmonyInstance;

        internal static ConfigEntry<bool> CfgEnabled;
        internal static ConfigEntry<bool> CfgHideVanillaHud;
        internal static ConfigEntry<float> CfgVisorCurvature;
        internal static ConfigEntry<bool> CfgUse3DVisorCamera;
        internal static ConfigEntry<bool> CfgHelmetSway;
        internal static ConfigEntry<bool> CfgShowDualAmmo;
        internal static ConfigEntry<bool> CfgAutoFadeInactiveSlots;
        internal static ConfigEntry<float> CfgInactiveSlotShowDuration;
        internal static ConfigEntry<bool> CfgShowWorldSentryAmmo;
        internal static ConfigEntry<bool> CfgEnable2017Crosshair;
        internal static ConfigEntry<bool> CfgEnable2017Nameplates;
        internal static ConfigEntry<bool> CfgEnable2017InteractPrompt;
        internal static ConfigEntry<bool> CfgEnableVisorOptics;
        internal static ConfigEntry<float> CfgVisorOpticsIntensity;
        internal static ConfigEntry<float> CfgHudOpacity;
        internal static ConfigEntry<bool> CfgChatBottomCenter;
        internal static ConfigEntry<float> CfgChatCenterOffsetX;
        internal static ConfigEntry<float> CfgChatCenterOffsetY;
        internal static ConfigEntry<float> CfgChatOffsetLines;
        internal static ConfigEntry<KeyCode> CfgToggleModKey;
        internal static ConfigEntry<KeyCode> CfgToggleVanillaKey;
        internal static ConfigEntry<KeyCode> CfgToggle3DCamKey;

        public override void Load()
        {
            Logger = Log;

            CfgEnabled = Config.Bind("General", "Enable2017HUD", true,
                "Enable the 2017 World Premiere Gameplay Trailer prototype HUD.");
            CfgHideVanillaHud = Config.Bind("General", "HideVanillaHUD", true,
                "Hide vanilla Health, Inventory, Compass, and Warden Objective widgets while 2017 HUD is active.");

            CfgVisorCurvature = Config.Bind("Visuals", "VisorCurvature", 1.0f,
                "3D perspective curved helmet visor tilt strength (0.0 = flat, 1.0 = authentic 2017 trailer curve, 1.4 = strong).");
            CfgUse3DVisorCamera = Config.Bind("Visuals", "Use3DVisorCamera", true,
                "Use a ForgeFrameGen-safe Forward 3D Perspective Camera for true curved helmet visor foreshortening (press F10 in-game to toggle 3D/2D).");
            CfgHelmetSway = Config.Bind("Visuals", "HelmetSway", true,
                "Sync 2017 visor HUD sway with GTFO first-person movement sway.");
            CfgShowDualAmmo = Config.Bind("Visuals", "ShowDualAmmo", true,
                "Show the neatly aligned diagonal loadout row (Primary, Special, Class Tool, Pack/Consumable) beside the active weapon (2017 trailer look).");
            CfgAutoFadeInactiveSlots = Config.Bind("Visuals", "AutoFadeInactiveSlots", true,
                "Authentic 2017 trailer behavior: reveal all equipment slots briefly when switching/deploying, then smoothly fade out inactive slots during combat.");
            CfgInactiveSlotShowDuration = Config.Bind("Visuals", "InactiveSlotShowDuration", 2.6f,
                "How many seconds inactive loadout slots stay visible after switching weapons or deploying a tool.");
            CfgShowWorldSentryAmmo = Config.Bind("Visuals", "ShowWorldSentryAmmo", true,
                "Mount a true 3D World-Space glowing white ammo display directly onto each deployed Sentry Gun's turret head (1:02 trailer look).");
            CfgEnable2017Crosshair = Config.Bind("Visuals", "Enable2017Crosshair", true,
                "Replace vanilla circle crosshair with the 2017 thin 4-tick cross reticle and crimson diagonal X hitmarker (1:12 trailer look).");
            CfgEnable2017Nameplates = Config.Bind("Visuals", "Enable2017Nameplates", true,
                "Replace vanilla teammate markers with 2017 minimal clean white floating names and glowing dot (0:24 / 0:52 trailer look).");
            CfgEnable2017InteractPrompt = Config.Bind("Visuals", "Enable2017InteractPrompt", true,
                "Replace vanilla interaction prompt with the 2017 sleek left-aligned scanline bar (1:02 PLACE SENTRY GUN / HOLD 'E' look).");
            CfgEnableVisorOptics = Config.Bind("Visuals", "EnableVisorOptics", true,
                "Enable subtle curved helmet-visor corner vignette and micro-scanline glass optics overlay.");
            CfgVisorOpticsIntensity = Config.Bind("Visuals", "VisorOpticsIntensity", 0.72f,
                "Opacity multiplier for the helmet-visor vignette and micro-scanline overlay (0.0 to 1.0).");
            CfgHudOpacity = Config.Bind("Visuals", "HudOpacity", 0.92f,
                "Overall translucent helmet-glass HUD opacity (0.5 to 1.0; 0.92 gives subtle 2017 visor light bleed).");
            CfgChatBottomCenter = Config.Bind("Visuals", "ChatBottomCenter", true,
                "Move the in-game chat box cleanly to the bottom-center gap between the squad diamonds and loadout row.");
            CfgChatCenterOffsetX = Config.Bind("Visuals", "ChatCenterOffsetX", 0f,
                "Horizontal fine-tune offset in pixels when ChatBottomCenter is enabled (negative = left, positive = right).");
            CfgChatCenterOffsetY = Config.Bind("Visuals", "ChatCenterOffsetY", 14f,
                "Vertical height in pixels above the bottom edge when ChatBottomCenter is enabled.");
            CfgChatOffsetLines = Config.Bind("Visuals", "ChatOffsetLines", 8.2f,
                "Fallback: number of chat line heights to lift the bottom-left chat box when ChatBottomCenter is false (0 = vanilla position).");

            CfgToggleModKey = Config.Bind("Hotkeys", "ToggleModKey", KeyCode.F8,
                "Hotkey to toggle 2017 Prototype HUD on/off in-game.");
            CfgToggleVanillaKey = Config.Bind("Hotkeys", "ToggleVanillaHudKey", KeyCode.F9,
                "Hotkey to toggle hiding the vanilla GTFO HUD panels.");
            CfgToggle3DCamKey = Config.Bind("Hotkeys", "Toggle3DVisorCameraKey", KeyCode.F10,
                "Hotkey to switch live between 3D Perspective Visor Camera and 2D Overlay mode.");

            ClassInjector.RegisterTypeInIl2Cpp<OldHud2017Controller>();

            HarmonyInstance = new Harmony(PluginGuid);
            ApplyPatchClass(typeof(PlayerGuiLayerPatches));
            ApplyPatchClass(typeof(SentryGunInstancePatches));
            ApplyPatchClass(typeof(CrosshairGuiLayerPatches));

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded! Hotkeys: {CfgToggleModKey.Value} HUD, {CfgToggleVanillaKey.Value} Vanilla, {CfgToggle3DCamKey.Value} 3D Cam.");
        }

        private void ApplyPatchClass(System.Type patchType)
        {
            try
            {
                HarmonyInstance.PatchAll(patchType);
            }
            catch (System.Exception ex)
            {
                Logger.LogError($"Failed to apply Harmony patch class {patchType.Name}: {ex}");
            }
        }
    }
}
