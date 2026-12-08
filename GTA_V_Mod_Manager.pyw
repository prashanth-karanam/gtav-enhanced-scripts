import os
import json
import glob
import shutil
import subprocess
import webbrowser
import tkinter as tk
from tkinter import ttk, messagebox, simpledialog, scrolledtext, filedialog

GAME_DIR = r"C:\Program Files (x86)\Steam\steamapps\common\Grand Theft Auto V Enhanced"
MANAGER_DIR = os.path.join(GAME_DIR, "mod-manager")
DISABLED_DIR = os.path.join(MANAGER_DIR, "disabled")
PROFILES_DIR = os.path.join(MANAGER_DIR, "profiles")
OIV_DIR = os.path.join(GAME_DIR, "oiv-packages")
CODEWALKER_EXE = os.path.join(GAME_DIR, "tools", "CodeWalker", "CodeWalker RPF Explorer.exe")

os.makedirs(DISABLED_DIR, exist_ok=True)
os.makedirs(PROFILES_DIR, exist_ok=True)

MODS = [
    {
        "id": "openrpf",
        "name": "OpenRPF (Master mods\\ Folder Switch)",
        "category": "Core Tools",
        "toggleable": True,
        "files": ["OpenRPF.asi"],
        "configs": [],
        "url": "https://www.gta5-mods.com/tools/openrpf-openiv-asi-for-gta-v-enhanced",
        "controls": "Automatic (no hotkeys).",
        "what": (
            "Master switch for everything inside your mods\\ folder (Drive V, Combat Camera, Euphoria, "
            "Remastered Map, Add-on Supercars, HUD DLCs).\n\n"
            "Turn OFF to instantly bypass all RPF/DLC mods without deleting anything."
        ),
    },
    {
        "id": "packfile_adjuster",
        "name": "Packfile Limit Adjuster Enhanced (Required)",
        "category": "Core Tools",
        "toggleable": True,
        "files": ["PackFileLimitAdjusterEnhanced.asi", "PackfileLimitAdjusterEnhanced.ini"],
        "configs": ["PackfileLimitAdjusterEnhanced.ini"],
        "url": "https://www.gta5-mods.com/scripts/packfile-limit-adjuster-enhanced",
        "controls": "Automatic (keep ACTIVE alongside add-on DLCs & custom gameconfig.xml).",
        "what": (
            "Raises GTA V Enhanced's RPF packfile list ceiling from 3,846 to 13,000 (paired with expanded "
            "gameconfig.xml pools in mods\\update\\update.rpf) so add-on vehicles and DLCs don't overflow."
        ),
    },
    {
        "id": "shvdn",
        "name": "ScriptHookV .NET Enhanced",
        "category": "Core Tools",
        "toggleable": True,
        "files": [
            "ScriptHookVDotNet.asi",
            "ScriptHookVDotNet.ini",
            "ScriptHookVDotNet2.dll",
            "ScriptHookVDotNet3.dll",
            "MinHook.x64.dll",
        ],
        "configs": ["ScriptHookVDotNet.ini"],
        "url": "https://www.gta5-mods.com/tools/script-hook-v-net-enhanced",
        "controls": "Console/Reload key configurable in ScriptHookVDotNet.ini.",
        "what": (
            "Required runtime for all .NET C# script mods in scripts\\ (GTA VI HUD, 3D MiniMap, "
            "Driving Mode Selection, Home Ownership, Open World Interiors, Camera Flinch)."
        ),
    },
    {
        "id": "menyoo",
        "name": "Menyoo 2.0 Trainer",
        "category": "Core Tools",
        "toggleable": True,
        "files": ["Menyoo.asi", "menyooStuff"],
        "configs": ["menyooStuff\\menyooConfig.ini"],
        "url": "https://www.gta5-mods.com/scripts/menyoo-2-0",
        "controls": "Press F8 to open/close Menyoo. Backspace = back, Enter = select.",
        "what": (
            "Full trainer & Spooner spawner. Spawn Leonida cars, change weather/time, heal, teleport, or customize peds."
        ),
    },
    {
        "id": "gtavi_hud",
        "name": "GTA VI-Inspired HUD + Gameplay Suite",
        "category": "GTA 6 UI & HUD",
        "toggleable": True,
        "files": [
            "ViPreload.asi",
            "scripts\\GTA6Hud.dll",
            "scripts\\GTA6Hud.ini",
            "scripts\\Hud",
            "scripts\\ViExtras.dll",
            "scripts\\ViExtras.ini",
            "scripts\\ViExtras",
            "scripts\\ViCrouch.dll",
            "scripts\\ViCrouch.ini",
            "scripts\\ViWasted.dll",
            "scripts\\ViWasted.ini",
            "scripts\\ViCustoms.dll",
            "scripts\\ViCustoms.ini",
            "scripts\\ViCustoms",
            "scripts\\ViSwitch.dll",
        ],
        "configs": [
            "scripts\\GTA6Hud.ini",
            "scripts\\ViExtras.ini",
            "scripts\\ViCrouch.ini",
            "scripts\\ViWasted.ini",
            "scripts\\ViCustoms.ini",
        ],
        "oiv_file": "1_GTA-VI-Inspired-HUD-2.8.2-Enhanced.oiv",
        "oiv_name": "GTA VI-Inspired HUD 2.8.2 (GTA V Enhanced)",
        "oiv_check": ["mods\\update\\x64\\dlcpacks\\vihud\\dlc.rpf"],
        "url": "https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/releases/tag/v2.8.2",
        "controls": "Pause Menu / HUD Options; C/Ctrl for crouch & prone; Character wheel for M/F/T/Jason/Lucia.",
        "what": (
            "GTA 6 HUD, weapon wheel, wanted stars, Vice City loading screens, crouch & prone crawling (ViCrouch), "
            "Wasted/Busted (ViWasted), Leonida Customs (ViCustoms), focus/binoculars/nitrous/honor (ViExtras), "
            "and character switching (ViSwitch)."
        ),
    },
    {
        "id": "gtavi_minimap",
        "name": "GTA VI 3D MiniMap (ViMinimap)",
        "category": "GTA 6 UI & HUD",
        "toggleable": True,
        "files": [
            "ViMinimap.asi",
            "scripts\\ViMinimap.dll",
            "scripts\\MiniMap.heights",
            "scripts\\MiniMap.levels",
            "scripts\\MiniMap.settings",
            "scripts\\MiniMap.water",
        ],
        "configs": ["scripts\\MiniMap.settings"],
        "oiv_file": "1_GTA-VI-Inspired-HUD-2.8.2-Enhanced.oiv",
        "oiv_name": "GTA VI-Inspired HUD 2.8.2 (GTA V Enhanced)",
        "oiv_check": ["scripts\\ViMinimap.dll"],
        "url": "https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/releases/tag/v2.8.2",
        "controls": "Configured via scripts\\MiniMap.settings and HUD Options.",
        "what": "Renders a GTA 6-style 3D building minimap with depth, custom water colors, and fullscreen support.",
    },
    {
        "id": "camera_flinch",
        "name": "GTA VI Camera Flinch",
        "category": "Gameplay & Physics",
        "toggleable": True,
        "files": ["scripts\\BulletNearMissFlinch.cs", "scripts\\BulletNearMissFlinch.ini"],
        "configs": ["scripts\\BulletNearMissFlinch.ini"],
        "url": "https://www.gta5-mods.com/scripts/gta-vi-camera-flinch",
        "controls": "Automatic during gunfights (configurable in BulletNearMissFlinch.ini).",
        "what": "Adds subtle GTA 6-style camera flinch and shake when bullets fly near your character.",
    },
    {
        "id": "weapon_heat",
        "name": "Red Hot Barrel FX (Muzzle & Silencer Glow)",
        "category": "Gameplay & Physics",
        "toggleable": True,
        "files": ["scripts\\WeaponHeat.cs", "scripts\\WeaponHeat.ini"],
        "configs": ["scripts\\WeaponHeat.ini"],
        "staged_path": "scripts",
        "controls": "Automatic while firing (no hotkeys). Tune in WeaponHeat.ini.",
        "what": (
            "Barrels, muzzle tips and silencers glow red hot under sustained fire: each weapon heats "
            "up separately on its own timer, goes from dull red to bright orange with a warm glow on "
            "the gun and hands, smokes when very hot, then cools back down when you stop shooting."
        ),
    },
    {
        "id": "universal_suppressor",
        "name": "Suppressor For Everyone (Auto Silencer On Every Gun)",
        "category": "Gameplay & Physics",
        "toggleable": True,
        "files": ["scripts\\UniversalSuppressor.cs", "scripts\\UniversalSuppressor.ini"],
        "configs": ["scripts\\UniversalSuppressor.ini"],
        "staged_path": "scripts",
        "controls": "Automatic - every gun you own or pick up gets its can fitted. Tune in UniversalSuppressor.ini.",
        "what": (
            "Fits each weapon's own suppressor the moment you own it, so pistols, SMGs, rifles, "
            "snipers and MGs all fire quiet without touching the weapon wheel. DLC guns included, "
            "and it re-fits after a switch, respawn or pickup."
        ),
    },
    {
        "id": "driving_modes",
        "name": "Driving Mode Selection (Eco/Comfort/Sport)",
        "category": "Gameplay & Physics",
        "toggleable": True,
        "files": [
            "scripts\\Driving Mode Selection.dll",
            "scripts\\Driving Mode Selection.xml",
            "scripts\\Driving Mode Selection",
        ],
        "configs": ["scripts\\Driving Mode Selection.xml"],
        "url": "https://www.gta5-mods.com/scripts/driving-mode-selection",
        "controls": "Press Numpad 1 (key 97 in Driving Mode Selection.xml) while driving.",
        "what": "Switch driving profiles on the fly between Eco, Comfort, and Sport modes with HUD icons.",
    },
    {
        "id": "home_ownership",
        "name": "Home Ownership V",
        "category": "Gameplay & Physics",
        "toggleable": True,
        "files": ["scripts\\HomeOwnership.dll", "scripts\\HomeOwnership.ini"],
        "configs": ["scripts\\HomeOwnership.ini"],
        "url": "https://www.gta5-mods.com/scripts/home-ownership-v-own-a-safehouse",
        "controls": "Walk up to apartment/house blips on the map to buy and enter.",
        "what": "Lets Michael, Franklin, and Trevor buy and own safehouses across Los Santos.",
    },
    {
        "id": "open_interiors",
        "name": "Open World Interiors",
        "category": "Gameplay & Physics",
        "toggleable": True,
        "files": ["scripts\\OpenWorldInteriors.dll", "scripts\\OpenWorldInteriors.ini"],
        "configs": ["scripts\\OpenWorldInteriors.ini"],
        "url": "https://www.gta5-mods.com/scripts/open-world-interiors-restaurants-fast-food-hospitals-diners-laundromats-nightclubs-gyms-bite",
        "controls": "Visit restaurant, diner, gym, hospital, laundromat & nightclub blips on the map.",
        "what": "Opens dozens of enterable interiors across the map (restaurants, diners, gyms, hospitals, nightclubs).",
    },
    {
        "id": "store_robbery",
        "name": "Store Robbery Enhanced (Safes & Stalker)",
        "category": "Gameplay & Physics",
        "toggleable": True,
        "files": ["scripts\\StoreRobberyEnhanced.dll"],
        "configs": [],
        "url": "https://www.gta5-mods.com/scripts/store-robbery-enhanced-fastburst",
        "controls": "Enter any convenience store, aim at the clerk, crack safes, and watch your phone for Stalker texts.",
        "what": (
            "Overhauls convenience store robberies for GTA V Enhanced: safe-cracking mini-game, "
            "dynamic clerk reactions, cooldowns, achievements, and a 350+ message Stalker system."
        ),
    },
    {
        "id": "eyefind_plus",
        "name": "Eyefind+ Real Internet (Phone Browser)",
        "category": "GTA 6 UI & HUD",
        "toggleable": True,
        "files": [
            "scripts\\EyefindPlus.dll",
            "scripts\\EyefindPlus",
            "scripts\\Microsoft.Web.WebView2.Core.dll",
            "scripts\\Microsoft.Web.WebView2.WinForms.dll",
        ],
        "configs": ["scripts\\EyefindPlus\\EyefindPlus.ini", "scripts\\EyefindPlus\\assets\\shortcuts.txt"],
        "url": "https://www.gta5-mods.com/scripts/eyefind-real-internet-mod-gta-v-enhanced",
        "controls": "Open phone -> bottom-right slot -> Enter. F11 = resize, Ctrl+L = address bar, Esc = back.",
        "what": (
            "Turns your in-game mobile phone into a real web browser (Google, YouTube, Wikipedia, etc.) "
            "powered by Edge WebView2."
        ),
    },
    {
        "id": "safehouse_reloaded",
        "name": "Safehouse Reloaded (Apartments & Garages)",
        "category": "Gameplay & Physics",
        "toggleable": True,
        "files": [
            "scripts\\SafehousesReloaded.dll",
            "scripts\\SafeHousesReloaded",
            "scripts\\HKHModHelperNew.dll",
            "scripts\\HKHModHelper",
        ],
        "configs": ["scripts\\SafeHousesReloaded\\Main.ini"],
        "url": "https://www.gta5-mods.com/scripts/safehouse-reloaded-a-expansion-to-spa",
        "controls": "Visit Dynasty 8 / apartment blips on the map to buy high-end apartments, stilt houses & garages.",
        "what": (
            "Adds buyable GTA Online-style apartments, stilt houses, 10-car garages, wardrobe/drinking/smoke interactions, "
            "and heist setups to Story Mode."
        ),
    },
    {
        "id": "dealership_mgmt",
        "name": "Dealership Management (Car Empire)",
        "category": "World & Vehicles",
        "toggleable": True,
        "files": ["scripts\\Dealership Management.dll", "scripts\\NativeUI.dll"],
        "configs": [],
        "url": "https://www.gta5-mods.com/scripts/dealership-management",
        "controls": "Look for Dealership Management prompts/blips to buy showrooms, stock cars, and negotiate with customers.",
        "what": (
            "Run your own car dealership empire: buy showrooms, negotiate prices with AI buyers, hire guards/CCTV, "
            "run black-market imports and car auctions."
        ),
    },
    {
        "id": "supercars",
        "name": "GTA 6 Enhanced Supercars Pack (4 Hypercars)",
        "category": "World & Vehicles",
        "toggleable": True,
        "files": [
            "mods\\update\\x64\\dlcpacks\\tour26",
            "mods\\update\\x64\\dlcpacks\\kars",
            "mods\\update\\x64\\dlcpacks\\lrsv27",
            "mods\\update\\x64\\dlcpacks\\mlas",
        ],
        "configs": [],
        "url": "https://www.gta5-mods.com/vehicles/2026-bugatti-tourbillon-add-on",
        "controls": (
            "Spawn via Menyoo (F8 -> Vehicle Options -> Vehicle Spawner -> Input Model):\n"
            "• tour26  (2026 Bugatti Tourbillon)\n"
            "• lrsv27  (2027 Lamborghini Revuelto SV)\n"
            "• mlas    (2025 McLaren Artura Spider — hold H for roof)\n"
            "• kars    (Koenigsegg Agera RS)"
        ),
        "what": (
            "4 lightweight Gen9 Enhanced hypercars (~110 MB total): Bugatti Tourbillon, "
            "Lamborghini Revuelto SV, McLaren Artura Spider, and Koenigsegg Agera RS."
        ),
    },
    {
        "id": "sound_pack",
        "name": "Immersive Sound Pack [Optional — Test Manually]",
        "category": "World & Vehicles",
        "toggleable": True,
        "files": [
            "mods\\x64\\audio\\sfx\\RESIDENT.rpf",
            "mods\\x64\\audio\\sfx\\WEAPONS_PLAYER.rpf",
        ],
        "configs": [],
        "url": "https://www.gta5-mods.com/weapons/chino-sound-pack-64ff9415-6b66-4b03-b865-2ecb1b1e3f65",
        "controls": "Automatic (requires OpenRPF active). Excluded from Activate All for stability.",
        "what": "Replaces gunfire and combat SFX. Kept excluded from Activate All so you can toggle & test safely.",
    },
    {
        "id": "vremastered",
        "name": "GTA V Remastered: Enhanced",
        "category": "World & Vehicles",
        "toggleable": True,
        "files": ["mods\\update\\x64\\dlcpacks\\vremastered"],
        "configs": [],
        "oiv_file": "2_GTA6_Core_Enhanced.oiv",
        "url": "https://www.gta5-mods.com/maps/gta-v-remastered-enhanced",
        "controls": "Automatic (requires OpenRPF active).",
        "what": "Overhauls Los Santos & Blaine County with denser palm trees, bushes, props, and vegetation.",
    },
    {
        "id": "drivev",
        "name": "Drive V 7.5 (Enhanced Handling)",
        "category": "World & Vehicles",
        "toggleable": False,
        "oiv_file": "2_GTA6_Core_Enhanced.oiv",
        "oiv_name": "GTA 6 Core Enhanced Pack (Combat Cam + DriveV Enhanced + Remastered)",
        "oiv_check": ["mods\\update\\update.rpf"],
        "configs": [],
        "url": "https://www.gta5-mods.com/vehicles/drive-v-realistic-driving-car-handling",
        "controls": "Automatic (toggle OpenRPF OFF to disable).",
        "what": "Installs Drive V's Enhanced Handling (handling.meta + mpg9ec) for realistic vehicle weight and physics.",
    },
    {
        "id": "combat_cam",
        "name": "GTA VI Combat Camera",
        "category": "World & Vehicles",
        "toggleable": False,
        "oiv_file": "2_GTA6_Core_Enhanced.oiv",
        "oiv_name": "GTA 6 Core Enhanced Pack (Combat Cam + DriveV Enhanced + Remastered)",
        "oiv_check": ["mods\\update\\update.rpf"],
        "configs": [],
        "url": "https://www.gta5-mods.com/misc/gta-vi-combat-camera-enhanced",
        "controls": "Automatic when aiming weapons (toggle OpenRPF OFF to disable).",
        "what": "Replaces cameras.ymt for a tighter, heavier over-the-shoulder aiming camera inspired by GTA 6.",
    },
    {
        "id": "nexus_weapons",
        "name": "Lore Friendly Weapons Pack (Nexus #1769)",
        "category": "External",
        "toggleable": False,
        "detect_globs": ["mods\\update\\x64\\dlcpacks\\*weapon*"],
        "configs": [],
        "url": "https://www.nexusmods.com/gta5enhanced/mods/1769",
        "controls": "Click 'Open Mod Page' -> download in Opera -> click 'Install Mod File' above.",
        "what": "Curated Gen9 lore-friendly weapon pack for GTA V Enhanced.\n\nRequires your Nexus Mods login in Opera to download.",
    },
    {
        "id": "nexus_carpack",
        "name": "Addon Carpack V1 — 50 Cars (1.5 GB, Nexus #100)",
        "category": "External",
        "toggleable": False,
        "detect_globs": ["mods\\update\\x64\\dlcpacks\\*carpack*"],
        "configs": [],
        "url": "https://www.nexusmods.com/gta5enhanced/mods/100",
        "controls": "Click 'Open Mod Page' -> download .oiv in Opera -> click 'Install Mod File' above.",
        "what": "50 real-life add-on cars packaged for GTA V Enhanced (1.5 GB instead of the 6 GB V2 pack).\n\nRequires your Nexus Mods login in Opera to download.",
    },
    {
        "id": "nve",
        "name": "NaturalVision Enhanced (Razed)",
        "category": "External",
        "toggleable": False,
        "detect_globs": ["*NaturalVision*", "mods\\update\\x64\\dlcpacks\\nve*"],
        "configs": [],
        "url": "https://razedmods.com/gtavenhanced",
        "controls": "Automatic graphics overhaul once downloaded & installed.",
        "what": "Ray-traced graphics, lighting, weather, and volumetric clouds overhaul.\n\nDownload manually from razedmods.com/gtavenhanced.",
    },
    {
        "id": "lwe",
        "name": "Lively World Expansion",
        "category": "External",
        "toggleable": False,
        "detect_globs": ["mods\\update\\x64\\dlcpacks\\*lwe*", "mods\\update\\x64\\dlcpacks\\*lively*"],
        "configs": [],
        "url": "https://livelyworldexpansion.com/",
        "controls": "Automatic world expansion once downloaded & installed.",
        "what": "Adds overgrown foliage and expanded roadside environmental details.\n\nAvailable via creator's Patreon.",
    },
    {
        "id": "kinkynudes",
        "name": "KinkyNudes Bodies + 23 Menyoo Outfits (RoseCreations)",
        "category": "Character & Skins",
        "toggleable": False,
        "staged_path": "mod-manager\\packs\\KinkyNudes\\kinkynudes",
        "lock_note": "Staged - 1 GUI step: Gen9 convert",
        "lock_help": (
            "This pack is Legacy (Gen8): .ydd v165 / .ytd v13. Your working packs are\n"
            "Gen9 (.ydd v159 / .ytd v5), and Enhanced will not run with Gen8 drawables.\n\n"
            "Everything else is prepared:\n"
            "  mod-manager\\packs\\KinkyNudes\\gen9_in   - 175 loose files, ready\n"
            "  mod-manager\\packs\\KinkyNudes\\gen9_out  - converter output folder\n\n"
            "Run 'Convert KinkyNudes To Gen9.bat' in that folder, point the converter at\n"
            "gen9_in -> gen9_out, press Convert. Then the pack can be repacked, installed\n"
            "to mods\\update\\x64\\dlcpacks\\kinkynudes and added to dlclist.xml.\n\n"
            "The 23 Menyoo outfits are already installed in menyooStuff\\Outfit."
        ),
        "files": [],
        "configs": [],
        "url": "",
        "controls": "Menyoo: F8 -> Player -> Wardrobe -> Outfits (outfits are installed already).",
        "what": (
            "RoseCreations nude body pack for mp_m / mp_f freemode peds: one dlc.rpf "
            "(Games Original Skins variant, 1.0 GB) plus 23 ready-made Menyoo outfits "
            "(bikinis, milf/BBM bodies, male variants, reserved slot).\n\n"
            "Outfits: installed and usable now. Bodies: all 175 resources are Gen8 and "
            "have been extracted to gen9_in, ready for the one-click Gen9 conversion."
        ),
    },
    {
        "id": "rosecreations_models",
        "name": "KinkyBodies Premium v7 Models (FiveM resource - RoseCreations)",
        "category": "Character & Skins",
        "toggleable": False,
        "staged_path": "mod-manager\\packs\\RoseCreations-EnhancedModelsFM\\EnhancedModelsFM",
        "lock_note": "FiveM-only - no SP pack",
        "lock_help": (
            "This is a FiveM resource (fxmanifest.lua + stream\\), not a single-player pack.\n\n"
            "For GTA V Enhanced it would have to be converted to Gen9 and repacked as\n"
            "mods\\update\\x64\\dlcpacks\\rosecreationskins\\dlc.rpf with the two ped variation\n"
            "metas plus a dlclist.xml entry. Until then use it on a FiveM server, or use the\n"
            "KinkyNudes dlc for story mode."
        ),
        "files": [],
        "configs": [],
        "url": "",
        "controls": "Not loadable in story mode yet - FiveM only (ensure EnhancedModelsFM in server.cfg).",
        "what": (
            "Newer v7 freemode bodies: 412 stream files, 60+ nude tops for females, extra "
            "torso and maternity options, tattoo-friendly textures, jiggle physics, and male "
            "body sizes from original to ripped.\n\n"
            "Kept as source. Story mode needs Gen9 conversion + a dlc.rpf wrapper."
        ),
    },
    {
        "id": "customanims",
        "name": "CustomAnimations Add-On (base for every pose pack)",
        "category": "Poses & Animations",
        "toggleable": False,
        "detect_globs": ["mods\\update\\x64\\dlcpacks\\customanims*"],
        "lock_note": "Manual download + OpenIV",
        "lock_help": (
            "Pose packs ship .ycd animation clips that must live inside the customanims\n"
            "dlcpack: mods\\update\\x64\\dlcpacks\\customanims\\dlc.rpf\\x64\\anim\\ingame\\\n\n"
            "Install this dlcpack once (OpenIV or its .oiv), then drop each pose pack's .ycd\n"
            "clips in and paste its readme lines into menyooStuff\\FavouriteAnims.xml."
        ),
        "configs": [],
        "url": "https://www.gta5-mods.com/misc/custom-animations-add-on-customanims",
        "controls": "Install once; every pose pack below reuses it.",
        "what": (
            "Empty add-on animation DLC that pose packs drop their .ycd clips into, so your\n"
            "game folders stay clean. Required before any pose pack works."
        ),
    },
    {
        "id": "pose_girl",
        "name": "Girl Pose Pack (female poses)",
        "category": "Poses & Animations",
        "toggleable": False,
        "detect_globs": ["menyooStuff\\FavouriteAnims.xml"],
        "lock_note": "Manual download",
        "lock_help": (
            "Download the pack, drop its .ycd files into the customanims dlcpack (or\n"
            "patchday4ng), then paste the lines from its readme.txt into\n"
            "menyooStuff\\FavouriteAnims.xml and pick the pose in Menyoo."
        ),
        "configs": ["menyooStuff\\FavouriteAnims.xml"],
        "url": "https://www.gta5-mods.com/misc/girl-pose-pack",
        "controls": "Menyoo F8 -> Player -> Animation Player -> Favourite Anims.",
        "what": (
            "Female model poses (bikini / glam style), 12 MB, by Seimen187er for Menyoo scenes.\n\n"
            "Needs CustomAnimations Add-On + Menyoo (both listed here)."
        ),
    },
    {
        "id": "pose_male",
        "name": "Male Pose Pack #4",
        "category": "Poses & Animations",
        "toggleable": False,
        "detect_globs": ["menyooStuff\\FavouriteAnims.xml"],
        "lock_note": "Manual download",
        "lock_help": (
            "Install with CustomAnimations: drag the .ycd clips into the customanims dlcpack,\n"
            "then paste the line from its favoriteanims.txt into\n"
            "menyooStuff\\FavouriteAnims.xml. Clips are for mp_m / mp_f, not Franklin."
        ),
        "configs": ["menyooStuff\\FavouriteAnims.xml"],
        "url": "https://www.gta5-mods.com/misc/male-pose-pack-4",
        "controls": "Menyoo F8 -> Player -> Animation Player -> Favourite Anims.",
        "what": "Male MP poses (16 MB, 2025) for Menyoo scenes. MP male/female only - not Franklin.",
    },
    {
        "id": "pose_calyx",
        "name": "Calyx's Model Pose Pack (male + female)",
        "category": "Poses & Animations",
        "toggleable": False,
        "detect_globs": ["menyooStuff\\FavouriteAnims.xml"],
        "lock_note": "Manual download",
        "lock_help": (
            "Same flow as the other pose packs: .ycd clips into the customanims dlcpack,\n"
            "readme lines into menyooStuff\\FavouriteAnims.xml. Ships example Spooner scenes\n"
            "you can open straight from Menyoo."
        ),
        "configs": ["menyooStuff\\FavouriteAnims.xml"],
        "url": "https://www.gta5-mods.com/misc/calyx-s-model-pose-pack-1",
        "controls": "Menyoo F8 -> Player -> Animation Player -> Favourite Anims.",
        "what": "6 editorial/model poses for both genders plus example scenes (455 KB, 2026).",
    },
    {
        "id": "cayo_loader",
        "name": "Cayo Perico Loader (Online island in Story Mode)",
        "category": "Maps & Islands",
        "toggleable": False,
        "detect_globs": ["scripts\\*ayo*"],
        "lock_note": "Manual download",
        "lock_help": (
            "Script mod: drop its .dll into scripts\\. Needs ScriptHookVDotNet Enhanced and\n"
            "LemonUI.SHVDN3 - both already installed in this setup."
        ),
        "configs": [],
        "url": "https://www.gta5-mods.com/scripts/simple-cayo-perico-loader",
        "controls": "Press F7 in game for the loader menu.",
        "what": (
            "Loads the GTA Online Cayo Perico island into story mode with a LemonUI menu -\n"
            "an instant extra island to explore with your GTA 6 HUD and minimap."
        ),
    },
    {
        "id": "desert_island",
        "name": "Desert Island [Add-On]",
        "category": "Maps & Islands",
        "toggleable": False,
        "detect_globs": ["mods\\update\\x64\\dlcpacks\\mma2"],
        "lock_note": "Manual download + dlclist",
        "lock_help": (
            "Put the mma2 folder in mods\\update\\x64\\dlcpacks, then add\n"
            "<Item>dlcpacks:/mma2/</Item> to mods\\update\\update.rpf\\common\\data\\dlclist.xml."
        ),
        "configs": [],
        "url": "https://www.gta5-mods.com/maps/desert-island",
        "controls": "Fly / boat out past the coast; needs OpenRPF active (it is).",
        "what": "Small military island add-on (runway, bunkers, docks) placed off the map for exploring.",
    },
    {
        "id": "private_island",
        "name": "Private Island [Add-On]",
        "category": "Maps & Islands",
        "toggleable": False,
        "detect_globs": ["mods\\update\\x64\\dlcpacks\\private*"],
        "lock_note": "Manual download + dlclist",
        "lock_help": (
            "Copy the pack folder into mods\\update\\x64\\dlcpacks, add its line to dlclist.xml\n"
            "(OpenIV: mods > update.rpf > common > data > dlclist), and drop the included\n"
            "Private Island Vehicles.xml into menyooStuff\\Spooner to spawn the props."
        ),
        "configs": [],
        "url": "https://libertycity.net/files/gta-5/226233-private-island-add-on.html",
        "controls": "Menyoo F8 -> Object Spooner -> Saved Files -> load the island scene.",
        "what": "Designer villa island with dock, beach and buildings, plus a Menyoo Spooner scene for the props.",
    },
    {
        "id": "inhabited_island",
        "name": "New Inhabited Island (Menyoo Spooner scene)",
        "category": "Maps & Islands",
        "toggleable": False,
        "detect_globs": ["menyooStuff\\Spooner\\ISLAND.xml"],
        "lock_note": "Manual download (XML only)",
        "lock_help": (
            "No rpf editing needed: unzip and drop ISLAND.xml into menyooStuff\\Spooner,\n"
            "then load it from Menyoo's Object Spooner. Boats at the pier are frozen -\n"
            "right-click and untick 'Frozen in place' before driving them."
        ),
        "configs": [],
        "url": "https://libertycity.net/files/gta-5/235213-new-inhabited-island.html",
        "controls": "Menyoo F8 -> Object Spooner -> Saved Files -> ISLAND.xml.",
        "what": "Residential island with club building, dock and vehicles, delivered as a Menyoo scene - easiest island to add.",
    },
    {
        "id": "largo_hillio",
        "name": "Largo Hillio Enhanced (island + national forest)",
        "category": "Maps & Islands",
        "toggleable": False,
        "detect_globs": ["mods\\update\\x64\\dlcpacks\\*largo*"],
        "lock_note": "Manual download (Nexus)",
        "lock_help": (
            "Nexus port of the Largo Hillio island to Enhanced. Needs OpenRPF (installed) and\n"
            "HeapAdjuster Enhanced; the author recommends the Expanded & Enhanced gameconfig.\n"
            "Install the .oiv, then add the dlcpack to dlclist.xml if it is not done for you."
        ),
        "configs": [],
        "url": "https://www.nexusmods.com/gta5enhanced/mods/147",
        "controls": "Fly north-west from Los Santos over Rushmore Bridge.",
        "what": (
            "Full nature island (Largo Hillio National Forest, Crescent Cove) joined to the\n"
            "mainland by a bridge - built for GTA V Enhanced, so it loads without conversion."
        ),
    },
    {
        "id": "windy_city",
        "name": "Windy City Enhanced (brand-new city map)",
        "category": "Maps & Islands",
        "toggleable": False,
        "detect_globs": ["mods\\update\\x64\\dlcpacks\\*windy*"],
        "lock_note": "Manual download (Nexus)",
        "lock_help": (
            "Huge total-conversion map for Enhanced. Warning: the full version REPLACES the\n"
            "Los Santos map (engine limit), so install it only when you want to explore\n"
            "somewhere completely different, and keep a profile without it."
        ),
        "configs": [],
        "url": "https://www.nexusmods.com/gta5enhanced/mods/140",
        "controls": "Spawn anywhere - the map replaces Los Santos in the full version.",
        "what": (
            "City from Race Driver GRID 2 ported to Enhanced. Extremely large and slightly\n"
            "unstable; the complete-map build removes Los Santos and Blaine County."
        ),
    },
]

