# Architecture

How the code is put together, where new things go, and lessons learned the hard way.
Gameplay rules are in [mechanics/](mechanics/).

## The shape of the code

- **`core/Character.cs`** is the shared body of the player and every enemy: walking legs, the
  weapon in the hand, one-hit death (with or without blood), knockdown, being held down (`Pinned`),
  flinching under blows, the lying layer (falling, knocked down, slumped against a wall, getting up,
  dead). Everything that happens *to* a body lives here.
  Its melee half is **`core/CharacterMelee.cs`**: swings (`TrySwing`, hits checked each physics tick
  in `UpdateSwing`).
  **`core/CharacterMotion.cs`** is the upper body's look, which never changes timing: which animation
  plays (walking in step with the legs, standing or looking around, per thing in hand, an enemy's idle pose, and
  one-offs over that via `Act`: swings, throws, pickups, a hand on a door, finishers), plus small
  motions on top: leaning into a run and settling after a stop (with dust), a dip on pickups, a
  shoulder into doors, a throw's follow-through, an enemy's startle when he spots you.
- **Animations** are generated, not drawn: **`tools/anim/`** (Python, no packages) builds every
  character's frames from body parts posed per frame, taking heads, hands and colours from the
  hand-drawn sprites in `art/anim/<name>/` (`<name>_armed`, `_unarmed`, `_legs`, `_dead*`). It writes
  `art/anim/<name>/<animation>.png` and one `SpriteFrames` per character, `art/anim/<name>.tres`,
  which is the character's `Look`. Poses and timings are in `tools/anim/anims.py`; rebuild with
  `python tools/anim/build.py`. A new outfit: its hand-drawn sprites in `art/` (or a recolour of an
  existing enemy in `tools/anim/outfits.py`), its name in `build.py`. A melee weapon's animations are named after it (`bat_swing`), so a new one needs
  poses there too. The player's dying animations (`die_kick`, `die_crawl`, `die_one_arm`, 104 x 104 so the slide
  fits) are in `tools/anim/dying.py`; `Character.Die` plays one at random when a look has any `die_*`, and paints goo along its slide (`slide_<name>` metadata, per frame).
- **Walking:** the legs (and the arms swinging in step) run a 12-frame walk cycle driven by distance
  moved, not time: one full cycle (left foot, then right) per `Stride` pixels, set per character
  (player 133: about 180 steps a minute at top speed, a running rhythm; enemies 80: a stroll on patrol,
  a run when chasing). Shorter strides look like scurrying. Goo footprints keep their own spacing (20 px).
- **`player/Player.cs`** and **`enemies/Enemy.cs`** build on `Character`. The player adds
  keyboard/mouse control, the camera and the takedowns (executions, stealth kills); the enemy adds
  the AI (behaviours, sight, hearing, chasing, route-finding). **`enemies/Dog.cs`** builds on `Enemy`:
  it barks and charges instead of shooting, and nothing knocks it down. **`enemies/Heavy.cs`** builds on
  `Enemy` too: he walks at you and swings his fists (`weapons/heavy_fists.tres`), only bullets hurt him
  (each bullet calls `Character.Shot`, which kills anyone else), and he bleeds out. The dog's and the
  heavy enemy's art is drawn whole in code, by `tools/anim/dog.py` and `tools/anim/heavy.py`.
  **`enemies/ShieldEnemy.cs`** is an ordinary enemy behind a shield: `Enemy.Blocks` says whether a hit from some
  direction lands on it, and bullets, blows, doors, thrown things and grabs ask it first (`Enemy.Fend`).
  **`enemies/Dodger.cs`** slides out of bullets and thrown things: `Character.Dodges` says whether something flying at
  someone misses him (you mid-dash; a dodger who sees or hears it coming, which starts his slide), and bullets (looking a
  little ahead), thrown weapons and thrown enemies ask it first. `Enemy.HearBang` tells every enemy within earshot of a
  gunshot (`core/Noise.cs`), which puts a dodger on guard. `Enemy.Wants` is which weapons an unarmed enemy goes for. His
  headband's tails are simulated per animation by `tools/anim/headband.py`.
