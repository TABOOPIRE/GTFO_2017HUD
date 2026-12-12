using System;
using System.Collections.Generic;
using HarmonyLib;
using Player;
using UnityEngine;

namespace GTFO_2017OldHUD
{
    /// <summary>
    /// Live runtime bridge populated ONLY by proven-safe Harmony postfixes on PlayerGuiLayer,
    /// SentryGunInstance, and CrosshairGuiLayer. Zero Harmony patches on PUI_GameEventLog or
    /// short non-virtual IL2CPP helpers.
    /// </summary>
    internal static class HudDataBridge
    {
        public class TrackedSentry
        {
            public SentryGunInstance Instance;
            public bool IsLocal;
            public float LastAmmoFloat = -1f;
            public int CachedBullets = -1;
            public float NextScreenReadTime;

            // True 3D World-Space 2017 Turret Screen state (directly on SentryGunScreen.m_ammoText!)
            public bool ScreenCapturedOrig;
            public bool ScreenStyled2017;
            public Vector3 OrigLocalPos;
            public Vector3 OrigLocalScale;
            public float OrigFontSize;
            public float OrigCharSpacing;
            public TMPro.TextAlignmentOptions OrigAlignment;
            public TMPro.FontStyles OrigFontStyle;
            public GameObject BackingPlateObj;
        }

        public static Vector3 MovementSway = Vector3.zero;
        public static float LastHealthRel = 1.0f;
        public static float DamageFlashAlpha = 0f;

        // 2017 Reticle spread kick & Crimson X Hitmarker state
        public static float ReticleKick = 0f;
        public static float HitmarkerTimer = 0f;
        public static float HitmarkerDuration = 0.20f;
        public static Color HitmarkerColor = new Color(0.96f, 0.20f, 0.16f, 1f);
        public static float HitmarkerScaleBoost = 1.0f;

        public static readonly Dictionary<IntPtr, TrackedSentry> ActiveSentries = new Dictionary<IntPtr, TrackedSentry>(8);

        public static void RegisterSentry(SentryGunInstance sentry, PlayerAgent owner)
        {
            if (sentry == null) return;
            IntPtr ptr = sentry.Pointer;
            if (ActiveSentries.TryGetValue(ptr, out var existing))
            {
                existing.Instance = sentry;
                if (!existing.IsLocal)
                {
                    try
                    {
                        if (owner != null && owner.IsLocallyOwned) existing.IsLocal = true;
                        else if (sentry.m_belongsToBackpack != null && sentry.m_belongsToBackpack.IsLocal) existing.IsLocal = true;
                    }
                    catch { }
                }
                return;
            }

            bool isLocal = false;
            try
            {
                if (owner != null && owner.IsLocallyOwned) isLocal = true;
                else if (sentry.m_belongsToBackpack != null && sentry.m_belongsToBackpack.IsLocal) isLocal = true;
            }
            catch { }

            ActiveSentries[ptr] = new TrackedSentry
            {
                Instance = sentry,
                IsLocal = isLocal
            };
        }

        public static void UnregisterSentry(SentryGunInstance sentry)
        {
            if (sentry == null) return;
            ActiveSentries.Remove(sentry.Pointer);
        }

        public static void TriggerHitmarker(bool isWeakspot, bool noDamage, bool isKill)
        {
            if (isKill)
            {
                HitmarkerColor = new Color(1.0f, 0.14f, 0.10f, 1f);
                HitmarkerDuration = 0.28f;
                HitmarkerTimer = 0.28f;
                HitmarkerScaleBoost = 1.32f;
            }
            else if (noDamage)
            {
                HitmarkerColor = new Color(0.70f, 0.78f, 0.84f, 0.82f);
                HitmarkerDuration = 0.16f;
                HitmarkerTimer = 0.16f;
                HitmarkerScaleBoost = 0.92f;
            }
            else if (isWeakspot)
            {
                HitmarkerColor = new Color(1.0f, 0.24f, 0.14f, 1f);
                HitmarkerDuration = 0.22f;
                HitmarkerTimer = 0.22f;
                HitmarkerScaleBoost = 1.22f;
            }
            else
            {
                HitmarkerColor = new Color(0.95f, 0.28f, 0.20f, 0.95f);
                HitmarkerDuration = 0.18f;
                HitmarkerTimer = 0.18f;
                HitmarkerScaleBoost = 1.05f;
            }
        }

