# Triggers, pick up and throw

What the buttons do. Control names refer to the Input Map in project settings; the keys named here are the defaults, and the player can change them (Settings → CONTROLS, see [settings.md](settings.md)).

## Attack (`shoot`, left mouse button)

What you hold decides: a gun shoots, a bat or knife swings, empty hands punch.

- **Single-shot guns:** one shot per click.
- **Automatic guns:** fire repeatedly while the button is held.
- Shooting is blocked while the gun's cooldown is still running.
- With an empty gun, the trigger plays a dry click instead.
- Shooting pushes you slightly backwards for guns that do this.

## Melee: fists, bat, knife

- Swings repeat while the button is held, each after a short wait. You can walk while swinging.
- A swing hits every enemy in a short box in front of you (about 35 px long, 22 px wide), once per swing, for as long as the swing lasts. A wall or door between you and him blocks the hit.
- Everything is held on the right: a bat back over the right shoulder, a knife in the right hand, the right fist jabs. After each swing it returns to the same place.
- **Fists:** knock an enemy down; he drops his gun. Finish him with Execute. Punching an enemy already on the floor does nothing.
- **Bat:** kills. Slower swing, longer wait.
- **Knife:** kills. The fastest swing.
- A bat or knife swing kills an enemy lying on the floor instantly.
- Melee makes no noise: nobody hears it.
- Bats and knives are picked up and thrown like guns. A thrown bat knocks an enemy down; a thrown knife kills him. A dodger who sees it coming slides out of the way (see [enemies.md](enemies.md)).

## Grab (`grab`, right mouse button)

One button does two jobs, depending on what is under your feet:

1. **A weapon lies within reach:** you pick it up. The one you were holding is thrown toward the mouse, with its remaining ammo, like any throw.
2. **Nothing within reach, and you hold one:** you throw it toward the mouse. A thrown weapon can knock an enemy down; a thrown knife kills (see [enemies.md](enemies.md)). It shatters glass in its way and flies on (see [shooting.md](shooting.md)).

Throwing does nothing if you hold nothing.

## Dropping

- Dying drops your gun on the floor near you.
- Enemies drop their gun when they die or get knocked down.
- Dropped guns keep their remaining ammo.

## Swapping

Picking up a gun while holding one swaps them: the held gun is thrown toward the mouse, so it can knock down (a knife: kill) an enemy in the way.

## Pickup sound

Each gun has its own pick-up sound, so you can tell what you grabbed by ear.

## Look (`look`, Shift)

- The camera always leans a little toward the cursor, so you see more of where you aim.
- Holding Shift leans much further, to scout ahead. You always stay on screen, near the edge at most.
- The lean follows the cursor's spot on the screen, so it eases in and out smoothly instead of running away.

## Slow motion (`slow_motion`, Alt)

