# Wii Sports' tennis, read from its code (2026-12-06)

The user's own disc (Wii Sports + Wii Sports Resort, USA, game ID SP2E01) was studied to make Tenis! feel better. This
page is what was found, in our own words and numbers, and what Tenis! took from it. Nothing of Nintendo's code or data
is in the repository; the extracted files stay outside it (below).

## How it was read

- `D:\Tools\dolphin\Dolphin-x64\DolphinTool.exe extract -i <iso> -g -s US/sys/sports/SportsPackUP.dol -o D:\WiiStudy\extract`
  (the bundle's Wii Sports is one DOL, 4.2 MB; the tennis archives are `US/sys/sports/Common/RPTnsScene/common.carc` and
  `Stage/RPTnsScene/tns_Field_a.carc`: LZ77-compressed U8 archives, models, effects and the court's collision, no
  parameter files: every number is in the code).
- The DOL turned into an ELF (sections at their addresses, `.rodata` and `.sdata2` read-only so constants resolve) and
  analysed with Ghidra 12.2 headless (`D:\Tools\ghidra_12.2_PUBLIC`, JDK 25 in `D:\Tools\jdk-25.0.5.1+2`; its settings,
  cache and temp moved to `D:\WiiStudy\ghidra_home` in `support/launch.properties`: the OSGi cache under AppData failed)
  with the **Gekko/Broadway CPU** from the GameCube loader extension (`Ghidra/Extensions/GameCubeLoader`, its
  `ppc_gekko_broadway.slaspec` compiled with `support/sleigh.bat`): stock PowerPC can't decode the paired-single
  instructions, and 138 of the 1074 tennis functions came out cut short. Small-data registers: r2 = 0x80501D40,
  r13 = 0x804FF500. Scripts in `D:\WiiStudy\scripts` (`SetRegs`, `DumpRange`, `DumpConsts`, `RefsTo`), the decompiled
  tennis region in `D:\WiiStudy\out\r2.c` (constants substituted).
- The Wii Sports decompilation (github.com/doldecomp/ogws, RSPE01) names the libraries and puts tennis at
  0x80214480-0x8024E334 in its build; this disc's build differs, and the tennis gameplay itself is unnamed there. Its
  sound list (`rp_Tns_sound.h`: 0x19 = the ball's bounce) led to the ball's code.

Addresses below are in SP2E01's `SportsPackUP.dol`.

## Units and time

Tennis works in **decimetres** (the line calls use 118.9 = the 11.89 m baseline, 54.9 = the doubles sideline, 64.0 = the
service line) and runs its physics **4 times a frame: 240 steps a second**, one step being the time unit (the scene's
calc calls the ball and players' step four times, `0x8024B770`). A per-step value v becomes v × 24 m/s; an acceleration
a per step² becomes a × 5760 m/s².

## The ball (`0x8025A5BC`, one step)

- **Gravity** 0.00216 a step²: **12.44 m/s²**, a little stronger than Earth's.
- **Air drag**: the velocity × 0.9986 every step: **29 % of the speed gone in a second** (e^-0.336 t).
- **Spin** is a vector, × 0.995 a step (70 % gone in a second).
- **The Magnus push**: 5.73e-3 × |spin| × |speed| a step, across the flight. While the ball still heads for the net it
  is scaled by (1 - |z| / 12.5 m)²: almost nothing beside the hitter, all of it past the net. So topspin never pulls a
  shot into the net; the dip comes after it. When the push would lift the ball (backspin) it is turned 75 degrees toward
  the flight: little lift, mostly a push along the flight (a slice skids on, low and quick).
- A **sidespin** value curves the ball sideways (with the speed) and kicks it at the bounce (then halves).
- **Bounce** (`0x8025AA48`, against the court's collision mesh, per surface from two small tables): an impulse with
  **restitution 0.75 on the court** (0.5 on walls and net posts) and **Coulomb friction 0.2**: the speed along the
  ground loses at most 0.2 × the speed of the fall, through the ball's spin at its contact point. The ball comes on.
- **Lines** (`0x8025A4D8`): in up to 5 mm outside the doubles lines; the service box 6 cm deep and 1 cm wide of its lines.

## Shots

- **Serve** (`0x80250BBC`): the ball's height at the hit over 3 m sets it: along the court 0.5 h + 0.6 a step (14.4 to
  26.4 m/s), upward 0.4 - 0.38 h (a low contact rises); hit in the top 2 % of the toss it's the **rocket serve**,
  1.95 a step (**47 m/s**), slightly down.
- **Rally shots** (`0x80250900`, `0x8025064C`): a designed **3 × 3 × 3 × 3 table** of launch speed and lift, interpolated
  (multilinear), by the hitter's distance from the net (1 m to 12.5 m), the swing's **power**, its **drive-to-lob** axis,
  and the contact height (0 to 2 m). From the baseline at 1 m: a weak drive leaves at 22 m/s (4.6 up), a medium one 28
  (3.8), a strong one 34 (3.6); they clear the net by ~0.6 m (apex 1.5-1.8 m), bounce 5 m, 7.5 m or 11 m deep (power
  is depth) and reach the far baseline 1.4 s, 1.0 s or 0.8 s after the hit. The lob: 14 m/s with 12 up, apex 5.8 m.
  `tools/tennis/wii_ball.py wii` flies these with Wii's step.
- **The swing's inputs** (`0x80250EA8`): power = (swing strength - 0.4) / 0.7, drive-to-lob = (the swing's tilt + 0.3) /
  1.1, both clamped 0..1; spin from the swing: topspin 0.17-0.52 rad a step, a slice is backspin plus sidespin
  (`0x8025A30C`).
- **Direction** = the racket face's angle at the contact (`0x80250A28`): early contact = pulled across, late = down the
  line; a player standing wide is pulled toward the middle.
- **The racket** (`0x802590E0`, `0x80259310`): an arc swept round the player, the ball hit when the racket passes its
  bearing (within 4 degrees a step) while it is 0.5 to 2.5 m away (height scaled) and the face within 70 degrees of
  square. Wii's "near enough counts". The players run by themselves to where a simulation of the ball and the swing says
  the racket meets it (`0x80258F50`).
- **The computer's shots** (`0x802524FC`): a random power, drive-ish 85 % of the time, a lob 15 %.
- **Skill** (`0x80252BD8`): every player's shot ranges are blended by a skill 0..2. Humans always get 1: the swing's whole
  range. The computer gets 2 × the human's skill rating (1 ± 0.2 with no human on the court): at 0 its power and lob
  axes are squeezed to 0.4-0.6 (every shot medium), plus speed-like values 0.4 / 1 / 2.
- A **hit-stop**: the manager can freeze the physics for some frames (its counter at +8/+0xC); what sets it wasn't traced.
- The avatar's clips (`tns_avatar_anim.brres`, CHR0 keyframes parsed): forehand and backhand 50 frames, serve 24, toss
  36; the audience's clap, jump and wait. **The forehand** starts with the racket already back (the player prepared as the
  ball came): frames 0-9 a slow start (the shoulder 5-7 degrees a frame), 10-14 the burst (22-26 a frame: contact at
  ~12-13, 0.2 s in), a dead stop at 15, the finish held frames 15-30 (~0.25 s) while the hips turn on another 40 degrees
  (86 in all), then a relaxed recovery frames 30-50 (~0.33 s).
