# Graph Report - GreenGatekeepr  (2026-12-14)

## Corpus Check
- 181 files · ~100,029 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 109 file(s) not represented in the graph (top: .fbx 34, .mat 30, .shader 18)
- WARNING: 109 of 290 files seen (38%) have no supported extractor and are missing from this graph entirely. It may look complete while representing only part of the codebase.

## Summary
- 1777 nodes · 4965 edges · 117 communities (48 shown, 69 thin omitted)
- Extraction: 97% EXTRACTED · 3% INFERRED · 0% AMBIGUOUS · INFERRED: 172 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `277bf1a5`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Unity API Imports
- Tree and Lamp Placement
- Environment Meshes and Textures
- Tree Catalog and Setup
- Tutorial Progress and Guidance
- Sun Lamp Coverage
- Day Night Cycle
- Player Movement
- Shop and Upgrades
- Button and Swipe Input
- Compost Collection UI
- Sound Effects and Ambience
- Pest Defense Setup
- Gameplay Scene Setup
- Shop and Upgrades
- Mobile Camera Control
- Camera Modes and Clouds
- Runtime UI Components
- Projectiles and Damage
- Tree Growth and Decay
- Pest Defense State
- Pest Targeting and Attacks
- Main Menu Controls
- Shop and Upgrades
- Pest Spawn and Waves
- Tree Growth and Decay
- Inventory Scene Setup
- Pest Defense Setup
- Inventory Display
- Environment Scene Setup
- Gameplay UI Styling
- Mobile Attack Controls
- Mobile Scene Setup
- Water Supply and Tests
- Compost Collection UI
- Save Data and Storage
- Pest Defense State
- Pest Defense State
- Save Data and Storage
- Dialogue and Avatars
- Font License and Credits
- Gameplay Scene Setup
- Dialogue and Avatars
- Sun Lamp Prefab
- Save Data and Storage
- Water Supply and Tests
- Dialogue Portrait Baking
- Water Supply and Tests
- Model Prefab Setup
- Pest Targeting and Attacks
- Main Menu Scene Setup
- Gameplay Scene Setup
- Tutorial Progress and Guidance
- Gameplay Scene Setup
- Gameplay UI Styling
- Save Data and Storage
- Nest Beacon Rendering
- Water Supply and Tests
- Model Prefab Setup
- Camera Projection Blending
- Player Movement
- Menu Fog Transitions
- Environment Meshes and Textures
- Tree and Lamp Placement
- Dialogue and Avatars
- Shop and Upgrades
- Environment Meshes and Textures
- Environment Meshes and Textures
- Pest Spawn and Waves
- Character Movement Animation
- Compost Collection UI
- Tutorial Progress and Guidance
- UI Font Roles
- Pest Spawn and Waves
- Screen Safe Area
- Tree Growth and Decay
- Environment Meshes and Textures
- Dialogue and Avatars
- Pest Targeting and Attacks
- Gameplay Scene Setup
- Unity Solution Files
- Tutorial Interface Artwork
- Character Model Textures
- Tree Growth and Decay
- Text Line Breaking
- Emoji Artwork Attribution
- Unity Editor Version
- Menu Interface Artwork
- Menu Interface Artwork
- Environment Atlas Palette
- Ground Dirt Textures
- Inventory Item Artwork
- Unity API Imports
- Camera Switch Icon
- Blue and Gold Sprayer Equipment Icon
- Menu Animal Emblem
- Tutorial Direction Pointer
- Environment Texture Artwork
- Equipment Atlas Palette
- Ground Atlas Palette
- Pest Atlas Palette
- Tree Atlas Palette
- Pine Resin Icon
- Tree Sap Icon
- Palm Sap Icon
- Pest Corpse Icon
- Pine Sprout Icon with Tiered Needles and Pine Cone
- Oak Sprout Icon with Lobed Leaves and Acorn
- Palm Sprout Icon with Young Fronds and Amber Seed
- Twig Item Icon
- Cameron Sample Texture
- Cinemachine Checkerboard Texture
- Emoji Sprite Atlas
- Gameplay Crosshair Icon
- Environment Detail Palette