BUILTIN_PRESETS = {
    "Clean GTA 6 (Recommended)": {
        "enable": [
            "openrpf", "packfile_adjuster", "shvdn", "menyoo", "gtavi_hud", "gtavi_minimap",
            "camera_flinch", "driving_modes", "vremastered", "supercars", "eyefind_plus",
            "open_interiors", "safehouse_reloaded", "store_robbery",
        ],
        "disable": [
            "home_ownership", "dealership_mgmt", "sound_pack",
        ],
    },
    "Full GTA 6 + Extras": {
        "enable": [
            "openrpf", "packfile_adjuster", "shvdn", "menyoo", "gtavi_hud", "gtavi_minimap",
            "camera_flinch", "driving_modes", "home_ownership", "open_interiors",
            "vremastered", "supercars", "store_robbery", "eyefind_plus",
            "safehouse_reloaded", "dealership_mgmt",
        ],
        "disable": ["sound_pack"],
    },
    "Lightweight / High FPS": {
        "enable": [
            "openrpf", "packfile_adjuster", "shvdn", "menyoo", "gtavi_hud", "gtavi_minimap",
            "camera_flinch", "driving_modes", "weapon_heat", "universal_suppressor",
        ],
        "disable": ["vremastered", "open_interiors", "home_ownership", "sound_pack", "supercars", "dealership_mgmt"],
    },
    "Vanilla / All Mods OFF": {
        "enable": [],
        "disable": [m["id"] for m in MODS if m["toggleable"]],
    },
}