- **`weapons/`**: `WeaponData` is one weapon's settings, saved as a data file per weapon (`*.tres`);
  melee weapons (bat, knife, the player's fists and the heavy enemy's) tick `Melee`. `Gun` is the weapon in a hand and
  does the shooting. `Bullet` flies and hits. `WeaponPickup` is
  a gun on the floor or in the air (dropped or thrown). On the floor a weapon is drawn the size it is
  in hand, with no outline, over its shadow. Its floor picture (`FloorLook`) is seen from the side, so
  a pistol shows its grip.
- **Ability icons** for the HUD (and later the progression system): **`tools/icons/<name>.py`** (Python, no
  packages) draws `art/icons/<name>.png`, one 14 px picture, shown in a 16 px square (`Main.Tile`); rebuild with `py tools/icons/dash.py`.
- **Skill effects** are pixel art like everything else, never lines drawn in code (those come out sharper than
  the game's pixels and look pasted on). The barrier's bubble: **`tools/anim/barrier.py`** draws its strips
  (raise, hold, warn, fade, pop) into `art/barrier/` and `art/barrier.tres`, which `effects/Barrier.cs` plays;
  the player's own pose for raising it (`barrier`, `gun_barrier`...) is in `tools/anim/anims.py`. The blink's
  phase tears and trail wisps: **`tools/anim/blink.py`** draws `out`, `in`, and `trail` into `art/blink/` and
  `art/blink.tres`, which `effects/Blink.cs` plays; the player's landing pose (`blink`, `gun_blink`...) is in
  `tools/anim/anims.py`.
- **Rain** (level 1 only): an `effects/Rain.cs` node right after the level's Floor layer. Drops fall only where
  there's sky (asphalt, sidewalk and road-line tiles with no wall on them) and only inside the camera's view: a
  short slanted streak (straight down, rain comes toward the camera, so streaks stay short and the splashes do
  most of the work), then a splash. A drop landing by the building is drawn whole even where it crosses the
  roof's edge (it's in the air above it), so drops never pop out of walls. The wet ground is a shade darker.
  Gusts swell the rain and lean it harder in slow waves; lightning flashes every 9–22 s, as bright as how much of
  the outside is in view (none deep inside the building, none with flashes off); the roof drips all along the
  outer walls. **`tools/anim/rain.py`** draws the streaks (one per slant) and 4 splash variants into `art/rain/`.
- **A weapon's first look on the floor** (until anyone picks it up, drops or throws it): the katana and knife
  stand stuck in the floor (`WeaponData.PlantedLook`), the guns and bat lie flat with a faint glint now and then
  (`WeaponData.FloorShine`, drawn over the floor look). **`tools/anim/weapon_floor.py`** draws the knife's and the
  glints into `weapons/`; the katana's (`katana_planted`) is hand-drawn. Weapons leaning on walls were tried and
  dropped: seen from straight above, with walls drawn as flat strips, a leaning weapon just looks like one lying
  crooked.