## God Nodes (most connected - your core abstractions)
1. `TutorialQuestManager` - 83 edges
2. `TreeEditController` - 78 edges
3. `ShopPanel` - 72 edges
4. `PestEnemy` - 65 edges
5. `SunLampPlacer` - 62 edges
6. `TreeGrowth` - 54 edges
7. `InventoryUI` - 48 edges
8. `MobileCameraRig` - 47 edges
9. `PestDefenseGame` - 46 edges
10. `AudioManager` - 46 edges

## Surprising Connections (you probably didn't know these)
- `AudioManager` --references--> `MenuWoodTap`  [EXTRACTED]
  Assets/Scripts/Audio/AudioManager.cs → Assets/Resources/MenuWoodTap.wav
- `MainMenuController` --references--> `MenuWoodTap`  [EXTRACTED]
  Assets/Scripts/UI/MainMenuController.cs → Assets/Resources/MenuWoodTap.wav
- `AudioManager` --references--> `SFX_Compost_Add`  [EXTRACTED]
  Assets/Scripts/Audio/AudioManager.cs → Assets/Resources/Audio/SFX/SFX_Compost_Add.mp3
- `AudioManager` --references--> `SFX_Compost_Ready`  [EXTRACTED]
  Assets/Scripts/Audio/AudioManager.cs → Assets/Resources/Audio/SFX/SFX_Compost_Ready.mp3
- `AudioManager` --references--> `SFX_Day_Transition`  [EXTRACTED]
  Assets/Scripts/Audio/AudioManager.cs → Assets/Resources/Audio/SFX/SFX_Day_Transition.mp3

## Import Cycles
- None detected.

## Hyperedges (group relationships)
- **Equipment, ground and pohon atlases have identical swatch artwork and matching SHA-256 hashes** — assets_3dassets_equipment_game_texture_atlas_palette_equipment_palette, assets_3dassets_ground_game_texture_atlas_palette_ground_palette, assets_3dassets_pohon_game_texture_atlas_palette_pohon_palette [EXTRACTED 1.00]
- **Tree-liquid icon family uses three silhouettes: resin lump, sap drop and filled vessel** — assets_resources_itemicons_getah_pinus_pine_resin_icon, assets_resources_itemicons_getah_pohon_tree_sap_icon, assets_resources_itemicons_nira_sawit_palm_sap_icon [INFERRED 0.85]
- **Cat-ear sunhat color, normal, and metallic-smoothness maps** — assets_3dassets_karakkter_main_menu_topi_meshy_ai_cat_ear_sunhat_2k_poly_20261202_texture_remesh_tri_sunhat_color_map, assets_3dassets_karakkter_main_menu_topi_meshy_ai_cat_ear_sunhat_2k_poly_20261202_texture_remesh_tri_normal_sunhat_normal_map, assets_3dassets_karakkter_main_menu_topi_topi_metallicsmoothness_metallic_smoothness_map [INFERRED 0.95]
- **Chibi color variants and surface maps share a UV layout** — assets_3dassets_karakkter_chibi_blink_ingame_blink_color_map, assets_3dassets_karakkter_main_menu_chibi_idle_blink_blink_color_map, assets_3dassets_karakkter_main_menu_chibi_mainmenu_metallicsmoothness_metallic_smoothness_map, assets_3dassets_karakkter_main_menu_meshy_ai_chibi_akimbo_20k_remesh_20261201_texture_remesh_quad_chibi_color_map, assets_3dassets_karakkter_main_menu_meshy_ai_chibi_akimbo_20k_remesh_20261201_texture_remesh_quad_normal_chibi_normal_map [INFERRED 0.95]

## Communities (117 total, 69 thin omitted)

### Community 0 - "Unity API Imports"
Cohesion: 0.05
Nodes (16): Green badge with a white up arrow, Beveled button faces and corner badges, Garden-themed button and icon sheet, Blue water-droplet icon, Acorn, watering can, pine cone, and seed-like icons, Round sprout and tool controls, Neutral inventory button frame, In-game chibi blink color map (+8 more)

