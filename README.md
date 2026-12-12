# GTFO 2017HUD (`GTFO_2017HUD`)

Faithfully restores the iconic curved-visor prototype HUD from the **GTFO World Premiere Gameplay Trailer (The Game Awards 2017)** directly inside GTFO as a lightweight, zero-lag client-side BepInEx 6 (IL2CPP) mod.

## In-Game Screenshots

![Stealth & Tactical HUD](https://raw.githubusercontent.com/TABOOPIRE/GTFO_2017HUD/main/screenshots/01_stealth.jpg)

![2017 Interaction Prompt Bar](https://raw.githubusercontent.com/TABOOPIRE/GTFO_2017HUD/main/screenshots/02_interaction.jpg)

![Backlit WARNING Lamp & Revive Bar](https://raw.githubusercontent.com/TABOOPIRE/GTFO_2017HUD/main/screenshots/03_warning_revive.jpg)

![Combat, Split-Crimson Squad Diamonds & Auto-Fade Loadout](https://raw.githubusercontent.com/TABOOPIRE/GTFO_2017HUD/main/screenshots/04_combat.jpg)

## Features
- **True 3D Curved Helmet Visor Camera (FrameGen-Safe)**: Dedicated Forward non-MSAA perspective camera on isolated Layer 31 for genuine 3D visor curvature & foreshortening (compatible with DLSS / FSR / XeSS / ForgeFrameGen, plus instant live `F10` toggle to 2D overlay).
- **Top-Left Warden Objective Panel**: Crisp 2017 scanline header with real-time underground depth (`FT`), mission title, and amber Zone/Item highlights.
- **Top-Center Symmetrical Health Bar & Backlit `WARNING` Lamp**: Dual-segment glowing health bar on a hairline rail that shrinks into crimson dashes and activates a backlit flashing red-orange diagonal-striped `WARNING` annunciator lamp at <=25% HP (HDR-safe tight glow).
- **Top-Right Circular Tactical Compass & Localized `SENTRY GUN STATUS`**: Smooth rotating `N/E/S/W` compass showing both your heading and all 3 teammates' live look-direction cones in squad colors + dark smoked `SENTRY GUN STATUS` panel (`Scanning for target`, `Target Aquired`, `Firing at target`, `Out of ammo` — automatically localized to English, Traditional Chinese, or Simplified Chinese matching your game language) synced to the exact bullet.
- **Zero-Blur 3D Dual-Plane Holographic Sentry Gun Counters**: Crisp, wall-occluded, distance-scaled 3D perspective ammo readouts with front/back holographic depth parallax, razor-thin tactical brackets, and live status-colored ammo bar floating cleanly above every deployed Sentry Gun — rendered through the post-process-free 3D visor camera for zero motion blur, zero TAA smear, and clear long-range readability.
- **Bottom-Left 45-Degree Squad Diamond Cards**: Prisoner helmet portraits with horizontal liquid-level health fill, authentic 2017 top-crimson / bottom-white blood-loss split & red helmet alert glow, squad color pip, callsign, and equipped class tool.
- **Bottom-Right Angled Loadout Row (Auto-Fade + 14 Dynamic Icons)**: Uniform `-45°` diagonal equipment tiles with active weapon highlight & crimson pointer wedge; reveals all owned slots briefly on weapon switch/deploy and smoothly fades inactive slots during combat. Includes dedicated white silhouette icons and exact ammo/use rules for Primary, Special, Sentry Gun, Mine Deployer, Bio Tracker, C-Foam Launcher, Medipack, Ammo Pack, Tool Refill, Disinfection Pack, Long Range Flashlight, Tripmines, Glowsticks, Grenades, Lock Melter, and Syringes.
- **2017 Sleek Interaction Prompt Bar**: Replaces the vanilla prompt with the 2017 left-aligned steel-slate scanline bar (`HOLD 'E'` + smooth hold progress fill) while keeping Bioscan/Alarm alerts intact.
- **2017 Reticle, Crimson X Hitmarker & Minimal Nameplates**: Thin 4-tick `+` reticle (auto-hides on ADS, preserves melee charge ring), crimson diagonal `×` hit/kill marker, and minimal white floating teammate names (`Name •`) with vanilla teammate hover markers cleanly disabled.
- **Bottom-Center Chat Box**: Cleanly repositions GTFO's in-game chat box to bottom-center between the squad diamonds and loadout row (automatically restores in Lobby or when toggled off).
- **Helmet Inertia & Subtle Visor Optics**: Movement sway, camera turn lag, recoil/hit micro-jolt, and subtle curved visor corner vignette.
- **Zero-Lag Sub-Canvas Architecture**: Isolated Unity Sub-Canvases, event-driven sentry tracking, zero per-frame TMP mesh rebuilds, and safe IL2CPP shell compatibility.

## In-Game Hotkeys
- **`F8`**: Toggle 2017 Prototype HUD ON / OFF
- **`F9`**: Toggle hiding Vanilla GTFO HUD ON / OFF
- **`F10`**: Switch live between 3D Perspective Visor Camera and 2D Overlay mode

## Configuration
Edit `BepInEx/config/com.gtfo.oldhud2017.cfg` after launching once to customize curvature, visor optics, auto-fade loadout timing, 2017 crosshair, nameplates, interaction prompt, bottom-center chat offsets (`ChatBottomCenter`, `ChatCenterOffsetX`, `ChatCenterOffsetY`), and hotkeys.

## Building from Source
1. Install [.NET 6 SDK](https://dotnet.microsoft.com/download/dotnet/6.0).
2. Set `GTFO_BEPINEX_DIR` (or pass `-p:BepInExDir="<path to your GTFO BepInEx folder>"`) pointing to a GTFO profile containing BepInEx 6 IL2CPP `core/` and `interop/` DLLs.
3. Run:
   ```bash
   dotnet build GTFO_2017OldHUD.csproj -c Release
   ```
4. Copy `bin/Release/net6.0/GTFO_2017OldHUD.dll` into `BepInEx/plugins/`.

## Source Code
- GitHub: https://github.com/TABOOPIRE/GTFO_2017HUD
- License: MIT