- **Props, walls and floors** are generated too: **`tools/props/build.py`** (Python with Pillow) draws
  every `props/<name>.png`, the wall tiles `levels/walls3.png` and the floor tiles `levels/floors4.png` and `.tres`
  (drawn in `tools/props/floors.py`; the test level still uses the older `floors3`);
  rebuild with `python tools/props/build.py` (or name some props: `... build.py sofa bed`).
  - The look: real shapes and materials (dark wood with grain, velvet, leather, porcelain, chrome) lit by
	the room's neon, a faint cyan on top and left edges and pink on bottom and right, glowing only where
	something gives off light (lamps, screens, LED strips). Glowing sprites are padded with see-through
	pixels, centred on the body, so swapping art never moves a prop.
  - What stands and what lies flat must read at a glance: furniture (`props/Prop.cs`, a `StaticBody2D`
	on the furniture layer with collision boxes) casts a shadow down-right on screen however it's
    turned, as long as its `Height` (3 low, like beds and tables; 4 counters and safes; 6 tall, like
    wardrobes, fridges and arcades). Rugs (`rug_*`, z 0: under the goo and everyone) and floor clutter
    (z 2: the keytar, pizza boxes, the duffel bag) cast none, and are walked over. Windows sit on the outer
    walls (z 5, no collision); the concrete pillar is on the world layer like a wall (stops bullets and sight).
  - Walls are drawn as seen cut through from above: a dark outline, the two faces, and the core between
    them, with a square post on every corner, junction and wall end. The sheet: 16 columns, one per
    neighbour mask (a wall north 1, east 2, south 4, west 8). Rows: 0 drywall (white board, yellow
    insulation, studs), 1 outer walls (brick), 2 the drop shadow, 3 concrete block, 4 white painted brick,
	5 timber. Each inner wall's material is picked by the floors beside it: block next to bathrooms and
	kitchens (tiled floors), drywall along hallways, timber next to wooden floors, painted brick
	otherwise; corners and junctions take what most of the walls running into them are. Changing a wall's
    material is just painting its cells with the same column on another row.
  - Floors: rows 0 and 1 the street and sidewalk; rows 2 and 3 sixteen room floors (oak, honey and cherry
    planks, parquet, red, purple, blue and teal carpet, pink and pool tiles, black and white checker, terracotta,
    cream stone, lavender lino, purple velvet, polished concrete). From row 4 down, each level has seven or
    eight floors of its own in its own colours (lobby: cream marble and hotel carpet; spa: aqua mosaic and
    teak; office: carpet tiles and grey-blue; club: a lit dance floor, black and neon; penthouse: white and
    black marble, pale oak). Those are 32 px squares (2 x 2 tiles), most with variants (a stain, a crack,
    another vein) that `floorplan.py` scatters. Every room gets its own, and rooms side by side never share
    one, so the floor plan reads by colour.
- **Levels** can be drafted from a floor plan: **`tools/levels/`** (Python, no packages).
  - In `build.py` a level is a function: rooms as rectangles on the 8 px wall grid with 8 px between them (that
    gap becomes the inner wall, and a 16 px band round the lot the outer wall), the doorways, doors and glass cut
    into those walls, then furniture, stairs, guns, enemies and the player. Props are placed by name: the builder
    reads each one's collision boxes from its scene in `props/`.
  - `floorplan.py` works out the rest (each wall piece and its material, the floor tiles, shadows, windows) and
    checks the level: doors swing clear, no furniture in a wall or on other furniture, every room, enemy, gun and
    the stairs up reachable from the start, nobody waiting alone, no two rooms side by side with the same floor tiles,
    nobody who can see the player arrive, no walkers next to the arrival room.
  - `python tools/levels/build.py 3` prints level 3's numbers (screens of floor, enemies per screen, rooms) and
    problems, and draws its plan to `tools/levels/plans/level_3.png`: enemies are circles (filled stays put, a
    ring walks; cyan a gun, yellow a bat or knife, purple a dog, white the heavy, pink a dodger, blue a shield),
    the player magenta, guns lying about red diamonds, stairs up yellow, doors orange with their swing.
  - Add `--write` to write `levels/level_3.tscn`. It never writes over a level that's already there: once a level
    is edited in Godot, the scene is the truth and its plan in `build.py` is only where it started.
- **`props/Stairs.cs`**: stairs. Stairs up are the floor's exit: they open once every enemy is dead and
  call `Main.NextFloor`. Rules in [mechanics/floors.md](mechanics/floors.md).
- **`props/Door.cs`**: swinging doors, pushed by walking into them or by bullets (`Shove`); they block
  bullets and sight and slam enemies. Rules, including how to place doors, in [mechanics/doors.md](mechanics/doors.md).