- **Effects** (`sports_tennis.breff`): the ball's mark where it bounces, a spark at the racket, the rocket serve's own
  effect and slow motion, dust when a player jumps, sweat, a miss, a "good" burst in the player's colour.
- **Sound**: the disc's tennis music is for the menus, the results, the replays and the training only: **no music
  during a match**. A match sounds of the ball (bounce, hits, the racket's whoosh), the crowd's murmur while a serve is
  awaited (`SE_LV_ServeWait_Zawameki`) and its reactions: applause, surprise ("ooh", big and small), disappointment.

## What Tenis! took (TennisBall.cs, TennisMatch.cs)

- **The flight**: Wii's gravity, drag, spin decay, Magnus push with the net ramp and the backspin turn, integrated
  exactly per step (gravity and drag), so prediction and `Aim` (now a drag-aware solver) match the live ball.
- **The bounce**: Wii's impulse model with friction 0.2, restitution **0.68** instead of 0.75: our rally is slower and
  loopier than Wii's, and at 0.75 those balls came up to 1.7-2.1 m behind the baseline; at 0.68 (a grass court's) they
  are met at the baseline at 0.5-1.5 m.
- **Launch speeds** (`TennisMatch.LaunchSpeed`): drag slows the ball, so every kind of shot leaves quicker than before
  and arrives slower. Fitted per kind to reach the other player when it used to at pace 1, then `Quicker` 1.05 (~6 %
  sooner). Shots fly lower (a 13 m/s rally ball peaks at 3.5 m instead of 3.9, topspin at 3.7 instead of 5.7) and are met
  at 0.5-1.5 m instead of 0.35-1.05.
- **The rally's pace**: below 1 (the serve's slow start) the same arc in slow motion; above 1 the ball is really hit
  harder and flies flatter (before, the pace sped up time itself: the ball fell at twice gravity at the top pace).
- **Balance kept**: a ball the toy would reach with less than 0.05 s to spare goes by (`ReadyBefore`; on Hard the slower
  balls after the bounce were reached too easily), the together mode's net player reaches 1.5 m (was 1.7).

**The feel** (2026-12-07, in our own art: chibis, the brand's colours, our own sounds from `tools/music/sfx.py`):
- The swing's **held finish**: after the follow-through the finish is held 0.22 s while the body turns on (45 % of its
  follow-through turn more), then the relaxed recovery (`TennisPlayerView.HoldSeconds`, `HoldTurn`). Wii's burst and dead
  stop aren't copied: at the box's 30 fps a four-frame burst would make the racket jump (the hit stays evenly paced).
- A **split step**: the other side's toys hop 7 cm as a ball is hit, landing ready (`SplitStep`).
- **Bounce marks**: a chalky oval along the ball's way stays 1.8 s where it bounced (red-tinged out) (`TennisFx.Mark`).
- **Sweat**: from the 10th hit of a rally, drops fly off the hitter's head (`TennisFx.Sweat`).
- **The crowd**: an "ooh" (and a half-rise) at the 8th hit of a rally and every 6th after it, and at a ball landing within
  0.35 m inside a line; applause after a rally of 8 or more, whoever won it (`tennis_ooh`, `tennis_clap`).
- **No music during play** (`TennisGame.MatchMusic` false): "Center Court" on the menu, the intro and the results; during
  play a crowd murmur bed, fuller while a serve is awaited, hushed while the ball is in play (`tennis_crowd`, an 8 s loop).
- **A punch** on power serves and smashes: the camera shakes (Wii slows time for its rocket serve; ours can't: the
  camera's lag is taken out on the match's clock).

Not taken (yet): Wii's quicker rally (its drives cross in 0.8-1.4 s; ours ~1.2-2.2 s at pace 1, for the camera's lag
and children), the racket arc (our swing windows in metres do that job for a camera), the hit-stop, the computer's skill
following the player's own rating (Tenis! has difficulties), the rocket serve's 47 m/s.