### Community 1 - "Tree and Lamp Placement"
Cohesion: 0.06
Nodes (17): TreeEditController, ConfirmButton, EditAction, MovingLamp, MovingTree, None, PlacingNew, SelectedLamp (+9 more)

### Community 2 - "Environment Meshes and Textures"
Cohesion: 0.07
Nodes (5): EnvironmentRedesignGenerator, TreeAttackIndicator, GridOverlay, MenuForestBreeze, Crown

### Community 3 - "Tree Catalog and Setup"
Cohesion: 0.06
Nodes (11): TreeCareSetup, TreeEditSetup, StartingItem, ForestGenerator, TreeCatalog, Count, TreeFoliageStyle, Palm (+3 more)

### Community 4 - "Tutorial Progress and Guidance"
Cohesion: 0.07
Nodes (4): TutorialQuestManager, CurrentStep, Instance, IsTutorialActive

### Community 5 - "Sun Lamp Coverage"
Cohesion: 0.11
Nodes (5): SunLampPlacer, HighlightedLampIndex, Instance, LampCount, Lamps

### Community 6 - "Day Night Cycle"
Cohesion: 0.07
Nodes (16): EndGamePanelUI, IsOpen, DayCycleManager, ClockLabel, CurrentHour, DayLabel, DayProgress, Instance (+8 more)

### Community 7 - "Player Movement"
Cohesion: 0.05
Nodes (25): SimplePlayerAnimator, AnimationParams, State, States, Idle, Jump, Run, RunJump (+17 more)

### Community 8 - "Shop and Upgrades"
Cohesion: 0.11
Nodes (8): ShopPanel, AnyOpen, Instance, IsConfirmOpen, IsOpen, Row, SkipConfirm, Weapon

### Community 9 - "Button and Swipe Input"
Cohesion: 0.08
Nodes (7): HoldAttackButton, TouchSwipeArea, VirtualJoystick, IsPressed, Value, MenuButtonPress, SimpleButtonPress

### Community 10 - "Compost Collection UI"
Cohesion: 0.10
Nodes (5): DecomposerPanel, AnyOpen, Instance, IsOpen, GameItems

### Community 11 - "Sound Effects and Ambience"
Cohesion: 0.07
Nodes (27): SFX_Compost_Add, SFX_Compost_Ready, SFX_Day_Transition, SFX_Dialogue_Type, SFX_Footstep_Grass, SFX_GameOver, SFX_Lamp_Place, SFX_Pest_Bite (+19 more)

### Community 14 - "Shop and Upgrades"
Cohesion: 0.14
Nodes (10): InventoryItemDefinition, ShortLabel, InventorySlot, IsEmpty, InventorySystem, Instance, SlotCount, Slots (+2 more)

### Community 15 - "Mobile Camera Control"
Cohesion: 0.14
Nodes (5): MobileCameraRig, FocusPoint, IsIsometric, IsTransitioning, View

### Community 16 - "Camera Modes and Clouds"
Cohesion: 0.12
Nodes (7): CameraSwitcher, CurrentMode, Mode, FirstPerson, Isometric, WorldTapRouter, CloudCeilingController

### Community 17 - "Runtime UI Components"
Cohesion: 0.22
Nodes (3): RuntimeUI, Font, HeadlineFont

### Community 18 - "Projectiles and Damage"
Cohesion: 0.14
Nodes (5): Teleporter, ReceiveOnlyMode, PestSpawnedEvent, MobileBullet, BulletHitEvent

### Community 19 - "Tree Growth and Decay"
Cohesion: 0.11
Nodes (12): TreeGrowth, CanProduce, CareComplete, EffectiveStageDuration, HarvestReady, HasSunLamp, IsGrowing, IsMature (+4 more)

### Community 20 - "Pest Defense State"
Cohesion: 0.12
Nodes (12): PestDefenseGame, ActivePests, AllTrees, AllTreesDestroyed, EditMode, Elapsed, Instance, Kills (+4 more)