- **`props/Glass.cs`**: glass panes (furniture you can shoot through), shattered by bullets, flying guns
  and doors (`Shatter`): the look swaps to the empty frame and the shards fly out and stay on the floor.
  Rules in [mechanics/shooting.md](mechanics/shooting.md).
- **`effects/`**: particles, screen shake (`ShakeCamera.Shake(pixels)`), hit stop (`HitStop.Freeze`), slow
  motion (`SlowMotion.Set`: game speed, sound speed and the music in one place; the player runs its meter),
  and its look: `slow_motion.gdshader` on a rect `Main` lays over the level at z 7 (over walls 5 and stairs 7);
  bullets and afterimages (`Afterimage.Leave`) sit at 8 and the player is lifted to 9 while slowed, so they keep their colours
  (unslowed, a dash's afterimages sit at 3, just under the living),
  `Effects.Spawn` for dropping an effect into the level, spent casings (`Shell.Eject`, one per shot; also a flicked cigarette and bottle shards), a drinker's thrown bottle (`Bottle.Throw`), and the decoy skill's hologram clone (`player/Decoy.cs`, `effects/decoy.gdshader`, `effects/DecoyEffect.cs`, `art/decoy.tres`), and the teleport skill's shadow pools, smoke and map marker (`effects/Teleport.cs`, `art/teleport.tres`, drawn by `tools/anim/teleport.py`).
- **`effects/GooCanvas.cs`**: all goo on a level's floor, painted once into one canvas that never
  clears (a hidden `SubViewport`, redrawn only on frames where a splat lands), so splats cost nothing once they've landed. Splats are clipped
  in `art/goo_stamp.gdshader` by a straight line from the splat's centre through one level-wide 8 px wall and glass texture (using pooled stamp
  sprites), so goo flows straight through open doorways and stops at walls, glass panes and behind pillars. Anything that bleeds calls the static
  `GooCanvas.Splat` / `Spray` / `Bleed`; `Main` builds one per level, like the level grid.
- **`audio/`**: sounds: effects as WAV (cheapest to play; Godot packs them small), music as MP3 (a WAV
  song would be ten times the size). A sound that should vary is an `AudioStreamRandomizer` file (`*.tres`)
  listing its takes; it picks one and shifts the pitch a little on every play.
- **`core/Noise.cs`**: gunshots alert enemies in earshot (the three with the shortest walk come).
  **`core/LevelGrid.cs`** is the map enemies
  route on: 8 px squares, closed where an enemy's body (plus a margin) would touch a wall, furniture or
  the edge of the floor. Routes come from Godot's `AStarGrid2D` and are pulled straight along open squares
  with a grid line check. It builds directly from wall tiles (`ReadWalls`, shared with `GooCanvas`) and static
  furniture shapes on frame 0 (~2.6 ms), and keeps them when the same floor restarts: walls and furniture never move.
  A route may cut across the corner of a closed square (the line was checked), so "closed" is not
  "stuck": an enemy only counts as wedged when his body actually overlaps something (`Wedged`), and then
  steps straight out (`StepOut`) with nothing stopping him before routing on.
- **`ui/Style.cs`**: the game's own colours, pixel fonts, and shared VCR on-screen display helpers
  (`Osd`, `Tri`, `PauseSign`, `Band`, `Lines`, `Timecode`), used by the menus, death screen, rewind, HUD, admin panel
  and the stairs' arrow. A colour, font, or OSD piece used in more than one place goes here.