def path_exists_any(rel_paths):
    return any(os.path.exists(os.path.join(GAME_DIR, rel)) for rel in rel_paths)


def disabled_exists_any(mod_id, rel_paths):
    base = os.path.join(DISABLED_DIR, mod_id)
    return any(os.path.exists(os.path.join(base, rel)) for rel in rel_paths)


def detect_glob(patterns):
    return any(glob.glob(os.path.join(GAME_DIR, pat)) for pat in patterns)


def get_mod_status(mod):
    if mod.get("staged_path") and mod.get("lock_note"):
        if os.path.isdir(os.path.join(GAME_DIR, mod["staged_path"])):
            return "STAGED (NEEDS GEN9)", "#f59e0b"
        return "PACK MISSING", "#ef4444"
    if mod["toggleable"]:
        files = mod.get("files", [])
        is_active = path_exists_any(files)
        is_disabled = disabled_exists_any(mod["id"], files)
        if is_active:
            if "oiv_file" in mod and mod.get("oiv_check") and not path_exists_any(mod["oiv_check"]):
                return "NEEDS OIV", "#f59e0b"
            return "ACTIVE", "#22c55e"
        if is_disabled:
            return "DISABLED", "#94a3b8"
        if "oiv_file" in mod:
            return "NEEDS OIV", "#f59e0b"
        return "NOT INSTALLED", "#ef4444"
    if "detect_globs" in mod:
        return ("INSTALLED", "#22c55e") if detect_glob(mod["detect_globs"]) else ("MANUAL DOWNLOAD", "#f59e0b")
    if "oiv_file" in mod:
        if mod.get("oiv_check") and path_exists_any(mod["oiv_check"]):
            return "ACTIVE (OpenRPF)", "#22c55e"
        return "INSTALL VIA OIV", "#38bdf8"
    return "UNKNOWN", "#94a3b8"


