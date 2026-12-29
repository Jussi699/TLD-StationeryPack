# Stationery Pack — The Long Dark Mod

[![MelonLoader](https://img.shields.io/badge/MelonLoader-v0.7.2%2B-4ba347)](https://github.com/LavaGang/MelonLoader/releases/latest)
[![ModComponent](https://img.shields.io/badge/ModComponent-v7.1.0%2B-d97724)](https://github.com/MonsieurMeh/ModComponent/releases/latest)
[![ModSettings](https://img.shields.io/badge/ModSettings-v2.2.6%2B-6f42c1)](https://github.com/DigitalzombieTLD/ModSettings/releases/latest)
[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)

**Immersive survival stationery, interactive leather notebook with writing & sketching, pencil map surveying, and household scissors mechanics for The Long Dark.**

---

# Mod Overview

**Stationery Pack** brings 14 custom 3D-modeled survival stationery items to **The Long Dark**: a craftable stitched-leather survival notebook with text & freehand sketching, ballpoint pens (including a rare 4-color pen), wooden pencils that can survey the world map, rubber and abrasive grit erasers, detachable torn notebook pages (usable as notes or campfire tinder), household scissors, and an improvised scissor-blade shiv.

## 1. Requirements & Installation

### Required Mods
| Dependency | Version |
| :--- | :--- |
| **[MelonLoader](https://github.com/LavaGang/MelonLoader/releases/latest)** | `v0.7.2+` |
| **[ModComponent](https://github.com/MonsieurMeh/ModComponent/releases/latest)** *(already includes [GearSpawner](https://github.com/dommrogers/GearSpawner) & [CraftingRevisions](https://github.com/dommrogers/CraftingRevisions))* | `v7.1.0+` |
| **[ModSettings](https://github.com/DigitalzombieTLD/ModSettings/releases/latest)** | `v2.2.6+` |

### Installation
1. Install **[MelonLoader](https://github.com/LavaGang/MelonLoader/releases/latest)**, **[ModComponent](https://github.com/MonsieurMeh/ModComponent/releases/latest)**, and **[ModSettings](https://github.com/DigitalzombieTLD/ModSettings/releases/latest)**.  
   *(Do **not** install legacy standalone `GearSpawner.dll` or `CraftingRevisions.dll` — they are already built into `ModComponent v7.1.0+`.)*
2. Download the latest version from **[Releases](https://github.com/Jussi699/TLD-StationeryPack/releases/latest)**.
3. Place both `StationeryPack.dll` and `StationeryPack.modcomponent` inside your `<TheLongDark>/Mods/` folder.
4. Launch the game. Notebook and torn-page contents are saved atomically per save slot under `Mods/StationeryPack_Data/<SaveSlot>/`.

---

## 2. Items Added (14 Items)

| Item Name | Prefab ID | Weight | Category | Source | Highlights |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Leather Survival Notebook** | `GEAR_Notebook` | `0.40–0.55 kg` *(0.45 kg at 20 pages)* | Tool | Crafted | Holds `0–60` ruled pages; dynamic weight scales with page count (`+0.05 kg` per 20 sheets) |
| **Torn Notebook Page** | `GEAR_TornPage` | `0.01 kg` | Firestarting *(Tinder)* | Torn from Notebook | Retains text & sketches; readable, editable, placeable on desks, or **burnable as campfire tinder** |
| **Blue Ballpoint Pen** | `GEAR_PenBlue` | `0.02 kg` | Tool | World / Containers | Permanent blue ink (cannot be erased by rubber erasers in Realistic mode) |
| **Black Ballpoint Pen** | `GEAR_PenBlack` | `0.02 kg` | Tool | World / Containers | Permanent black ink for notes and diagrams |
| **Red Ballpoint Pen** | `GEAR_PenRed` | `0.02 kg` | Tool | World / Containers | Permanent red ink for hazard notes and landmarks |
| **Green Ballpoint Pen** | `GEAR_PenGreen` | `0.02 kg` | Tool | World / Containers | Permanent green ink for cache and supply tracking |
| **4-Color Ballpoint Pen** | `GEAR_PenMulti` | `0.04 kg` | Tool | Rare Loot (Safes, Briefcases) | 4-in-1 pen (`Blue`, `Black`, `Red`, `Green`) with an inline color dropdown in the notebook toolbar |
| **Wooden Pencil** | `GEAR_Pencil` | `0.015 kg` | Tool | World / Containers | Erasable graphite writing/sketching + **Map Survey** (works like charcoal) |
| **Pencil with Eraser** | `GEAR_PencilEraser` | `0.02 kg` | Tool | World / Containers | Graphite writing/sketching + Map Survey + built-in rubber eraser tip |
| **Dual Rubber Eraser** | `GEAR_EraserDual` | `0.03 kg` | Tool | World / Containers | Cleanly erases pencil text and graphite drawings |
| **Abrasive Sand Eraser** | `GEAR_EraserSand` | `0.025 kg` | Tool | World / Containers | Erases pencil AND scrapes permanent ballpoint pen ink (with higher wear & visible paper scuff marks) |
| **Household Scissors** | `GEAR_Scissors` | `0.15 kg` | Tool | World / First Aid / Drawers | `+40%` cloth/sewing speed, cuts **3 bandages per cloth**, whetstone sharpenable, disassembles into 2 blades |
| **Scissor Blade** | `GEAR_ScissorBlade` | `0.07 kg` | Material | Disassembled Scissors | Half of a pair of steel scissors; 2 blades craft an Improvised Scissor Knife, or harvests into Scrap Metal |
| **Improvised Scissor Knife** | `GEAR_ScissorKnife` | `0.20 kg` | Tool *(Knife)* | Crafted | Performs all everyday utility tasks of a knife (harvesting, crafting, ice-fishing holes), weaker in wildlife struggles |

---

## 3. Survival Notebook Features

- **4 Page Tools**: **Text (`T`)** (full Latin & Cyrillic support, mouse click caret placement even on empty lower ruled lines, strict right/bottom page bounds), **Freehand Draw** (`1.5–8.0 px`), **Strike-Through** (cross out permanent pen entries), and **Eraser** (with live erase-zone ring; erasing characters leaves fixed-width gaps without shifting or collapsing adjacent words, and typing refills gaps in place).
- **Single-Page & Two-Page Spread Views**: Switch anytime from the bottom bar (`1 Page` / `2 Pages`) featuring a detailed stitched leather cover, central binding seam, and dynamic page-stack thickness.
- **Ribbon Bookmark**: Red bookmark ribbon protruding below the cover + corner page marker; 1-click jump, move, or clear (`Ctrl+B` or mouse clicks on the ribbon), automatically adjusting when pages are torn out.
- **Inline Custom Notebook Title (`up to 40 chars`)**: Rename each notebook individually via `F2`, clicking the header title, or clicking `[✎]`; custom titles appear directly on inventory and container info badges.
- **Quick Page Jump (`Ctrl+G`) & Full-Notebook Search (`Ctrl+F`)**: Jump directly to page `1..PageCount` (up to `60`), or search case-insensitively across all pages with on-paper yellow/amber match highlights and `Enter` / `Shift+Enter` / `F3` / `Shift+F3` match cycling.
- **Survival Day & Location Stamp (`Ctrl+D`)**: Toolbar button `[Day X]` or `Ctrl+D` stamps the current survival day and localized building/region name (e.g., `Day 27 — Camp Office: `), automatically adapting length to fit remaining line width.
- **Page Sewing & Atomic Page Tearing**: Sew in additional `Stack of Papers` (`+20 pages` up to `60`) with a `Sewing Kit`; tear out individual sheets (with 2-step confirmation & progress bar) into `GEAR_TornPage` inventory items.
- **Realistic & Simplified Modes**: In **Realistic** mode (default), writing requires a pen/pencil in inventory, erasing pencil requires an eraser, and permanent pen ink can only be crossed out, torn out, or scraped away with the **Abrasive Sand Eraser** (leaving paper scuff marks). **Simplified** mode allows free erasing without an eraser item.
- **Full Bilingual UI**: Automatically adapts to English or Russian based on the active TLD game language.

---

## 4. Hotkeys & Mouse Controls

### Gameplay & Inventory
| Key / Action | Context | Description |
| :--- | :--- | :--- |
| `N` *(configurable in ModSettings)* | Gameplay | Quick-open your survival notebook directly (locks player movement/camera while open) |
| **Open** / **Open Notebook** / **Read** / **Use** | Inventory | Open a notebook, open a notebook with a specific pen selected, read/edit a torn page, or survey the map with a pencil |
| Radial Menu (`Space`) → Navigation | Outdoors | Survey local area onto the map using a **Wooden Pencil** or **Pencil with Eraser** |

### Notebook Navigation, Bookmark, Title, Stamp & Search
| Key / Mouse Input | Feature | Behavior |
| :--- | :--- | :--- |
| `Ctrl + B` | **Bookmark Toggle / Move** | Places bookmark on current page, moves it here from another page, or removes it if already here |
| `Left-Click` on bottom ribbon | **Jump to Bookmark** | Places bookmark if none exists; jumps to bookmarked page if elsewhere; removes bookmark if already on it |
| `Right-Click` on bottom ribbon | **Move / Clear Bookmark** | Moves existing bookmark onto the current page (or clears it if current page is already bookmarked) |
| `F2` or `Left-Click` header / `[✎]` | **Rename Notebook** | Opens inline custom title editor (`Enter` / `✓` to save, `Esc` / `✕` to cancel, `Ctrl+Backspace` to clear, empty to reset default) |
| `Ctrl + D` or `[Day X]` button | **Survival Stamp** | Inserts `Day X — Location: ` at the caret using the active pen or pencil (works in notebooks and torn pages) |
| `Ctrl + G` or `Left-Click` `Page X / Y` | **Quick Page Jump** | Type target page number (`1..PageCount`, up to `60`) and press `Enter` or `✓` |
| `Ctrl + F` or `[🔍]` button | **Text Search** | Opens case-insensitive search across all pages with on-page match highlights |
| `Enter` / `↓` *(search focused)* or `F3` *(search open)* | **Next Match** | Cycles forward through matches across pages |
| `Shift + Enter` / `↑` *(search focused)* or `Shift + F3` *(search open)* | **Previous Match** | Cycles backward through matches across pages |
| `PageDown` / `PageUp` | **Turn Page** | Turns forward or backward by 1 page (or 1 spread in 2-page view) |
| `Esc` | **Layered Cancel / Close** | Cancels active tearing/sewing → closes title / jump / dropdown / search bar → closes notebook |

### Writing, Drawing & Erasing
| Key / Mouse Input | Mode | Behavior |
| :--- | :--- | :--- |
| `Left-Click` on paper sheet | Text / Spread | Positions caret at clicked character or empty ruled line (and switches focus between left/right spread sheets) |
| `←` `→` `↑` `↓`, `Home`, `End` | Text | Moves caret within visible ruled lines |
| `Enter` / `Tab` | Text | Inserts line break (bounded to sheet height) / 4-space indent |
| `Backspace` / `Delete` | Text | Erases character in-place using active eraser without shifting neighboring words (or crosses out 1 char in Strike-Through mode) |
| `Ctrl + Backspace` | Text / Strike-Through / Inline Inputs | Crosses out the previous whole word on paper (or clears the entire inline Title / Search / Page Jump input box) |
| `Ctrl + C` | Any Page Mode | Copies current page plain text to system clipboard (even in read-only mode) |
| `Ctrl + V` | Text / Inline Inputs | Pastes clipboard text clamped to physical page margins (or into Title / Search / Page Jump boxes) |
| `Mouse Wheel` | Draw / Strike / Erase | Adjusts stroke width or eraser ring radius (`1.5–8.0 px`) |
| `Left-Click + Drag` | Draw / Strike / Erase | Draws freehand ink strokes, straight strike-through lines, or erases inside the cursor ring |
| **4-Color Pen** toolbar button | Top Toolbar | Opens color dropdown (`Blue`, `Black`, `Red`, `Green`) and tints the tool chip to match the active ink |

---

## 5. Crafting, Page Sewing & Harvesting

### Crafting & Upgrade Recipes
| Crafted Result | Ingredients | Required Tool | Duration | Location / Light | Skill |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Leather Survival Notebook** (`GEAR_Notebook`, 20 pages) | `2x` Cured Leather + `1x` Stack of Papers (`GEAR_PaperStack`) | Sewing Kit (`GEAR_SewingKit`) | `60 min` *(faster with Scissors)* | Anywhere, Light required | Mending (`ClothingRepair`) |
| **Stack of Papers** (`GEAR_PaperStack`) | `1x` Book (`GEAR_BookA`) | **Household Scissors** (`GEAR_Scissors`) | `10 min` | Anywhere, Light required | None |
| **Improvised Scissor Knife** (`GEAR_ScissorKnife`) | `2x` Scissor Blade + `1x` Cloth | None | `60 min` | Anywhere, Light required | None |
| **Sew +20 Pages** *(inside Notebook UI, up to 60 pages)* | `1x` Stack of Papers (`GEAR_PaperStack`) | Sewing Kit *(+ speed bonus with Scissors)* | `20 min` *(`12 min` with Scissors)* | Inside Notebook | `5%` Sewing Kit wear *(`2.5%` Scissors)* |
| **Bandages x3** *(Scissors bonus)* | `1x` Cloth (`GEAR_Cloth`) | **Household Scissors** in inventory | `40%` faster | Anywhere | Yields **3 Bandages** instead of 2 (configurable) |

### Harvesting & Sharpening
| Item | Action | Time | Tool | Yield / Condition Restored |
| :--- | :--- | :--- | :--- | :--- |
| **Household Scissors** | Sharpen | `10–15 min` | Whetstone | Restores `15–30%` condition |
| **Household Scissors** | Harvest / Disassemble | `15 min` | None | `2x` **Scissor Blade** (`GEAR_ScissorBlade`) |
| **Scissor Blade** | Harvest | `10 min` | None | `1x` **Scrap Metal** (`GEAR_ScrapMetal`) |
| **Improvised Scissor Knife** | Sharpen | `12–18 min` | Whetstone | Restores `12–25%` condition |
| **Improvised Scissor Knife** | Harvest | `15 min` | None | `1x` **Scrap Metal** + `1x` **Cloth** |

---

## 6. Pencil Map Survey & Scissors Mechanics

- **Pencil Map Survey**: Both `GEAR_Pencil` and `GEAR_PencilEraser` can survey the world map (`15` in-game minutes, native compass survey progress icon, `5%` default condition loss = `20` surveys per pencil).
- **Household Scissors**: Cuts **3 bandages from 1 cloth**, accelerates inventory clothing harvest, world curtain/pillow/towel breakdowns, mending repairs, and cloth/notebook crafting by `40%` (default). Poorly suited for frozen carcasses (`40%/hr` wear) and provides no struggle weapon bonus unless disassembled and crafted into an **Improvised Scissor Knife** (`0.75x` struggle damage, full utility knife capability).

---

## 7. Spawn Rates & Dynamic Loot Condition

### 1. One-Time 3D Tabletop Spawns
Placed deterministically once per save slot onto clear desk, table, counter, and workbench surfaces:
- **Default Difficulty Spawn Chance**: **Pilgrim `85%`** · **Voyager `70%`** · **Stalker `50%`** · **Interloper / Misery `35%`** *(all adjustable `0–100%` in ModSettings)*.
- **Key Indoor Scenes**:
  - *Up to 2 items*: Camp Office, Carter Hydro Dam, Milton Bank, Milton Post Office, Quonset Gas Station, Thomson's Crossing Community Hall, Forsaken Airfield.
  - *Up to 1 item*: Dam Trailer, Radio Control Hut, Lake Cabins, Trapper's Cabin, Milton Houses, Grey Mother's House, Coastal Houses, Fishing Cabins, Pleasant Valley Farmhouse, Maintenance Shed.
- **Weighted Item Pool**: Blue Pen (`16%`), Black Pen (`16%`), Pencil w/ Eraser (`14%`), Wooden Pencil (`14%`), Dual Eraser (`9%`), Scissors (`9%`), Red Pen (`8%`), Green Pen (`6%`), Sand Eraser (`6%`), 4-Color Pen (`2%`).

### 2. Container Loot Tables (`GearSpawner`)
Integrated across **19 vanilla loot tables**: `FileCabinet`, `Briefcase`, `EndTable`, `EndTable_bedroom`, `Dresser`, `GenericCabinet`, `FirstAidKit`, `MedicalSupplies`, `BathroomCabinet`, `Locker`, `LockerLocked`, `Safe`, `SafeInterloper`, `DepositBox`, `Workbench`, `ToolChestDrawer`, `BackPack`, `BackPackCoastal`, `Suitcase`, `PlasticBox`, and `VehicleGloveBox`.

### 3. Dynamic Spawn Wear Tiers
World-spawned stationery and scissors roll realistic non-zero starting condition across 4 weighted tiers (**Pristine `82–100%`**, **Lightly Used `55–81%`**, **Worn `28–54%`**, **Nearly Depleted `8–27%`**), scaled by both item durability (4-color pens and steel scissors hold higher condition than graphite pencils and erasers) and survival difficulty (`Pilgrim` favors pristine items; `Stalker` & `Interloper` favor worn/depleted stubs). Crafted items always start at `100%`.

---

## 8. ModSettings Configuration

All gameplay rules, pencil survey wear, scissors bonuses, quick-open hotkey (`N`), font size (`14–28`), per-item writing/erasing/cutting wear rates, difficulty tabletop spawn percentages (`0–100%`), and a one-click **Reset All Settings to Default** toggle are available under **Options → Mod Settings → Stationery Pack**.

---

## 9. Save Data & Building From Source

- **Per-Save Isolation**: All notebook documents, custom titles, bookmarks, ink strokes, and torn pages are stored per save slot in `Mods/StationeryPack_Data/<SaveSlot>/` via atomic `.tmp` file swaps and synchronized with TLD checkpoint saves, building transitions, and permadeath slot cleanup.
- **Build & Test**:
  ```powershell
  dotnet build StationeryPack.sln -c Release
  dotnet test Tests/StationeryPack.Tests/StationeryPack.Tests.csproj -c Release
  ```
- **License**: Distributed under the [GNU General Public License v3.0](LICENSE).
