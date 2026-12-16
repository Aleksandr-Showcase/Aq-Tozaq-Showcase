<div align="center">

# Aq-Tozaq

**Survive the Kazakh winter steppe. Rebuild the aul from a single campfire.**

![Engine: Unity 2022.3.62f3 LTS](https://img.shields.io/badge/Engine-Unity_2022.3.62f3_LTS-0F2942?style=flat-square&logo=unity&logoColor=white)
![Language: C#](https://img.shields.io/badge/Language-C%23-1E6091?style=flat-square)
![Platform: Android Mobile](https://img.shields.io/badge/Platform-Android_Mobile-16A085?style=flat-square&logo=android&logoColor=white)
![Repository: Public Showcase](https://img.shields.io/badge/Repository-Public_Code_Showcase-D97706?style=flat-square)

[![Watch Video Demo](https://img.shields.io/badge/Watch_Video_Demo-YouTube-FF0000?style=for-the-badge&logo=youtube&logoColor=white)](https://youtu.be/025cMuCamlI)

![Aq-Tozaq — Survive the steppe. Rebuild the aul.](assets/aq-tozaq-banner.svg)

[Overview](#overview) · [Architecture](#architecture) · [Showcased Modules](#showcased-c-modules) · [Tech Stack](#tech-stack) · [Repository Structure](#repository-structure)

**Burkit Company · Unity 3D Mobile Survival & Base Builder · Offline-First**

</div>

> [!IMPORTANT]
> **Public Code Showcase.** This repository presents a curated selection of key C# modules, architecture diagrams, and package metadata from **Aq-Tozaq** for technical review. The full Unity codebase, 3D/UI assets, scenes, and Game Design Documents (GDD) are maintained in the team's private repository.

## Overview

Winter on the Kazakh steppe is not just scenery—it is an active survival force. Cold, scarce food, limited carry capacity, and wandering predators turn every excursion away from the fire into a tactical decision.

**Aq-Tozaq** is an offline-first 3D third-person mobile survival and settlement-building game built in **Unity (C#)** for **Android**. The player begins in a struggling winter camp (*қыстау*) with a single campfire, basic gathering tools, and limited resources, and gradually expands a living Kazakh aul with yurts, upgraded gear, NPC workers, quests, and warmth hubs.

### Core Gameplay & Mobile Design

| Area | Highlights |
|:--|:--|
| **Live 3D Ice Lobby** | Single-scene smartphone entry with 3 local save slots, Player Profile, Arsenal, Achievements, Encyclopedia, and 4-tab Settings—eliminating scene-reload stalls on mobile hardware. |
| **Mobile-First HUD** | Landscape layout (`2400×1080` / `1920×1080` reference scaling) with notch/cutout safe-area adaptation, virtual touch joystick, dedicated camera touch zone, quick-slot bar, and live minimap. |
| **Cold & Survival Loop** | Warmth bands (`Safe`, `Cold`, `Severe`, `Freezing`), Hunger, Stamina, and Health integrated with a day–night cycle and frost status vignettes. |
| **Campfire Safe Hub** | Multi-tier central hearth (`CampfireHub`, levels 1–5 up to *Eternal Fire*) that governs warmth radius, fuel consumption, and visual/lighting progression. |
| **Tile-Based Construction** | Trigger-driven construction zones (`BuildTile`) with incremental coroutine resource transfer, animated drop visuals, WorldSpace progress UI, and completion events. |
| **Local 3-Slot Persistence** | Versioned JSON save storage (`SaveManager`, schema v2) with automatic mobile pause/quit saving and backward-compatible legacy data migration. |

## Architecture

### Core Gameplay Loop

The playable vertical slice centers on a tight 30–90 second survival loop inside a unified 3D scene:

```mermaid
flowchart LR
    subgraph Entry["Session Entry"]
        A["Live 3D Ice Lobby"] --> B["Select Local Save Slot"]
    end

    subgraph Survival["30-90s Steppe Survival Loop"]
        C["Explore Winter Steppe"] --> D["Gather Wood, Stone, Chiy, Meat"]
        D --> E["Return to Campfire Hub"]
        E --> F["Restore Warmth and Health"]
        F --> G["Build Structures and Upgrade Fire"]
        G --> H["Recruit NPCs and Quests"]
        H -.->|"Next Excursion"| C
    end

    B --> C
```

### Showcased Modules Interaction

```mermaid
flowchart TD
    subgraph Building["src/Building - Settlement and Hearth"]
        BT["BuildTile: Trigger Auto-Build and WorldSpace UI"]
        BD["BuildData: ScriptableObject Cost Schema"]
        CH["CampfireHub: 5-Tier Warmth Hub and Fuel"]
        BT -.->|"Reads Cost Schema"| BD
        BT -->|"OnBuildCompleted"| CH
    end

    subgraph Persistence["src/Saving - Local Persistence"]
        SM["SaveManager: 3-Slot JSON and Autosave"]
        GD["GameData: Schema v2 and Legacy Migration"]
        GSM["GameStateModels: Serializable Domain DTOs"]
        SM --> GD
        GD --> GSM
    end

    subgraph Tooling["src/Editor - Android Build Automation"]
        ABP["AqTozaqAndroidBuildPrep: Splash and Scene CI"]
    end

    CH -->|"Syncs AulState and Autosaves"| SM
    ABP -.->|"Configures Mobile Build"| Building
```

## Showcased C# Modules

### 1. Persistence & Data Models (`src/Saving/`)

- **[`SaveManager.cs`](src/Saving/SaveManager.cs)** — Persistent `MonoBehaviour` singleton (`DontDestroyOnLoad`) managing 3 independent local JSON save slots (`save_0.json` – `save_2.json`). Handles slot creation, loading, copying, deletion, latest/oldest/empty slot lookup, playtime tracking, mobile lifecycle autosaving (`OnApplicationPause`, `OnApplicationQuit`), and static lifecycle events (`OnSaveSlotLoaded`, `OnNewGameStarted`).
- **[`GameData.cs`](src/Saving/GameData.cs)** — Versioned root save model (`CurrentSchemaVersion = 2`) with defensive null-initialization (`EnsureInitialized`), milestone-based completion percentage calculation (`ComputeProgressPercent`), and backward-compatible migration from legacy flat save fields into structured sub-states (`MigrateLegacyIfNeeded`, `SyncLegacyFieldsFromInventory`).
- **[`GameStateModels.cs`](src/Saving/GameStateModels.cs)** — Modular `[Serializable]` DTOs separating runtime domains: `InventoryState`, `InventorySlotSaveData`, `PlayerState`, `SurvivalState`, `AulState`, `WorldState`, `TutorialState`, `MetaProgressionState`, `BuildingSaveData`, `NpcSaveData`, `ResourceNodeSaveData`, `ContractProgressData`, and `QuestProgressSaveData`.

### 2. Building & Survival Hub (`src/Building/`)

- **[`CampfireHub.cs`](src/Building/CampfireHub.cs)** — Core warmth hub controller with a 5-level upgrade hierarchy culminating in an *Eternal Fire* (`IsEternal`) that warms the entire location without fuel decay. Manages per-level fuel capacity, burn rates, warmth radius/restoration, resource validation and spending, static spatial queries (`GetBestHub`, `GetNearestHub`), dynamic scaling of child `ParticleSystem` and `Light` components, event emission (`OnCampfireStabilized`, `OnCampfireUpgraded`, `OnCampfireFueled`), and save synchronization.
- **[`BuildTile.cs`](src/Building/BuildTile.cs)** — Trigger-based construction plot supporting automatic coroutine-driven resource contribution (`AutoBuildRoutine`) while the player stands in the zone. Features animated flying resource-drop visuals (`SendResourceVisual`), smooth WorldSpace progress-bar interpolation with pulse feedback, localized Kazakh resource labels (`ағаш`, `тас`, `ши`), spawn scale animation, detached one-shot audio playback, and `OnBuildCompleted` event dispatch.
- **[`BuildData.cs`](src/Building/BuildData.cs)** — Lightweight `ScriptableObject` (`[CreateAssetMenu]`) and `BuildCost` definition pairing construction prefabs with resource requirements while preserving legacy fields for backward compatibility.

### 3. Unity Editor & Build Automation (`src/Editor/`)

- **[`AqTozaqAndroidBuildPrep.cs`](src/Editor/AqTozaqAndroidBuildPrep.cs)** — Reproducible Unity Editor / CI build preparation tool (`[InitializeOnLoad]`, `[MenuItem]`, and headless batch entrypoint `PrepareAndroidBuildAndSplashScreenBatch`). Enforces `TextureImporter` sprite settings for the splash logo, configures `PlayerSettings.SplashScreen` (`LightOnDark`, `UnityLogoBelow`, `#0F2942`), and locks `EditorBuildSettings.scenes` to the active mobile scene.

## Tech Stack

- **Engine:** Unity `2022.3.62f3` LTS
- **Language:** C# (.NET / Unity Scripting API)
- **Target Platform:** Android Mobile (Min SDK API 24 / Android 7.0+, Landscape)
- **Key Unity Packages** (see [`Packages/manifest.json`](Packages/manifest.json)): `uGUI`, `TextMeshPro`, `Cinemachine`, `AI Navigation`, `Unity Device Simulator`, `2D Sprite / SpriteShape`, `JSON Serialization`, `ParticleSystem`, `Physics`.

## Repository Structure

```text
Aq-Tozaq-Showcase/
├── README.md
├── Packages/
│   └── manifest.json                     # Unity Package Manager dependency list
├── assets/
│   └── aq-tozaq-banner.svg               # Vector project banner
└── src/
    ├── Saving/
    │   ├── SaveManager.cs                # 3-slot JSON persistence & mobile lifecycle autosave
    │   ├── GameData.cs                   # Versioned save schema (v2) & legacy migration
    │   └── GameStateModels.cs            # Serializable domain state DTOs
    ├── Building/
    │   ├── CampfireHub.cs                # 5-tier warmth hub, fuel simulation & VFX scaling
    │   ├── BuildTile.cs                  # Trigger-based construction & WorldSpace UI
    │   └── BuildData.cs                  # ScriptableObject construction cost definition
    └── Editor/
        └── AqTozaqAndroidBuildPrep.cs    # Android splash & build scene automation (UI + CI batch)
```

---

<div align="center">

**Aq-Tozaq** · Developed by **Burkit Company**

*All rights reserved. This repository is published strictly as a technical portfolio showcase.*

</div>