def move_path(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    if os.path.exists(dst):
        if os.path.isdir(dst) and os.path.isdir(src):
            shutil.copytree(src, dst, dirs_exist_ok=True)
            shutil.rmtree(src)
            return
        os.remove(dst)
    shutil.move(src, dst)


def enable_mod(mod):
    if not mod["toggleable"]:
        return False, "Controlled by OpenRPF (or external)."
    base = os.path.join(DISABLED_DIR, mod["id"])
    moved = 0
    for rel in mod.get("files", []):
        src = os.path.join(base, rel)
        dst = os.path.join(GAME_DIR, rel)
        if os.path.exists(src):
            move_path(src, dst)
            moved += 1
    if os.path.isdir(base):
        shutil.rmtree(base, ignore_errors=True)
    return moved > 0, ("Activated!" if moved else "Already active or not installed.")


def disable_mod(mod):
    if not mod["toggleable"]:
        return False, "Controlled by OpenRPF (or external)."
    base = os.path.join(DISABLED_DIR, mod["id"])
    moved = 0
    for rel in mod.get("files", []):
        src = os.path.join(GAME_DIR, rel)
        dst = os.path.join(base, rel)
        if os.path.exists(src):
            move_path(src, dst)
            moved += 1
    return moved > 0, ("Disabled!" if moved else "Already disabled.")


class ModManagerApp(tk.Tk):
    def __init__(self):
        super().__init__()
        self.title("GTA 6 — Mod Manager (GTA V Enhanced)")
        self.geometry("1160x730")
        self.minsize(980, 620)
        self.configure(bg="#0f172a")

        self.selected_mod = None
        self.filter_var = tk.StringVar()
        self.category_var = tk.StringVar(value="All")
        self.filter_var.trace_add("write", lambda *_: self.refresh_list())

        self._build_styles()
        self._build_ui()
        self.refresh_presets_menu()
        self.refresh_list()

    def _build_styles(self):
        style = ttk.Style(self)
        style.theme_use("clam")
        style.configure("Treeview", background="#1e293b", foreground="#e2e8f0",
                        fieldbackground="#1e293b", rowheight=30, borderwidth=0,
                        font=("Segoe UI", 10))
        style.configure("Treeview.Heading", background="#0f172a", foreground="#94a3b8",
                        font=("Segoe UI", 9, "bold"), borderwidth=0)
        style.map("Treeview", background=[("selected", "#2563eb")], foreground=[("selected", "#ffffff")])

    def _build_ui(self):
        # Header
        hdr = tk.Frame(self, bg="#0b1120", pady=12, padx=16)
        hdr.pack(fill="x")
        tk.Label(hdr, text="GTA 6 — MOD MANAGER (GTA V ENHANCED)", bg="#0b1120", fg="#f8fafc",
                 font=("Segoe UI", 15, "bold")).pack(side="left")
        tk.Label(hdr, text="Double-click any mod to toggle  |  Use Presets for 1-click switching",
                 bg="#0b1120", fg="#64748b", font=("Segoe UI", 9)).pack(side="right")

        # Top Action Bar
        bar = tk.Frame(self, bg="#131c31", pady=10, padx=16)
        bar.pack(fill="x")

        btns = [
            ("Activate All", "#16a34a", self.on_activate_all),
            ("Deactivate All", "#dc2626", self.on_deactivate_all),
            ("Install Mod File (.oiv/.zip)", "#0d9488", self.on_install_file),
            ("Manage OIVs", "#0284c7", self.on_manage_oivs),
            ("CodeWalker", "#0369a1", self.on_open_codewalker),
            ("Logs", "#475569", self.on_view_logs),
            ("Folder", "#334155", lambda: os.startfile(GAME_DIR)),
            ("Launch GTA 6", "#7c3aed", self.on_launch_game),
        ]
        for text, color, cmd in btns:
            tk.Button(bar, text=text, bg=color, fg="#ffffff", activebackground=color,
                      activeforeground="#ffffff", relief="flat", padx=11, pady=6,
                      font=("Segoe UI", 9, "bold"), cursor="hand2", command=cmd).pack(side="left", padx=(0, 7))

        # Presets Bar
        pbar = tk.Frame(self, bg="#0f172a", pady=6, padx=16)
        pbar.pack(fill="x")
        tk.Label(pbar, text="Preset Profile:", bg="#0f172a", fg="#94a3b8", font=("Segoe UI", 9, "bold")).pack(side="left", padx=(0, 8))
        self.preset_var = tk.StringVar(value="Clean GTA 6 (Recommended)")
        self.preset_combo = ttk.Combobox(pbar, textvariable=self.preset_var, state="readonly", width=30)
        self.preset_combo.pack(side="left", padx=(0, 8))

        tk.Button(pbar, text="Apply Preset", bg="#2563eb", fg="#fff", relief="flat", padx=10, pady=3,
                  font=("Segoe UI", 9, "bold"), cursor="hand2", command=self.on_apply_preset).pack(side="left", padx=(0, 6))
        tk.Button(pbar, text="Save Current as Preset...", bg="#334155", fg="#e2e8f0", relief="flat", padx=10, pady=3,
                  font=("Segoe UI", 9), cursor="hand2", command=self.on_save_preset).pack(side="left", padx=(0, 6))
        tk.Button(pbar, text="Refresh", bg="#334155", fg="#e2e8f0", relief="flat", padx=10, pady=3,
                  font=("Segoe UI", 9), cursor="hand2", command=self.refresh_list).pack(side="right")

        # Main Split Pane
        main = tk.Frame(self, bg="#0f172a", padx=16, pady=8)
        main.pack(fill="both", expand=True)

        # Left Panel: Filter + Mod Table
        left = tk.Frame(main, bg="#0f172a")
        left.pack(side="left", fill="both", expand=True, padx=(0, 12))

        search_row = tk.Frame(left, bg="#0f172a", pady=4)
        search_row.pack(fill="x")
        tk.Label(search_row, text="Search:", bg="#0f172a", fg="#94a3b8", font=("Segoe UI", 9)).pack(side="left", padx=(0, 6))
        tk.Entry(search_row, textvariable=self.filter_var, bg="#1e293b", fg="#f8fafc",
                 insertbackground="#f8fafc", relief="flat", font=("Segoe UI", 10)).pack(side="left", fill="x", expand=True, ipady=4, padx=(0, 10))

        cats = ["All", "Core Tools", "GTA 6 UI & HUD", "Gameplay & Physics", "World & Vehicles", "Character & Skins", "Poses & Animations", "Maps & Islands", "External"]
        cat_box = ttk.Combobox(search_row, textvariable=self.category_var, values=cats, state="readonly", width=18)
        cat_box.pack(side="right")
        cat_box.bind("<<ComboboxSelected>>", lambda *_: self.refresh_list())

        cols = ("name", "category", "status")
        self.tree = ttk.Treeview(left, columns=cols, show="headings", selectmode="browse")
        self.tree.heading("name", text="Mod Name")
        self.tree.heading("category", text="Category")
        self.tree.heading("status", text="Status")
        self.tree.column("name", width=330)
        self.tree.column("category", width=150)
        self.tree.column("status", width=140, anchor="center")
        tree_wrap = tk.Frame(left, bg="#0f172a")
        tree_wrap.pack(fill="both", expand=True, pady=(6, 0))
        tree_scroll = ttk.Scrollbar(tree_wrap, orient="vertical", command=self.tree.yview)
        self.tree.configure(yscrollcommand=tree_scroll.set)
        tree_scroll.pack(side="right", fill="y")
        self.tree.pack(side="left", fill="both", expand=True)
        self.tree.bind("<<TreeviewSelect>>", self.on_select)
        self.tree.bind("<Double-1>", lambda e: self.on_toggle_selected())
        self.tree.bind("<MouseWheel>", lambda e: self.tree.yview_scroll(int(-1 * (e.delta / 120)), "units"))
        self.tree.bind("<Button-4>", lambda e: self.tree.yview_scroll(-1, "units"))
        self.tree.bind("<Button-5>", lambda e: self.tree.yview_scroll(1, "units"))

        # Right Panel: Details Inspector
        right = tk.Frame(main, bg="#1e293b", width=400, padx=16, pady=16)
        right.pack(side="right", fill="y")
        right.pack_propagate(False)

        self.det_title = tk.Label(right, text="Select a mod", bg="#1e293b", fg="#f8fafc",
                                  font=("Segoe UI", 13, "bold"), wraplength=365, justify="left", anchor="w")
        self.det_title.pack(fill="x")

        self.det_status = tk.Label(right, text="", bg="#1e293b", fg="#38bdf8",
                                   font=("Segoe UI", 10, "bold"), anchor="w", pady=4)
        self.det_status.pack(fill="x")

        tk.Label(right, text="WHAT IT DOES", bg="#1e293b", fg="#64748b",
                 font=("Segoe UI", 8, "bold"), anchor="w").pack(fill="x", pady=(10, 2))
        self.det_what = tk.Label(right, text="", bg="#1e293b", fg="#cbd5e1",
                                 font=("Segoe UI", 10), wraplength=365, justify="left", anchor="w")
        self.det_what.pack(fill="x")

        tk.Label(right, text="CONTROLS / USAGE", bg="#1e293b", fg="#64748b",
                 font=("Segoe UI", 8, "bold"), anchor="w").pack(fill="x", pady=(12, 2))
        self.det_ctrl = tk.Label(right, text="", bg="#1e293b", fg="#e2e8f0",
                                 font=("Segoe UI", 10), wraplength=365, justify="left", anchor="w")
        self.det_ctrl.pack(fill="x")

        btn_box = tk.Frame(right, bg="#1e293b")
        btn_box.pack(side="bottom", fill="x", pady=(12, 0))

        self.btn_toggle = tk.Button(btn_box, text="Activate / Disable", bg="#2563eb", fg="#ffffff",
                                    relief="flat", pady=8, font=("Segoe UI", 10, "bold"),
                                    cursor="hand2", command=self.on_toggle_selected)
        self.btn_toggle.pack(fill="x", pady=(0, 8))

        self.btn_cfg = tk.Button(btn_box, text="Edit Mod Config (.ini / .xml)", bg="#0f766e", fg="#ffffff",
                                 relief="flat", pady=6, font=("Segoe UI", 9, "bold"),
                                 cursor="hand2", command=self.on_edit_config)
        self.btn_cfg.pack(fill="x", pady=(0, 8))

        self.btn_web = tk.Button(btn_box, text="Open Mod Page / Download", bg="#334155", fg="#e2e8f0",
                                 relief="flat", pady=6, font=("Segoe UI", 9),
                                 cursor="hand2", command=self.on_open_url)
        self.btn_web.pack(fill="x")

        self.footer = tk.Label(self, text="Ready — All GTA 6 mods installed & managed.",
                               bg="#0b1120", fg="#94a3b8", anchor="w", padx=16, pady=6, font=("Segoe UI", 9))
        self.footer.pack(fill="x")

    def _get_all_presets(self):
        presets = dict(BUILTIN_PRESETS)
        for f in sorted(os.listdir(PROFILES_DIR)):
            if f.endswith(".json"):
                try:
                    with open(os.path.join(PROFILES_DIR, f), "r", encoding="utf-8") as fp:
                        presets[os.path.splitext(f)[0]] = json.load(fp)
                except Exception:
                    pass
        return presets

    def refresh_presets_menu(self):
        names = list(self._get_all_presets().keys())
        self.preset_combo["values"] = names
        if self.preset_var.get() not in names and names:
            self.preset_var.set(names[0])

    def on_apply_preset(self):
        name = self.preset_var.get()
        preset = self._get_all_presets().get(name)
        if not preset:
            return
        en_set = set(preset.get("enable", []))
        dis_set = set(preset.get("disable", []))
        for mod in MODS:
            if not mod["toggleable"]:
                continue
            if mod["id"] in en_set:
                enable_mod(mod)
            elif mod["id"] in dis_set:
                disable_mod(mod)
        self.footer.config(text=f"Applied preset: {name}")
        self.refresh_list()
        self.on_select()

    def on_save_preset(self):
        name = simpledialog.askstring("Save Preset", "Enter a name for your current mod setup:", parent=self)
        if not name:
            return
        safe_name = "".join(c for c in name if c.isalnum() or c in " _-").strip()
        if not safe_name:
            return
        enable_ids = []
        disable_ids = []
        for mod in MODS:
            if not mod["toggleable"]:
                continue
            st, _ = get_mod_status(mod)
            if st == "ACTIVE":
                enable_ids.append(mod["id"])
            else:
                disable_ids.append(mod["id"])
        out_path = os.path.join(PROFILES_DIR, f"{safe_name}.json")
        with open(out_path, "w", encoding="utf-8") as f:
            json.dump({"enable": enable_ids, "disable": disable_ids}, f, indent=2)
        self.refresh_presets_menu()
        self.preset_var.set(safe_name)
        self.footer.config(text=f"Saved custom preset '{safe_name}'!")

    def refresh_list(self):
        q = self.filter_var.get().strip().lower()
        cat = self.category_var.get()
        prev_id = self.selected_mod["id"] if self.selected_mod else None
        for item in self.tree.get_children():
            self.tree.delete(item)

        for mod in MODS:
            if cat != "All" and mod["category"] != cat:
                continue
            if q and q not in mod["name"].lower() and q not in mod["category"].lower() and q not in mod["what"].lower():
                continue
            status, color = get_mod_status(mod)
            tag = f"st_{mod['id']}"
            self.tree.tag_configure(tag, foreground=color)
            self.tree.insert("", "end", iid=mod["id"], values=(mod["name"], mod["category"], status), tags=(tag,))

        if prev_id and self.tree.exists(prev_id):
            self.tree.selection_set(prev_id)
            self.tree.see(prev_id)
        elif self.tree.get_children():
            self.tree.selection_set(self.tree.get_children()[0])

    def on_select(self, _event=None):
        sel = self.tree.selection()
        if not sel:
            return
        mod = next((m for m in MODS if m["id"] == sel[0]), None)
        if not mod:
            return
        self.selected_mod = mod
        status, color = get_mod_status(mod)
        self.det_title.config(text=mod["name"])
        self.det_status.config(text=f"Status: {status}", fg=color)
        self.det_what.config(text=mod["what"])
        self.det_ctrl.config(text=mod["controls"])

        if not mod["toggleable"]:
            self.btn_toggle.config(text=mod.get("lock_note", "Controlled via OpenRPF / OIV"), state="disabled", bg="#475569")
        elif status == "ACTIVE":
            self.btn_toggle.config(text="Disable This Mod", state="normal", bg="#dc2626")
        else:
            self.btn_toggle.config(text="Activate This Mod", state="normal", bg="#16a34a")

        has_cfg = any(
            os.path.exists(os.path.join(GAME_DIR, c)) or os.path.exists(os.path.join(DISABLED_DIR, mod["id"], c))
            for c in mod.get("configs", [])
        )
        self.btn_cfg.config(state="normal" if has_cfg else "disabled", bg="#0f766e" if has_cfg else "#334155")
        if mod.get("url"):
            self.btn_web.config(text="Open Mod Page / Download", state="normal")
        elif mod.get("staged_path"):
            self.btn_web.config(text="Open Pack Folder", state="normal")
        else:
            self.btn_web.config(text="Open Mod Page / Download", state="disabled")

    def on_toggle_selected(self):
        if not self.selected_mod:
            return
        mod = self.selected_mod
        status, _ = get_mod_status(mod)
        if not mod["toggleable"]:
            messagebox.showinfo("Info", mod.get("lock_help", "This mod is inside update.rpf or external.\nToggle OpenRPF OFF to disable mods\\ overrides, or use 'Manage OIVs'."))
            return
        ok, msg = disable_mod(mod) if status == "ACTIVE" else enable_mod(mod)
        self.footer.config(text=f"{mod['name']}: {msg}")
        self.refresh_list()
        self.on_select()

    def on_activate_all(self):
        count = 0
        for mod in MODS:
            if mod["toggleable"] and mod["id"] != "sound_pack":
                ok, _ = enable_mod(mod)
                if ok:
                    count += 1
        self.footer.config(text=f"Activated all verified GTA 6 mods ({count} restored; Sound Pack stays optional).")
        self.refresh_list()
        self.on_select()

    def on_deactivate_all(self):
        count = 0
        for mod in MODS:
            if mod["toggleable"] and mod["id"] != "shvdn":
                ok, _ = disable_mod(mod)
                if ok:
                    count += 1
        self.footer.config(text=f"Deactivated {count} mod(s) for clean Vanilla play.")
        self.refresh_list()
        self.on_select()

    def on_edit_config(self):
        if not self.selected_mod:
            return
        mod = self.selected_mod
        cfgs = []
        for c in mod.get("configs", []):
            p1 = os.path.join(GAME_DIR, c)
            p2 = os.path.join(DISABLED_DIR, mod["id"], c)
            if os.path.exists(p1):
                cfgs.append((c, p1))
            elif os.path.exists(p2):
                cfgs.append((c + " (disabled)", p2))
        if not cfgs:
            return

        win = tk.Toplevel(self)
        win.title(f"Edit Config — {mod['name']}")
        win.geometry("700x520")
        win.configure(bg="#0f172a")

        top = tk.Frame(win, bg="#131c31", pady=8, padx=12)
        top.pack(fill="x")
        cfg_var = tk.StringVar(value=cfgs[0][0])
        combo = ttk.Combobox(top, textvariable=cfg_var, values=[x[0] for x in cfgs], state="readonly", width=40)
        combo.pack(side="left", padx=(0, 8))

        txt = scrolledtext.ScrolledText(win, bg="#1e293b", fg="#e2e8f0", insertbackground="#f8fafc",
                                        font=("Consolas", 10), relief="flat", padx=10, pady=10)
        txt.pack(fill="both", expand=True, padx=12, pady=10)

        path_map = dict(cfgs)

        def load_cfg(*_):
            p = path_map[cfg_var.get()]
            txt.delete("1.0", "end")
            with open(p, "r", encoding="utf-8", errors="replace") as f:
                txt.insert("1.0", f.read())

        def save_cfg():
            p = path_map[cfg_var.get()]
            with open(p, "w", encoding="utf-8") as f:
                f.write(txt.get("1.0", "end-1c"))
            self.footer.config(text=f"Saved config: {os.path.basename(p)}")
            messagebox.showinfo("Saved", f"Saved {os.path.basename(p)}!", parent=win)

        combo.bind("<<ComboboxSelected>>", load_cfg)
        tk.Button(top, text="Save Changes", bg="#16a34a", fg="#fff", relief="flat", padx=12, pady=4,
                  font=("Segoe UI", 9, "bold"), cursor="hand2", command=save_cfg).pack(side="right")
        load_cfg()

    def on_manage_oivs(self):
        exe = os.path.join(OIV_DIR, "CodeWalker.OIVInstaller.exe")
        win = tk.Toplevel(self)
        win.title("Manage OIV Packages")
        win.geometry("680x420")
        win.configure(bg="#0f172a")

        tk.Label(win, text="Install or Uninstall OIV Packages in mods\\update\\update.rpf",
                 bg="#0f172a", fg="#f8fafc", font=("Segoe UI", 11, "bold"), pady=10).pack()

        out = scrolledtext.ScrolledText(win, bg="#1e293b", fg="#cbd5e1", font=("Consolas", 9), height=12)
        out.pack(fill="both", expand=True, padx=12, pady=(0, 10))

        def run_oiv_cmd(args):
            out.insert("end", f"> {' '.join(args)}\n")
            out.see("end")
            win.update()
            r = subprocess.run([exe] + args, capture_output=True, text=True, cwd=OIV_DIR)
            out.insert("end", (r.stdout or "") + (r.stderr or "") + "\n")
            out.see("end")
            self.refresh_list()

        row = tk.Frame(win, bg="#0f172a", pady=8)
        row.pack(fill="x", padx=12)
        tk.Button(row, text="List Installed OIVs", bg="#334155", fg="#fff", relief="flat", padx=10, pady=5,
                  command=lambda: run_oiv_cmd(["--list", "--game", GAME_DIR])).pack(side="left", padx=(0, 6))
        exp_oiv = os.path.join(OIV_DIR, "3_GTA6_Expansion_Enhanced.oiv")
        if os.path.exists(exp_oiv):
            tk.Button(row, text="Install Expansion OIV (Weapons + Phone)", bg="#16a34a", fg="#fff", relief="flat", padx=10, pady=5,
                      command=lambda: run_oiv_cmd(["--install", exp_oiv, "--game", GAME_DIR, "--force", "--skip_backup"])).pack(side="left", padx=(0, 6))
        tk.Button(row, text="Open GUI Installer", bg="#0284c7", fg="#fff", relief="flat", padx=10, pady=5,
                  command=lambda: subprocess.Popen([exe], cwd=OIV_DIR)).pack(side="left", padx=(0, 6))
        tk.Button(row, text="Open oiv-packages Folder", bg="#334155", fg="#fff", relief="flat", padx=10, pady=5,
                  command=lambda: os.startfile(OIV_DIR)).pack(side="left")

        if os.path.exists(exe):
            run_oiv_cmd(["--list", "--game", GAME_DIR])

    def on_view_logs(self):
        logs = ["ScriptHookV.log", "ScriptHookVDotNet.log", "asiloader.log", "PackFileLimitAdjusterEnhanced.log"]
        win = tk.Toplevel(self)
        win.title("Game Mod Logs")
        win.geometry("760x500")
        win.configure(bg="#0f172a")

        nb = ttk.Notebook(win)
        nb.pack(fill="both", expand=True, padx=10, pady=10)
        for name in logs:
            frame = tk.Frame(nb, bg="#1e293b")
            nb.add(frame, text=name)
            t = scrolledtext.ScrolledText(frame, bg="#1e293b", fg="#e2e8f0", font=("Consolas", 10))
            t.pack(fill="both", expand=True)
            p = os.path.join(GAME_DIR, name)
            if os.path.exists(p):
                with open(p, "r", encoding="utf-8", errors="replace") as f:
                    t.insert("1.0", f.read())
            else:
                t.insert("1.0", f"{name} does not exist yet (launch game once).")

    def on_open_url(self):
        if not self.selected_mod:
            return
        if self.selected_mod.get("url"):
            webbrowser.open(self.selected_mod["url"])
            return
        staged = self.selected_mod.get("staged_path")
        if staged:
            path = os.path.join(GAME_DIR, staged)
            if os.path.isdir(path):
                os.startfile(path)
                self.footer.config(text=f"Opened staged pack: {path}")
            else:
                messagebox.showwarning("Missing", f"Staged pack folder not found:\n{path}")

    def on_open_codewalker(self):
        if os.path.exists(CODEWALKER_EXE):
            subprocess.Popen([CODEWALKER_EXE], cwd=os.path.dirname(CODEWALKER_EXE))
            self.footer.config(text="Launched CodeWalker RPF Explorer!")
        else:
            messagebox.showwarning("Missing", f"CodeWalker not found at:\n{CODEWALKER_EXE}")

    def on_install_file(self):
        dl_dir = os.path.expanduser(r"~\Downloads")
        path = filedialog.askopenfilename(
            title="Select a downloaded mod (.oiv, .zip, or .rar)",
            initialdir=dl_dir if os.path.isdir(dl_dir) else GAME_DIR,
            filetypes=[("GTA Mod Packages", "*.oiv *.zip *.rar"), ("All Files", "*.*")],
        )
        if not path:
            return
        ext = os.path.splitext(path)[1].lower()
        if ext == ".oiv":
            exe = os.path.join(OIV_DIR, "CodeWalker.OIVInstaller.exe")
            r = subprocess.run([exe, "--install", path, "--game", GAME_DIR, "--force", "--skip_backup"],
                               capture_output=True, text=True, cwd=OIV_DIR)
            if r.returncode == 0:
                messagebox.showinfo("Installed", f"Successfully installed {os.path.basename(path)}!")
            else:
                messagebox.showerror("Error", f"OIV Install returned code {r.returncode}:\n{r.stdout}\n{r.stderr}")
            self.refresh_list()
        elif ext in (".zip", ".rar"):
            import zipfile
            sevenzip = r"C:\Program Files\7-Zip\7z.exe"
            tmp = os.path.join(MANAGER_DIR, "_tmp_import")
            shutil.rmtree(tmp, ignore_errors=True)
            os.makedirs(tmp, exist_ok=True)
            try:
                if ext == ".zip":
                    with zipfile.ZipFile(path) as z:
                        z.extractall(tmp)
                else:
                    subprocess.run([sevenzip, "x", "-y", path, f"-o{tmp}"], check=True, capture_output=True)
                copied = []
                for root, dirs, files in os.walk(tmp):
                    for d in list(dirs):
                        if d.lower() == "scripts":
                            shutil.copytree(os.path.join(root, d), os.path.join(GAME_DIR, "scripts"), dirs_exist_ok=True)
                            copied.append("scripts\\")
                            dirs.remove(d)
                    for f in files:
                        if f.lower().endswith(".oiv"):
                            oiv_p = os.path.join(root, f)
                            exe = os.path.join(OIV_DIR, "CodeWalker.OIVInstaller.exe")
                            subprocess.run([exe, "--install", oiv_p, "--game", GAME_DIR, "--force", "--skip_backup"], check=False)
                            copied.append(f)
                        elif f.lower().endswith((".asi", ".ini")) and os.path.basename(root).lower() != "scripts":
                            shutil.copy2(os.path.join(root, f), os.path.join(GAME_DIR, f))
                            copied.append(f)
                        elif f.lower().endswith((".dll", ".cs")) and os.path.basename(root).lower() != "scripts":
                            shutil.copy2(os.path.join(root, f), os.path.join(GAME_DIR, "scripts", f))
                            copied.append(f"scripts\\{f}")
                if copied:
                    messagebox.showinfo("Installed", "Installed:\n" + "\n".join(sorted(set(copied))[:20]))
                else:
                    os.startfile(tmp)
                    messagebox.showinfo("Manual Check", "Extracted archive so you can inspect & copy custom folders:\n" + tmp)
                self.refresh_list()
            except Exception as e:
                messagebox.showerror("Error", str(e))
            finally:
                if os.path.isdir(tmp) and copied:
                    shutil.rmtree(tmp, ignore_errors=True)

    def on_launch_game(self):
        exe = os.path.join(GAME_DIR, "GTA5_Enhanced.exe")
        if os.path.exists(exe):
            subprocess.Popen([exe], cwd=GAME_DIR)
            self.footer.config(text="Launched GTA5_Enhanced.exe!")
        else:
            messagebox.showerror("Error", f"GTA5_Enhanced.exe not found at:\n{exe}")


if __name__ == "__main__":
    app = ModManagerApp()
    app.mainloop()