- **`ui/Menu.cs`** (scene `ui/menu.tscn`, where the game starts): the main menu and the Esc menu,
  drawn in code like a VCR's on-screen display (VT323 and Silkscreen fonts in `ui/fonts/`, licences
  beside them). The Settings page works through `core/Settings.cs` (below).
  It is also the loading screen (`ui/MenuLoading.cs`): `Menu.LoadScene` reads a scene (with every floor in it, and all
  the music) a few pieces a frame while the game waits paused under it, then switches. It only shows
  if that takes a moment (over 0.25 s), then stays at least 0.6 s. The first load of a run also draws
  every shader once, hidden under it, so no effect stutters the first time it shows up mid-play (the
  graphics driver builds a shader the first time it's drawn). Its pictures are in `ui/loading/`,
  one at random each time, filling the screen (cropped to fit). Make them 400 x 225, the game screen's
  size in pixels, so each picture pixel is one game pixel; a bigger one is shrunk on screen and loses
  its crisp pixels.
- **`ui/DeathScreen.cs`**: what you see when you die (`Main` adds it). On its own layer, over the floor and under
  the HUD and the Esc menu, `ui/death.gdshader` zooms in on your body and turns the floor neon; over that, the Esc
  menu's tape display has stopped (its tracking band, scanlines and counter: `Style.Band`, `Style.Lines`,
  `Style.Timecode`), with the restart key and REWIND in the top left. Its beats are milliseconds of real time after
  you die; R restarts the floor on any frame, as always, and the fresh floor plays the try back (`Rewind`).
- **`ui/Rewind.cs`**: R played back, without holding anything up. `Main` keeps a tape of the floor (`Rewind.Record`:
  where you and every enemy have been, a point every 4 px they move) and hands it to the fresh floor on R
  (`Rewind.Take`). That floor is yours at once; over it, everyone who moved races home the way they went, as
  see-through pink and cyan ghosts (`Afterimage.Silhouette`, z 3, under the living) that melt into the real ones in
  0.35 s. Meanwhile the death screen's REWIND stays up with its key pressed (`DeathScreen.Sign`), a tracking band
  races up and the counter spins back to 0:00:00, then PLAY for a second. The top-left sign gives way to the
  HUD's dash and battery.
