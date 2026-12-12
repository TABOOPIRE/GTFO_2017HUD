using System.IO;
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GTFO_2017OldHUD
{
    /// <summary>
    /// Loads all 1080p-matched embedded PNG sprites directly from the compiled DLL assembly.
    /// Zero external files or AssetBundles required.
    /// </summary>
    internal static class ProceduralSprites
    {
        public static Sprite SolidWhite;
        public static Sprite ObjHeaderScanline;
        public static Sprite WarningFrame;
        public static Sprite WarningFrameLit;
        public static Sprite HealthGlow;
        public static Sprite CompassBgShadow;
        public static Sprite CompassPieCone;
        public static Sprite CompassPieBlue;
        public static Sprite CompassPieAmber;
        public static Sprite DiamondMask;
        public static Sprite AmmoIconPrimary;
        public static Sprite AmmoIconRifle;
        public static Sprite AmmoIconSpecial;
        public static Sprite AmmoIconTool;
        public static Sprite AmmoIconMine;
        public static Sprite AmmoIconBioTracker;
        public static Sprite AmmoIconCFoam;
        public static Sprite AmmoIconPack;
        public static Sprite AmmoIconAmmoPack;
        public static Sprite AmmoIconToolPack;
        public static Sprite AmmoIconDisinfect;
        public static Sprite AmmoIconFlashlight;
        public static Sprite AmmoIconGlowstick;
        public static Sprite AmmoIconGrenade;
        public static Sprite AmmoIconLockMelter;
        public static Sprite AmmoIconSyringe;
        public static Sprite AmmoRedWedge;
        public static Sprite ReticleTick;
        public static Sprite HitmarkerX;
        public static Sprite NameplateDot;
        public static Sprite VisorOptics;
        public static Sprite VisorCriticalEdges;
        public static Sprite PromptBarBg;
        public static Sprite[] HelmetPortraits = new Sprite[3];

        private static bool _initialized;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            SolidWhite = CreateSolidWhite();
            ObjHeaderScanline = LoadEmbedded("obj_header_scanline.png", FilterMode.Point);
            WarningFrame = LoadEmbedded("warning_frame.png");
            WarningFrameLit = LoadEmbedded("warning_frame_lit.png");
            HealthGlow = LoadEmbedded("health_glow.png");
            CompassBgShadow = LoadEmbedded("compass_bg_shadow.png");
            CompassPieCone = LoadEmbedded("compass_pie_cone.png");
            CompassPieBlue = LoadEmbedded("compass_pie_blue.png");
            CompassPieAmber = LoadEmbedded("compass_pie_amber.png");
            DiamondMask = LoadEmbedded("diamond_mask.png");
            AmmoIconPrimary = LoadEmbedded("ammo_icon_primary.png");
            AmmoIconRifle = LoadEmbedded("ammo_icon_rifle.png");
            AmmoIconSpecial = LoadEmbedded("icon_special.png");
            AmmoIconTool = LoadEmbedded("icon_tool.png");
            AmmoIconMine = LoadEmbedded("icon_mine.png");
            AmmoIconBioTracker = LoadEmbedded("icon_biotracker.png");
            AmmoIconCFoam = LoadEmbedded("icon_cfoam.png");
            AmmoIconPack = LoadEmbedded("icon_pack.png");
            AmmoIconAmmoPack = LoadEmbedded("icon_ammopack.png");
            AmmoIconToolPack = LoadEmbedded("icon_toolpack.png");
            AmmoIconDisinfect = LoadEmbedded("icon_disinfect.png");
            AmmoIconFlashlight = LoadEmbedded("icon_flashlight.png");
            AmmoIconGlowstick = LoadEmbedded("icon_glowstick.png");
            AmmoIconGrenade = LoadEmbedded("icon_grenade.png");
            AmmoIconLockMelter = LoadEmbedded("icon_lockmelter.png");
            AmmoIconSyringe = LoadEmbedded("icon_syringe.png");
            AmmoRedWedge = LoadEmbedded("ammo_red_wedge.png");
            ReticleTick = LoadEmbedded("reticle_tick.png");
            HitmarkerX = LoadEmbedded("hitmarker_x.png");
            NameplateDot = LoadEmbedded("nameplate_dot.png");
            VisorOptics = LoadEmbedded("visor_optics.png");
            VisorCriticalEdges = LoadEmbedded("visor_critical_edges.png");
            PromptBarBg = LoadEmbedded("prompt_bar_bg.png", FilterMode.Point);

            HelmetPortraits[0] = LoadEmbedded("helmet_0.png");
            HelmetPortraits[1] = LoadEmbedded("helmet_1.png");
            HelmetPortraits[2] = LoadEmbedded("helmet_2.png");
        }

        private static Sprite CreateSolidWhite()
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var pixels = new Color[16];
            for (int i = 0; i < 16; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite LoadEmbedded(string fileName, FilterMode filterMode = FilterMode.Bilinear)
        {
            var asm = Assembly.GetExecutingAssembly();
            string resName = $"GTFO_2017OldHUD.Assets.{fileName}";

            using Stream stream = asm.GetManifestResourceStream(resName);
            if (stream == null)
            {
                Plugin.Logger.LogWarning($"Embedded sprite resource not found: {resName}");
                return SolidWhite;
            }

            byte[] managedBytes = new byte[stream.Length];
            int offset = 0;
            while (offset < managedBytes.Length)
            {
                int read = stream.Read(managedBytes, offset, managedBytes.Length - offset);
                if (read <= 0) break;
                offset += read;
            }

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var il2cppBytes = new Il2CppStructArray<byte>(managedBytes);
            ImageConversion.LoadImage(tex, il2cppBytes, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = filterMode;
            tex.hideFlags = HideFlags.HideAndDontSave;

            var spr = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            spr.hideFlags = HideFlags.HideAndDontSave;
            return spr;
        }
    }
}