### Community 21 - "Pest Targeting and Attacks"
Cohesion: 0.14
Nodes (5): PestEnemy, IsAlive, IsCorpse, MarkerMaterial, TargetTree

### Community 24 - "Pest Spawn and Waves"
Cohesion: 0.13
Nodes (10): PestSpawner, AliveCount, IsActiveToday, SaveId, SpawnedCount, SpawningActive, SpawningSecondsLeft, WarningActive (+2 more)

### Community 25 - "Tree Growth and Decay"
Cohesion: 0.16
Nodes (5): TreeCarePanel, AnyOpen, CurrentTree, Instance, IsOpen

### Community 27 - "Pest Defense Setup"
Cohesion: 0.18
Nodes (3): PestDefenseSetup, TreeModelStages, IsReady

### Community 28 - "Inventory Display"
Cohesion: 0.18
Nodes (3): InventoryUI, IsOpen, SelectedItemId

### Community 31 - "Mobile Attack Controls"
Cohesion: 0.15
Nodes (9): MobileAttackInput, AmmoRemaining, CanUpgrade, IsReloading, Level, MaxLevel, NextMagazine, NextUpgradePrice (+1 more)

### Community 32 - "Mobile Scene Setup"
Cohesion: 0.18
Nodes (3): MobileSetup, CircleSprite, RoundedSprite

### Community 33 - "Water Supply and Tests"
Cohesion: 0.13
Nodes (11): WateringCanSupply, CanUpgrade, FillRatio, HasWater, Instance, IsFull, Label, Level (+3 more)

### Community 34 - "Compost Collection UI"
Cohesion: 0.14
Nodes (8): DecomposerBox, IsBusy, IsReady, PestRequirement, ProcessProgress, RemainingTime, StatusText, StoredPests

### Community 35 - "Save Data and Storage"
Cohesion: 0.19
Nodes (7): BoxSave, InventoryItemSave, LampSave, NestSave, PestSave, SaveData, TreeSave

### Community 36 - "Pest Defense State"
Cohesion: 0.14
Nodes (3): MenuCharacterIdle, Head, CharacterDetails

### Community 37 - "Pest Defense State"
Cohesion: 0.18
Nodes (6): IDamageable, TreeDurability, CurrentHealth, HealthRatio, IsAlive, IsImmune

### Community 38 - "Save Data and Storage"
Cohesion: 0.21
Nodes (3): MenuWorldPreview, PollutionFogController, Progress

### Community 39 - "Dialogue and Avatars"
Cohesion: 0.20
Nodes (5): DialogueBoxUI, CanShow, Instance, IntroSeen, IsOpen

### Community 40 - "Font License and Credits"
Cohesion: 0.12
Nodes (14): Juan Montoreano, Lilita (reserved font name), Lilita One, Open Font License FAQ, Nunito, Nunito Project repository (github.com/googlefonts/nunito), The Nunito Project Authors, Arimo (reserved font name) (+6 more)

### Community 54 - "Gameplay Scene Setup"
Cohesion: 0.23
Nodes (3): WeatherSystem, Instance, IsRaining

### Community 56 - "Save Data and Storage"
Cohesion: 0.24
Nodes (3): SaveSystem, HasSave, PendingLoad

### Community 61 - "Player Movement"
Cohesion: 0.27
Nodes (4): ITeleportable, OceanRespawn, SpawnPosition, SpawnRotation

### Community 63 - "Environment Meshes and Textures"
Cohesion: 0.42
Nodes (3): AuthoredUIValidation, Entry, Layout

### Community 65 - "Dialogue and Avatars"
Cohesion: 0.31
Nodes (3): DayTransitionOverlay, Instance, IsPlaying

### Community 72 - "Tutorial Progress and Guidance"
Cohesion: 0.29
Nodes (4): StationKind, Decomposer, Shop, WaterStation

### Community 73 - "UI Font Roles"
Cohesion: 0.60
Nodes (4): UIFonts, Body, Bold, Headline