- **`ui/SkillWheel.cs`**: radial skill selector opened on Middle Mouse (`skill_wheel`), added to the HUD by `Main`. Reads `Player.ActiveSkills` dynamically and scales its pixel-stepped backing disc, ring radius, and card size to fit however many active skills the player has without slowing the game.
- **`ui/FloorClearBanner.cs`**: tilted translucent VHS-slash banner on the HUD (`Main` shows it on floor clear and final-floor win). Uses `Style`'s OSD lettering, colour-split lock-in, scanlines, pink/cyan neon rails and forward triangles on a real-time clock, then slices off-screen automatically.
- **Teleport** (T, `Player.TryTeleport`): the camera pulls out to `MapZoom` 0.5 (whole art pixels still) over the floor with a violet wash (`Main`), a shadow pool gathers under you and a marker follows the cursor (crossed out where you can't stand or can't walk to). Click: the camera dives back in, you sink (hittable), the camera flies to the spot while you're gone (the only safe moment, `Dodging`), you form pixel by pixel out of a new pool for 1 s (`effects/teleport.gdshader`; hittable, can't act; it makes a noise that brings enemies within 200 px to look), bursting out whole at the end, then the 20 s cooldown. Right-click or T again cancels while picking, for free.
- **`ui/EnemyTracker.cs`**: HUD overlay for the two enemy-tracking skills (`Main` adds it under the ability tiles). When `last_one` is on and 1 enemy remains alive, highlights him with hot-pink brackets and a small directional arrow; when `ping` (X, `Player.TryPing`) fires, emits a brief cyan pulse ring and points cyan arrows/markers to every living enemy for ~1.15 s.
- **`core/SkillTree.cs`** + **`ui/MenuSkills.cs`**: the skill tree, read left to right: one row per skill (the skill, then its upgrades, each needing the one before; some fork into two ways of playing, only one of which can be on) and passives (`door_kill` / Door Slam in `props/Door.cs` makes player-slammed doors kill non-`KnockProof` enemies; `lethal_fists` / Iron Fists in `core/CharacterMelee.cs` makes bare-handed punches lethal while keeping `KnockProof` dogs immune). The SKILLS page (Tab in a floor, or SKILLS in the Esc menu) shows the picked node's looping gameplay preview on the left and the tree as scrolling icon badges on the right: cyan frames are in the game, yellow ones not made yet; ON is lit with a tick, OFF dimmed, LOCKED dark with a padlock. To fix (Gemini): the page looks too pixelated and is hard to look at. For now each node is just on or off (no points yet), saved in `skills.json` beside `settings.json`. A skill switched off can't be used and leaves the wheel. Passives sit on their own PASSIVES tab (1/2 or a click). Icons: `art/icons/<node id>.png`, passives in `art/icons/passives/`, drawn by `tools/icons/skill_tree.py` (an upgrade is its skill's icon with a corner mark).
- **`core/Music.cs`**: all music, one player that outlives scene changes (menu song, floor songs, the
  clear song, skip, shuffle, loop, volume). Rules in [mechanics/music.md](mechanics/music.md).
- **`core/SaveGame.cs`**: one JSON file per named playthrough in `Documents/My Games/Rent Day/Saves`
  (the game's own storage on other systems), each with a backup of the one before. `Main.NewGame` and
  `Main.Continue` start a run; every floor start saves it (`Main.Checkpoint`: the floor and the gun you
  came with). Rules in [mechanics/saves.md](mechanics/saves.md).
- **`core/Settings.cs`** (an autoload, so it runs before any scene): the player's settings in
  `settings.json` next to the Saves folder, applied at start and on every change: window, vsync, FPS cap,
  brightness & colorblind filter (`ui/accessibility.gdshader` on a top `CanvasLayer`), crosshair colour,
  difficulty & game speed, hold/toggle controls, visual bark alerts, Master/Music/Effects volumes, screen
  shake, flashes, keys moved off their defaults, and full reset. The Settings page in `ui/Menu.cs` edits
  them. Rules in [mechanics/settings.md](mechanics/settings.md).
- **`Main.cs`**: the top of a run: loads the current floor from its `Floors` list, carries your gun
  up the stairs (static fields outlive the scene reload), HUD, restart, the Esc menu (on Esc, or when the window loses focus), camera limits, builds the level grid, and fences the map's edge (on the furniture layer: nobody walks or is thrown off the map, bullets fly on).
- **`debug/`**: testing switches (`DevSettings.Current`) and the admin panel (`AdminPanel`, F1), in editor runs and demo builds only.

## Where new things go

- Affects both you and enemies: `Character`. Enemy-only: `Enemy`. Player-only: `Player`.
- A new gun or melee weapon: a new `WeaponData` file in `weapons/`, no code.
- A new visual effect: its own scene, spawned with `Effects.Spawn` into the level (never as a
  child of a character, or it moves and dies with them).
- A new floor: a level scene in `levels/` (floor, walls, props, doors, guns, enemies, the player at the
  arrival stairs), added to Main's `Floors` in `main.tscn`. Keep a door's whole swing, doorways and the
  stairs clear of furniture, and leave enemies a way round it: a square of their route map closes
  when furniture comes within 10 px of its middle, so gaps under about 24 px are walls to them.
- A new prop: a drawing function and a line in `PROPS` in `tools/props/build.py`, then its scene in
  `props/` (copy one of the same kind).
- A new testing switch: a field in `DevSettings`, an `if` where it matters, and a line in
  `DevSettings.Switches` (both `ActiveSummary()` and `AdminPanel` read it).
- A new shader: its path in `Menu.Shaders` (`ui/MenuLoading.cs`) too, so the loading screen builds it up front (else it
  may stutter the first time it shows).
- A new active skill: add an `ActiveSkill` entry in `Player.CreateDefaultSkills()` (or call `Player.RegisterSkill` at runtime), and `ui/SkillWheel.cs` displays and triggers it automatically. Add looping `138×60` gameplay preview strips in `art/previews/<id>_1.png` (`_2.png`, ...) via `tools/previews/record.gd` + `pack.py` so `ui/MenuSkills.cs` plays them automatically in the left preview monitor. Give it a node in `core/SkillTree.cs` with the same id, and start its `Try...` method with `if (!SkillTree.Has("<id>")) return false;`.
- A new action (key): in Project Settings → Input Map, and a single `KeyAction` entry in `Menu.KeyActions` (`ui/MenuKeymap.cs`), so it appears automatically in both the Settings → Controls tab and the color-coded Visual Keymap (`Ctrl`, Skill Tree, or Controls).
- A new sound effect: an `AudioStreamPlayer2D` as usual; it lands on the Effects bus by itself.
- A new setting: its normal value in `Settings.Values`, what it does in `Settings.Apply` (or read it where
  it matters), and a row in `Rows` in `ui/Menu.cs`.
- A new menu page: build it from the pieces in `ui/Menu.cs` (`Page`, `Line`, `Value`, `Bar`, `Progress`,
  `Scrollbar`, `KeepInView`, `Tri`, `PauseSign`), so it looks and works like the others.
- A new check: a method and a line in `RunAll` in `tests/TestRunner.cs`, run by `test.sh` (see
  `docs/mechanics/testing.md`). An animation the code plays by name goes in its list there too. `tests/` is left
  out of exports twice: the preset's exclude filter for the file, `RentDay.csproj` for the compiled code.

## Conventions

- **Plain names** for code, files, art and docs: what the thing is in everyday game terms (`Enemy`,
  `Player`, `Menu`, `vignette`), never a theme word or nickname for it.
- Scripts find each other through groups set in the scenes: `player`, `enemies`, `pickups`, `doors`.
- Physics layers (named in Project Settings): world, player, enemies, bullets, furniture, doors, glass.
  `core/Layers.cs` mirrors them in code. Furniture blocks walking only; doors block bullets and
  sight only; a glass pane is furniture plus glass until it breaks (bullets and flying guns hit glass,
  and shatter it).
- Draw order, bottom to top (z index): floor and rugs 0, goo 1, corpses, floor guns and clutter 2,
  furniture and doors 3 (bodies and goo go under them), the living 4, walls 5 (over everyone, so
  brushing a wall never looks like being stuck in it), sparks, smoke and flying goo 6, stairs and
  slow motion's tint 7, bullets and afterimages 8 (a dash's at normal speed, and the rewind's ghosts: 3), and you while slowed 9. Set with each scene's
  z index, or in code where the thing is made.
- Tuning values live in the Inspector (scene and data files), not in code.
- **Every ability with a recharge shows it the dash's way** (`Main.DrawDash`): a 16 px square (`Main.Tile`) in the
  top-left corner, only while it recharges; its 14 px icon (drawn by `tools/icons/<name>.py`, white-ish figure, cyan and
  pink accents) under a dark wedge sweeping away clockwise from 12 o'clock; the seconds left over it; under the square
  its key as a keycap, never wider than the square. New abilities sit beside it in a row and reuse that drawing.
- **Green belongs to the crosshair** (`ui/crosshair.png`, the mouse cursor in Project Settings): no green in
  levels (floors, walls, props, enemies, goo), so the pointer always stands out.
- Every enemy's defaults are in `enemies/enemy.tscn`; set a single enemy's values in the level.
- **Change scenes with `Menu.LoadScene`** (or `Main.NewGame` / `Main.Continue` for a run), never `ChangeSceneToFile`:
  that reads the scene on the spot and freezes the game. The scene it loaded stays in memory, so the
  stairs and restarts (which reload the same scene) never touch the disk.

## Icon and builds

- **Icon:** `icon.png` is the game's icon (window, taskbar); `icon.ico` is the exe's icon on Windows,
  with a simplified 16 px version for small views. Both are set in Project Settings → Application → Config.
- **A Windows build:** Project → Export → "Windows Desktop" (`export_presets.cfg`). It writes
  `RentDay.exe`, `RentDay.pck` and a `data_RentDay_windows_x86_64` folder; send all three together.
  The preset's Custom Features holds `demo`, which keeps the admin panel (F1) in the build, every switch
  normal at each launch; clear it for a build without the panel. Exporting needs this Godot version's
  export templates (Editor → Manage Export Templates).
  The editor's MCP plugin (`addons/godot_ai/`) is a personal tool, not in the repo: git ignores it, so a
  fresh copy needs it installed, or shows errors because `project.godot` still names it. Where it is
  installed, the preset's exclude filter leaves it out of the build, and the plugin takes its game
  helper out of the build itself.
  From the command line, Godot's console exe with `--headless --export-release "Windows Desktop" <path to RentDay.exe>`
  does the same, but may not exit on its own after it's done.

## Lessons learned

- **Close a scene or data file in Godot before editing it outside Godot.** The editor keeps its
  own copy in memory and can save it over the outside edit; this has wiped files before. A tab
  in the background counts too: running the game saves open scenes. If in doubt, close Godot
  without saving and reopen.
- **C# changes need a build** before the editor or the game sees them.
- **Renaming an exported field drops its saved values.** Scenes and data files store each value under
  the field's name; after a rename Godot quietly ignores the old name and uses the default. Rename it
  in the `.tscn` and `.tres` files too (with those files closed in Godot).
- **Let Godot finish importing before running the game** after rebuilding animations or replacing art.
  An import that overlapped a game start once failed silently: the new image was left as a `.tmp` in
  `.godot/imported`, yet Godot counted it as done and kept the old, shorter strip, so a 12-frame walk
  showed 4 blank frames (the player vanished walking with a bat). A forced reimport doesn't fix it,
  because Godot thinks it's current: send that image's `.ctex` and `.md5` in `.godot/imported` to the
  Recycle Bin and rescan.
- **A build that adds new animations: build, let Godot import, then build again.** The editor reloads a
  character's frames file (`art/anim/<name>.tres`) when it changes, but if the new strips aren't imported
  yet the reload fails and it keeps the old copy, which the next game start saves over the build (the
  new animations vanish, and a missing one left the gun hidden). The second build, once the strips are
  imported, reloads cleanly.
- **Fast things skip thin things.** A bullet moves further each frame than a door is thick, so
  bullets check the whole stretch they fly, not just where they land.
- **The game starts from the main menu (`ui/menu.tscn`);** New game or Continue loads `main.tscn`.
  F6 runs just the open scene, for testing one piece (running `main.tscn` that way skips the menu).
- **Disk reads can stall the game.** A first read of a file off a slow drive (an SD card) took up
  to half a second, so anything loaded mid-play (songs) is read up front, on the loading screen.
- **Don't use Godot's background loading (`ResourceLoader.LoadThreadedRequest`).** In 4.7 it crashed
  the game outright (no error, no log) handing over a scene with C# in it, and Godot's tracker has
  open bugs about it. The loading screen reads on the main thread instead, a few pieces a frame.
- **Testing switches stay local:** git ignores local changes to `debug/dev_settings.tres`, so the
  repository always holds a normal game.
- **A skill's look is made like the characters, not drawn in code.** The barrier's first look drew lines and
  shapes each frame in `_Draw`, and it felt pasted onto the game. Why, so the next skill skips it:
  - Lines drawn in code come out at the window's size (the stretch mode is `canvas_items`), four times sharper
    than the 400x225 art; half-pixel sizes and smooth spinning shimmer instead of stepping.
  - No dark outline and no light side, where every character and prop has both.
  - Too many colours (gold, amber, magenta, cyan, pink): the game's effects use two or three.
  - Shapes that read as a screen overlay (a spinning octagon, orbiting arcs), not a thing in the room.
  - Moves only by spinning and fading; nothing grows, holds, cracks or breaks.
  - The player didn't react, and the sound was another skill's sound pitched up and down.
  - The way that worked: a Python script draws frame strips at the game's pixel size (`tools/anim/barrier.py`),
    with an outline, a lit side, a few colours, and an animation for every moment (raise, hold, warn, fade,
    pop) timed in frames; a pose for the player; its own real recordings. Check it in a capture of the
    running game next to the characters before calling it done.
- **No other game's name anywhere in the repository** (code, comments, commits, docs).