- Holding Alt slows the whole game down, you as much as the enemies, while a meter drains (a full meter lasts 4 s of real time).
- Let go, or run the meter dry, and the game is back to normal speed. Running dry, it starts again only on a fresh press.
- The meter refills on its own, only over time: half a second after you let go, then 8 s from empty to full. It takes a little in the meter to start (red while there's too little).
- The meter is a battery in the top-left corner. It shows only while it isn't full.
- Game sounds (shots, hits, doors, steps) slow down with the game. The music keeps its speed.
- The look: the world washes a little toward blue, with soft dark edges, faint scanlines and red and cyan fringes at the edges, like a worn tape. It comes in over a quarter of a second, and goes the same way. You and the bullets keep your own colours.
- Moving, you leave afterimages behind you: neon silhouettes fading from cyan to magenta.
- Bullets fly with a warm tracer behind them.
- Kills don't freeze the game for a split second while it's slowed (hit stop): it's slow already.
- Pausing, dying, a restart or the stairs end it. Numbers are tuned on the player (`player/player.tscn`).

## Dash (`dash`, Space)

- A quick burst: moving, the way you're moving; standing still, toward the cursor. So you can shoot ahead and dash to the side or back.
- Nothing can hurt you during it: bullets fly on through you, swings miss, nothing knocks you down.
- No shooting, swinging, grabbing or finishing off mid-dash. You keep aiming at the cursor.
- Walls, furniture and glass stop it; doors get pushed as when walking; enemies don't block it (they don't when walking either).
- Not while holding a human shield, finishing off an enemy or lifting one.
- It runs on game time: slowed, you dash slowly too, and the wait runs slowly.
- Then a wait before the next. While it recharges, a square in the top-left corner shows it: its icon (`art/icons/dash.png`, drawn by `tools/icons/dash.py`) under a dark wedge that sweeps away clockwise from 12 o'clock as it recharges, the seconds left over it, and under the square the key it's on, as a keycap like in the controls menu, never wider than the square (Space shows as the space-bar bracket ⎵, long names are shortened or cut). Once ready the icon lights up for a moment and the square goes. Every ability's recharge will look like this. The slow-motion battery sits beside it.
- The look: he keeps facing the cursor, and the way he goes from there picks one of four animations: forward a lunge (arms swept back, legs split), back a hop (leaning in toward the aim, both feet pushing off ahead), left or right a sidestep (the lead foot reaching, the other trailing). Each runs crouch, launch, a held pose for most of it, a brake, settle, with in-between frames. He's smushed along the way he goes, easing in and out: squashed loading up, stretched in flight, squashed braking (a sidestep less). Whatever he holds stays in hand; a door he dashes through gets the shoulder but doesn't stop the poses. Poses are `dash_f`/`_b`/`_l`/`_r` (and the `gun_`, `bat_`, `knife_` ones) in `tools/anim/anims.py`, timed to 0.3 s: a different Dash Time ends them early or late. The smush is `DashSmush` in `player/Player.cs`.
- You leave afterimages, under you, and a whoosh plays (one of six, at random: `audio/dash.tres`).
- You have it from the start; later it moves into the progression system with the other skills (#10).
- Tuning is on the Player: Dash Speed, Dash Time (how long it lasts, all of it safe), Dash Cooldown.

## Barrier (`barrier`, Q)

- A bubble around you for 2.5 s that takes one hit for you: a bullet, a shotgun blast, a swing or a bite. It breaks on that hit, and for 0.15 s after nothing else hurts you either, so the rest of a shotgun's pellets don't kill you.
- Not while dashing. Its wait (10 s) starts when it breaks or runs out; its tile sits beside the dash's, the dash's way.
- The look, all pixel art at the game's size (`tools/anim/barrier.py` draws `art/barrier/` and `art/barrier.tres`; `effects/Barrier.cs` plays it): it grows out of you with a white ring (raise), then a gold shell with a white glint running round it (hold); its last 0.6 s it cracks and flickers dim toward espresso (warn); running out it bursts into specks (fade); a hit breaks it into shards with a white flash where you stood (pop), which stays there as you move on.
- Three colours only: gold `#DEB841` (its shadow side darker), white `#FEFFFE`, espresso `#363031` for the outline.
- You fling your hands out as it goes up (`barrier`, `gun_barrier`... in `tools/anim/anims.py`); whatever you hold stays in hand.
- Sounds: `audio/barrier_up.wav` going up, `audio/barrier_pop.wav` when it breaks (real recordings, levelled to the dash and glass).
- Tuning is on the Player: Barrier Time, Barrier Cooldown, Barrier Grace.

## Admin panel (`admin_panel`, F1)

Testing switches and tools, in runs from the editor only: see [testing.md](testing.md).

## Pause (`ui_cancel`, Esc)

Opens the Esc menu over the frozen floor: resume, load game, music, settings, quit to the main menu (the game saves itself at every floor start, see [saves.md](saves.md)). The game stays paused until it closes; Esc goes back one page, and from the first page resumes. Switching to another window (alt-tab) during a floor opens it too.

## Next song (`next_song`, N)

Skips to the next floor song, without pausing. See [music.md](music.md).

## Execute (`execute`, F)

One key, two takedowns. An enemy standing right in front of you comes first; otherwise the nearest enemy lying on the floor within reach.

**Stealth kill** (an enemy standing right in front of you, whichever way he faces; not a shield enemy from his shield side, nor the dog or the heavy enemy):
- You grab him and his gun flies out of his hands. He struggles for a moment, weaker and weaker, then goes limp.
- No clicks needed.
- Non-lethal style: no goo and no blood, he just slumps face down. He still counts as taken out.

**Finishing a downed enemy:** you drop onto him and crouch over him. What happens depends on what you hold:
- **Fists, or a gun** (dropped beside you first): every click is one blow. A random number of blows is needed (2 to 5); clicks while a blow is still landing don't count. Each blow cracks harder than the last, ending on the hardest crack right before the killing blow, which is a much bigger crush with the full splat.
- An enemy slumped against a wall: you step up to him instead of crouching on him, and with fists (or a gun) every blow is a kick to the head. He dies slumped over.
- **Bat:** every click swings the bat down on him. Always 3 blows. You keep the bat.
- **Knife:** no clicks. A moment on him, then one cut across the throat, blood squirting to the side. You keep the knife.
- Small goo splats build up under him with every blow.

**Both:**
- A gun in your hand is dropped beside you first (a bat or knife too, for a stealth kill).
- You can't move or shoot until it's over, and other enemies can still shoot you.
- The enemy can't act or get up while you're on him.

## Human shield (`shield`, E)

Pick up the nearest enemy lying on the floor within reach and hold him in front of you. Works with anything in your hand. Picking him up takes a quarter second: you reach down and pull him up as he gets to his feet, and you stand still meanwhile.

- **Holding him:** you move at 2/3 speed and turn slowly (at most a full turn a second), his legs walking in front of yours.
- **Attacking:** any gun still fires, from out past his right shoulder. A bat, knife or fists can't: you just carry him. Picking up, throwing and Execute are off while you hold him.
- **Bullets:** he takes enemy bullets coming from the front 120°, jolting and bleeding. After 5 he dies and drops, and you carry on. A shotgun blast kills him at once (and he takes the whole blast). Bullets from the side or behind still hit you, and he goes down with you.
- **Throwing him (right-click):** you shove him the way you face and he flies like a hard knockdown (about 7 tiles). The first standing enemy he slides into goes down too (a dodger who sees it coming slides out of the way), and he stops there: both are knocked down, alive. Thrown hard into a wall, he dies on it: flat against it with his arms flung out, a crash, goo splashing back off the wall, then he slides down it into a crumpled heap. Slowed down by then, he just slumps against it, alive, with a softer crash. Only the thrown body knocks enemies over, never the enemies he knocks down.
- **Letting go (E again):** barely shot (0 to 2 hits), you snap his neck: you stand still for 0.3 s, then a crack and he drops dead. Shot 3 or more times, you just drop his body.
- Tuning is on the Player: Shield Hits, Shield Drop After, Shield Speed, Shield Turn, Shield Front, Snap Time, Lift Time, Shield Throw Speed. How fast a thrown enemy must be to die on a wall or bowl an enemy over is on the enemy (Splat Speed, Bowl Speed).

## Blink (`blink`, C)

Vanish for a split second (`0.14 s`) and reappear in a straight line toward the cursor, up to `112 px` (about 7 tiles) away. Unlike Dash, Blink always travels in a straight line to where you aim and phases through interior walls and furniture.

- **Cursor distance:** if the cursor is closer than `112 px`, you blink to the cursor instead of overshooting. If that exact spot is inside a wall or piece of furniture, it walks back in `4 px` steps to the furthest clear spot.
- **Reachable floor only:** `LevelGrid.Reachable` checks that the landing spot is connected on foot, so blink lands only where you could also walk to and you can never get stranded (on the first floor the street is connected through the entrance, while on upper floors exterior walls seal off the outside). If no clear spot at least `16 px` ahead is available, Blink doesn't fire and keeps its charge.
- **Safety & cooldown:** while vanished you are untouchable (`Dodging`), cannot move, shoot, or grab, and can't blink while holding a human shield. On arrival you play the landing pose (keeping whatever weapon is in hand) and the `6 s` cooldown starts (shown as a HUD tile beside Dash and Barrier; `NoCooldowns` clears it).
- **Look & sound:** native pixel-art strips in `art/blink/` (`tools/anim/blink.py`: `out`, `in`, and 3 `trail` wisps along the line), 5 weapon-aware player landing poses (`*blink`), a `14 px` HUD icon (`tools/icons/blink.py`), and `audio/blink.wav`.
- Tuning is on the Player: Blink Distance, Blink Time, Blink Cooldown.

## Decoy (`decoy`, V)

Project a walking holographic copy of yourself straight toward the cursor (`player/Decoy.cs`). The clone matches your current look and held weapon, marches briskly forward (`145 px/s`), pushes open closed doors (without slamming enemies down), and automatically steers around walls and furniture into the more open hallway instead of getting stuck.

- **Distraction:** every enemy type (gunmen, melee enemies, shield enemies, heavies, dodgers, and dogs) prioritizes a visible decoy over you unless you stand right in their face, turning their aim, shields, bottle throws, dog charges, and gunfire onto the clone.
- **Shatter & daze:** when an enemy bullet, melee swing, or dog bite hits the decoy, it shatters in a cyan/pink chromatic burst (`art/decoy.tres`, `audio/decoy_pop.wav`) and briefly disorients (`0.85 s`) standing enemies within `120 px` with clear sight — jolting them back, resetting their aim, and spinning glitch sparks over their heads. Your own bullets pass through your hologram without breaking it.
- **Duration & cooldown:** lasts `5 s` (flickering during its final second before dissolving cleanly); its `10 s` cooldown starts once it shatters or fades (shown as a HUD tile beside Blink and automatically listed on the Skill Wheel; `NoCooldowns` clears it).
- **Look & sound:** live animated player sprites rendered through `effects/decoy.gdshader` (1 px cyan/pink VCR fringe, scrolling pixel scanlines, wall-turn glitch slices, bottom-to-top projection reveal), native pixel-art strips in `art/decoy/` (`tools/anim/decoy.py`), a `14 px` HUD icon (`tools/icons/decoy.py`), and `audio/decoy_cast.wav` / `audio/decoy_pop.wav`.
- Tuning is on the Player: Decoy Speed, Decoy Duration, Decoy Cooldown, Decoy Daze Radius, Decoy Daze Time.

## Skill wheel (`skill_wheel`, Middle Mouse)

Hold the middle mouse button to open a radial wheel around the cursor showing every active skill in `Player.ActiveSkills` (`DASH`, `BARRIER`, `BLINK`, `DECOY`, and any future skills added to `Player.ActiveSkills` or via `RegisterSkill`) with its 14 px icon, skill name, keycap tag, and cooldown state. The game keeps running at full speed while the wheel is open.

- **Using a skill:** move the cursor toward a skill slot and either **release middle mouse** or **left-click** to fire it immediately. Releasing inside the center deadzone cancels without using a skill, and left-clicking while the wheel is open never fires your gun.
- **Modular & scalable:** adding a new skill to `Player.ActiveSkills` puts it on the wheel automatically with no UI edits; the wheel dynamically scales its ring radius, backing disc, and card size to fit however many active skills the player has without clipping off-screen.