        public static void ResetLevel()
        {
            MovementSway = Vector3.zero;
            LastHealthRel = 1.0f;
            DamageFlashAlpha = 0f;
            ReticleKick = 0f;
            HitmarkerTimer = 0f;
            ActiveSentries.Clear();
        }
    }

    [HarmonyPatch(typeof(PlayerGuiLayer))]
    internal static class PlayerGuiLayerPatches
    {
        [HarmonyPatch(nameof(PlayerGuiLayer.Setup))]
        [HarmonyPostfix]
        private static void Setup_Postfix()
        {
            OldHud2017Controller.EnsureInstance();
        }

        [HarmonyPatch(nameof(PlayerGuiLayer.OnLevelCleanup))]
        [HarmonyPostfix]
        private static void OnLevelCleanup_Postfix()
        {
            HudDataBridge.ResetLevel();
        }

        [HarmonyPatch(nameof(PlayerGuiLayer.ApplyMovementSway))]
        [HarmonyPostfix]
        private static void ApplyMovementSway_Postfix(Vector3 sway)
        {
            HudDataBridge.MovementSway = sway;
        }

        [HarmonyPatch(nameof(PlayerGuiLayer.UpdateHealth))]
        [HarmonyPostfix]
        private static void UpdateHealth_Postfix(float health)
        {
            if (health < HudDataBridge.LastHealthRel - 0.015f)
            {
                HudDataBridge.DamageFlashAlpha = 0.65f;
            }
            HudDataBridge.LastHealthRel = health;
        }
    }

    [HarmonyPatch(typeof(SentryGunInstance))]
    internal static class SentryGunInstancePatches
    {
        [HarmonyPatch(nameof(SentryGunInstance.CheckIsSetup))]
        [HarmonyPostfix]
        private static void CheckIsSetup_Postfix(SentryGunInstance __instance)
        {
            if (__instance != null && __instance.gameObject != null && __instance.gameObject.activeInHierarchy)
                HudDataBridge.RegisterSentry(__instance, null);
        }

        [HarmonyPatch(nameof(SentryGunInstance.SyncedTurnOn))]
        [HarmonyPostfix]
        private static void SyncedTurnOn_Postfix(SentryGunInstance __instance, PlayerAgent agent)
        {
            HudDataBridge.RegisterSentry(__instance, agent);
        }

        [HarmonyPatch(nameof(SentryGunInstance.SyncedTurnOff))]
        [HarmonyPostfix]
        private static void SyncedTurnOff_Postfix(SentryGunInstance __instance)
        {
            HudDataBridge.UnregisterSentry(__instance);
        }

        [HarmonyPatch(nameof(SentryGunInstance.SyncedPickup))]
        [HarmonyPostfix]
        private static void SyncedPickup_Postfix(SentryGunInstance __instance)
        {
            HudDataBridge.UnregisterSentry(__instance);
        }

        [HarmonyPatch(nameof(SentryGunInstance.OnDespawn))]
        [HarmonyPostfix]
        private static void OnDespawn_Postfix(SentryGunInstance __instance)
        {
            HudDataBridge.UnregisterSentry(__instance);
        }
    }

    [HarmonyPatch(typeof(CrosshairGuiLayer))]
    internal static class CrosshairGuiLayerPatches
    {
        [HarmonyPatch(nameof(CrosshairGuiLayer.ShowHitIndicator))]
        [HarmonyPostfix]
        private static void ShowHitIndicator_Postfix(bool isWeakspot, bool isFriendly, bool noDamage)
        {
            if (isFriendly) return;
            HudDataBridge.TriggerHitmarker(isWeakspot, noDamage, false);
        }

        [HarmonyPatch(nameof(CrosshairGuiLayer.ShowDeathIndicator))]
        [HarmonyPostfix]
        private static void ShowDeathIndicator_Postfix()
        {
            HudDataBridge.TriggerHitmarker(true, false, true);
        }

        [HarmonyPatch(nameof(CrosshairGuiLayer.PopCircleCrosshair))]
        [HarmonyPostfix]
        private static void PopCircleCrosshair_Postfix(float pop)
        {
            HudDataBridge.ReticleKick = Mathf.Clamp(HudDataBridge.ReticleKick + Mathf.Max(0.45f, pop * 0.6f), 0f, 1.8f);
        }
    }
}