### Community 74 - "Pest Spawn and Waves"
Cohesion: 0.40
Nodes (5): Phase, Done, Inactive, Spawning, Warning

### Community 76 - "Tree Growth and Decay"
Cohesion: 0.40
Nodes (4): TreeCareType, Fertilizer, Lamp, Water

### Community 81 - "Gameplay Scene Setup"
Cohesion: 0.83
Nodes (3): GameSettings, Sensitivity, Skin

### Community 83 - "Tutorial Interface Artwork"
Cohesion: 0.67
Nodes (3): Glowing circular outline, Solid white rounded square, Glowing rounded-square outline

### Community 84 - "Character Model Textures"
Cohesion: 0.67
Nodes (3): Cat-ear sunhat normal map, Cat-ear sunhat color map, Topi metallic-smoothness map

### Community 87 - "Emoji Artwork Attribution"
Cohesion: 0.67
Nodes (3): EmojiOne, EmojiOne sample, EmojiOne website (www.emojione.com)

### Community 88 - "Unity Editor Version"
Cohesion: 0.67
Nodes (3): Unity Editor revision d68c3f99a318, Project Version, Unity Editor 6000.3.14f1

## Knowledge Gaps
- **259 isolated node(s):** `Juan Montoreano`, `Lilita (reserved font name)`, `The Nunito Project Authors`, `Arimo (reserved font name)`, `Cousine (reserved font name)` (+254 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 391 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **69 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `ShopPanel` connect `Shop and Upgrades` to `Unity API Imports`, `Tree and Lamp Placement`, `Environment Meshes and Textures`, `Tree Catalog and Setup`, `Save Data and Storage`, `Environment Meshes and Textures`, `Tutorial Progress and Guidance`, `Button and Swipe Input`, `Compost Collection UI`, `Shop and Upgrades`, `Shop and Upgrades`, `Runtime UI Components`, `Gameplay UI Styling`, `Shop and Upgrades`, `Pest Defense Setup`, `Gameplay UI Styling`?**
  _High betweenness centrality (0.079) - this node is a cross-community bridge._
- **What connects `Juan Montoreano`, `Lilita (reserved font name)`, `The Nunito Project Authors` to the rest of the system?**
  _259 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Unity API Imports` be split into smaller, more focused modules?**
  _Cohesion score 0.0530442035029191 - nodes in this community are weakly interconnected._
- **Why does `TutorialQuestManager` connect `Tutorial Progress and Guidance` to `Unity API Imports`, `Tree and Lamp Placement`, `Environment Meshes and Textures`, `Day Night Cycle`, `Shop and Upgrades`, `Button and Swipe Input`, `Compost Collection UI`, `Pest Defense Setup`, `Runtime UI Components`, `Pest Targeting and Attacks`, `Shop and Upgrades`, `Pest Spawn and Waves`, `Pest Defense Setup`, `Inventory Display`, `Gameplay UI Styling`, `Save Data and Storage`, `Tutorial Progress and Guidance`, `Environment Meshes and Textures`, `Tree Growth and Decay`?**
  _High betweenness centrality (0.073) - this node is a cross-community bridge._
- **Should `Tree and Lamp Placement` be split into smaller, more focused modules?**
  _Cohesion score 0.05962059620596206 - nodes in this community are weakly interconnected._
- **Why does `TreeEditController` connect `Tree and Lamp Placement` to `Unity API Imports`, `Environment Meshes and Textures`, `Tree Catalog and Setup`, `Tutorial Progress and Guidance`, `Sun Lamp Coverage`, `Button and Swipe Input`, `Pest Defense Setup`, `Gameplay Scene Setup`, `Shop and Upgrades`, `Pest Targeting and Attacks`, `Shop and Upgrades`, `Water Supply and Tests`, `Pest Defense Setup`, `Inventory Display`?**
  _High betweenness centrality (0.072) - this node is a cross-community bridge._
- **Should `Environment Meshes and Textures` be split into smaller, more focused modules?**
  _Cohesion score 0.07425907425907426 - nodes in this community are weakly interconnected._