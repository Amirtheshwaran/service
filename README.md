# Service

> An atmospheric first-person horror game about serving civil process documents across rural Hollis County after dark.
>
> **Quick Start (Windows 64-bit)**: Download the playable build from [Releases](https://github.com/Amirtheshwaran/service/releases), unzip, and run `Service.exe`. *(GitHub's "Download ZIP" leaves `Assets/Scenes/HollisCounty.unity` as a 134-byte Git LFS pointer instead of the ~103 MB scene file.)*

[![Unity](https://img.shields.io/badge/Unity-6000.6.0f1%20URP-black?style=flat-square&logo=unity)](https://unity.com/)
[![Release](https://img.shields.io/badge/Release-v1.0.0%20(Build%20v39)-orange?style=flat-square)](https://github.com/Amirtheshwaran/service/releases)
[![Platform](https://img.shields.io/badge/Platform-Windows%2064--bit-blue?style=flat-square)](https://github.com/Amirtheshwaran/service/releases)
[![License](https://img.shields.io/badge/License-All%20Rights%20Reserved-lightgrey?style=flat-square)](LICENSE)

![Cockpit driving at night in Hollis County](docs/images/hero-cockpit.jpg)

## Overview

Set in October 1998, you play as a civil process server tasked with delivering court notices to isolated properties throughout rural Hollis County. Navigate dark two-lane county roads, inspect handwritten doorstep notes under flashlight beam, and explore sparsely lit rural residences to locate recipients.

There is no combat. Survival depends on keen observation, composure, and knowing when a delivery is no longer safe to complete.

## Highlights

- **Free-Roam Driving and Foot Exploration**: Drive a 1990s county vehicle along winding rural routes with ignition (manual key turn via `Space` or throttle input), fixed low-beam headlights with scripted brownouts, radio tuning, and on-foot transitions.
- **Three-Night Narrative Campaign**: Work multi-shift delivery dockets across five rural parcels and an unsurveyed route, featuring clipboard investigation notes, depot recaps, alternate endings, and 18 offline achievements.
- **Custom VHS and Camcorder Visuals**: Analog-style post-processing with adjustable internal resolution scaling, tape degradation, chromatic edge fringing, and gamma-space color grading built on Unity URP.
- **Tension and Pursuit Mechanics**: Encounter logic with stamina-limited sprint escapes, composure-based horror encounters, brake-light rear-view mirror encounters, framed zoom moments, and proximity light/camera stutter.
- **First-Person Hands and Gestures**: Dedicated animations for vehicle steering, knocking, handing over papers, placing notices, flashlight grip, and door interactions.
- **Spatial Audio and Foley**: Custom environmental audio mixing, Great Horned Owl canopy calls, dry leaves footsteps, and distance-attenuated acoustics.
- **Automated Regression Suite**: In-engine automated smoke, visual-survey, tour, and input-chaos test suite verifying route dockets, collision bounds, prop placement, and lighting sanity.

## Proposal vs. Final Game

Several deliberate design adjustments were made during production to strengthen pacing and usability:

- **Jumpscares on Capture**: The game builds slow-burn atmospheric dread throughout each shift, reserving a decisive jumpscare for capture/failure states.
- **Night-Only Shifts**: Gameplay focuses exclusively on night shifts to preserve visibility tension, headlight/flashlight pacing, and rural isolation.
- **Doorway Interactions**: Instead of residents slamming doors on arrival, encounters branch through doorstep dialogue, knock/retreat sequences, and interior ambushes.
- **Clipboard Docket**: Replaced a separate map screen with a diegetic in-car clipboard (`Tab`) combining route directions, delivery status, and `MY NOTES`.

## Gameplay Gallery

| Doorway Investigation | Resident Interaction |
| :---: | :---: |
| ![Doorway Investigation](docs/images/door-investigation.jpg) | ![Resident Dialogue](docs/images/resident-dialogue.jpg) |
| *First-person hand interaction and atmospheric entryways* | *Doorstep delivery encounter with dynamic dialogue choices* |

| Atmospheric Encounter | Handwritten Clues and Lore |
| :---: | :---: |
| ![The Encounter](docs/images/watcher-encounter.jpg) | ![Handwritten Note](docs/images/read-note.jpg) |
| *High-tension encounter where composure determines survival* | *Inspecting handwritten letters, bulletins, and environmental lore* |

## Controls

| Key | Action |
| --- | --- |
| **WASD** | Walk / Drive (S reverses vehicle) |
| **Mouse** | Look around (including cockpit view) |
| **E** | Interact / knock / enter or exit car / read note / toggle door / hold nerve |
| **1 / 2 / 3** | Choose dialogue reply |
| **E / Space / Click** | Advance dialogue / skip time cards (`Click` also closes readable pages) |
| **R** (or **E**) | Leave documents on marked delivery table |
| **U** | Mark property as unable to serve |
| **F** | Toggle flashlight (on foot) |
| **Space** | Jump (on foot) / turn ignition key (in car; `W`/`S` throttle also starts engine) |
| **Ctrl** | Hold to crouch (on foot) |
| **Shift** | Forward sprint (stamina limited) / vehicle brake |
| **Q / E** (while sprinting) | Look back over shoulder |
| **Tab** | Open docket clipboard (in car, stopped) |
| **V / B** | Toggle radio / cycle radio stations (in car) |
| **Esc** | Pause menu / close inspected documents |

## Technical Details

- **Engine and Pipeline**: Built in Unity 6 (`6000.6.0f1`) utilizing the Universal Render Pipeline (URP).
- **Large Asset Management**: Version-controlled using Git LFS for the main level scene (`Assets/Scenes/HollisCounty.unity`, ~103 MB).
- **Post-Processing and Torch Control**: Custom URP shader pass implementing gamma-space color grading, dithered color quantization, chromatic edge fringing, vignette, animated film grain, and threat-driven tape tearing/tracking noise (`Assets/ServiceArt/V19/ServiceCamcorder.shader`). Adaptive torch exposure is handled by a C# raycast auto-iris controller (`Assets/Scripts/ServiceTorchExposure.cs`).
- **Verification**: In-engine automated smoke, visual-survey, tour, and input-chaos test suite invoked via CLI flags (`-serviceSmoke`, `-serviceV19`, `-serviceSurvey`, `-serviceTour`, `-serviceChaos`); captures screenshots, so it requires a rendering context rather than `-nographics` headless mode.

## How to Play

### Option 1: Standalone Build (Recommended)
1. Download the release archive (just under 1 GB) from the [Releases](https://github.com/Amirtheshwaran/service/releases) page.
2. Extract the zip and keep every file in the `SERVICE-V39` folder together.
3. Launch `Service.exe` (Windows 64-bit).
4. If Windows SmartScreen shows "Windows protected your PC" (the game is not code-signed), click **More info**, then **Run anyway**.

**Requirements:** Windows 10/11 64-bit; a DirectX 11 graphics card (a dedicated GPU is recommended; tested on an NVIDIA GeForce RTX 4060 Laptop GPU); about 2 GB of free disk space.

### Option 2: Running in Unity
1. Install **Unity 6 (`6000.6.0f1`)** via Unity Hub.
2. Clone this repository with Git LFS installed:
   ```bash
   git clone https://github.com/Amirtheshwaran/service.git
   cd service
   git lfs pull
   ```
3. Open the cloned `service` folder in Unity Hub.
4. In the Project tab, open `Assets/Scenes/HollisCounty.unity`.
5. Press **Play**.

## Original Work vs. External Assets

- **Student-Created Systems and Content**: All C# gameplay, AI, director, vehicle, UI, audio mixing, and automated test scripts; custom URP post-processing shaders; the `HollisCounty.unity` level, terrain, spline road, and room-by-room house layouts; all narrative writing, dialogue, doorstep notes, summons, and achievement definitions; and custom typeset document textures.
- **External Base Assets**: Select 3D models, textures, fonts, and audio recordings are used under CC0, CC BY, CC BY-SA 3.0 / 4.0, SIL Open Font License, Unity Companion License, Renderpeople/BlenderKit sample terms, or standard Unity Asset Store licenses. Full attributions are documented in [ASSET-CREDITS.txt](ASSET-CREDITS.txt).

## License

- **Original Project Code and Design**: All Rights Reserved for personal portfolio and educational evaluation. See [LICENSE](LICENSE) for details.
