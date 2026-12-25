# Wii Sports Resort's Swordplay, read from its code (2026-12-08)

The user's own disc (Wii Sports + Wii Sports Resort, USA, SP2E01) was studied to take more of Swordplay's Duel into
Shpata!, the way Tenis! (`docs/wii-tennis.md`) and Superboks! (`docs/wii-boxing.md`) were. This page is what was found,
in our own words and numbers, and what Shpata! took. Nothing of Nintendo's code, art or sound is in the repository; the
extracted and decompiled files stay in `D:\WiiStudy\resort`.

## How it was read

- **Where Resort is**: `US/sys/resort/WiiSports2P.dol` (7.3 MB, 6.6 MB of code). Unlike Wii Sports it has no REL modules:
  all of Resort is one program. Swordplay is the `SwfScene`: `Stage/SwfScene/Common.carc` (the avatar's clips, the sword,
  the protectors, the camera's animations, `Cpu/Sp2SwfCpuData.exbin`), `Match.carc` (the Duel's stadium and platform),
  `Makiwari.carc` (Speed Slice's objects, each with a file of how it splits), `Kumite.carc` (Showdown's island path, its
  balloons, `Cpu/Sp2SwfKumiteData.exbin`), the effects, the layouts; the sound names from `Sound/Static/Sp2Snd.brsar`.
  Extracted with DolphinTool as in the tennis study, the archives unpacked with `D:\WiiStudy\scripts\u8.py`.
- **Ghidra** 12.2 with the Gekko CPU, as before. Resort's small-data registers, read from the DOL's register set-up:
  **r2 = 0x80700640, r13 = 0x806FA6C0**. Its read-only sections are data5 (`.rodata`, 0x80656A40) and data8 (`.sdata2`,
  0x806F8640); data4 is an embedded compressed archive (`D:\WiiStudy\scripts\dol2elf_resort.py` marks them). The analysis
  takes 165 s. Swordplay's code is **0x805F0000-0x80655400** (1593 functions), found through its strings (`WS2_swf_*`,
  `Cpu/Sp2SwfCpuData.exbin`) and the functions that use them; decompiled to `D:\WiiStudy\resort\swf_v.c` (constants put
  in), `swf_vc.c` (the paired-single noise taken out). No symbols exist for Resort; the Japanese class names left in the
  data (CPU motion manager, CPU state controller, CPU parameters) named the computer's three parts.
- **The computer's data is a named database**: `Sp2SwfCpuData.exbin` holds 111 records of 55 four-byte fields and, after
  them, a schema with every field's name and offset (`m_defenseFreq`, `m_counterFreq`, `m_backSwingWait`, ...). Dumped with
  `D:\WiiStudy\scripts3\exbin_dump.py` (all of it in `D:\WiiStudy\resort\cpu_fields.txt`). Records 0-99 are the Duel's
  ranked duellists (0 the strongest), 100-110 Showdown's crowds of enemies.
- **Sound ids**: the brsar's sound table maps each id to its name (`scripts3\brsar_ids.py`): the code plays numbers, and
  0x268-0x2EB are Swordplay's effects, 0x0C-0x1A its music streams. That is how the hit, block, countdown and crowd code
  was found.
- Tools for one function or its callers: `scripts3\fn.py <file> <FUN_x>`, `callers.py`, `datidx.py` (the tuning values in
  `.sdata` and which functions use them), `gh.sh <script>` (a Ghidra post script on the analysed program).

Addresses below are in SP2E01's `WiiSports2P.dol`. Time is in frames of a 60 Hz game; angles in degrees.

## The computer (0x8060F000-0x80617000)

Three parts: a **brain** that decides (a small state machine), a **fighter** that acts (13 actions, each an entry and a
per-frame function, tables at 0x8068C348 / 0x8068C3E4), and a **motion manager** that moves the sword.

**Its record**, picked by the match (the rank the player's skill meets; Showdown's enemies have their own), is first
turned into choice tables (0x80616BB8): stand in a stance or behind a guard (by `postureShare` against `defenseShare`), the
stance's way (random, following the player's sword, or circling), nine stance directions, a steady or a circling sword
tip, the guard's way (random or following the player's sword), eight guard directions, the swing's type (straight, feint
or combo) and the combo's type (press on, or go back).

**Its brain**:
- While it waits, every frame, if the player is within reach and free, it attacks with a chance of **0.04 × swingFreq a
  frame**: swingFreq 0.4 (most of the ranks) is an attack about every second, 0.1 (the weakest) every four.
- An attack picks its type: a straight cut, a **feint**, or a **combo** of up to `comboMax` cuts with `comboWait` frames
  (±10 %) between them; a combo of the "press on" type turns its next cut 90 degrees.
- When the player swings at it: a guard with a chance of `defenseFreq`, turned toward the player's sword at `defenseSpeed`
  and held `defenseFrame` frames (40 for the strong, 60 for the weak).
- **After its guard stopped the player's cut: an attack straight back with a chance of `counterFreq`.**
- Between those it stands in a stance or a guard, picked again when the hold runs out.

**Its swing** (the motion manager): the sword is drawn back **30 + 90 × backSwingLength degrees** at **1 + 9 ×
backSwingSpeed degrees a frame**, held there **backSwingWait frames** (±10 %): that is the tell. Then it swings,
accelerating 7 degrees a frame each frame up to **15 + 35 × swingSpeed degrees a frame**, on through 180 degrees. A
**feint** turns the swing's direction by 90 degrees during the swing, at most 10 degrees a frame (it takes 9 frames).

**The hundred duellists**, the records' averages by the bands where they change (the tell: drawing back 75 degrees plus
the hold):

| ranks | guards | strikes back | attacks (swingFreq) | feints | combos | presses a blocked combo on | tell |
|---|---|---|---|---|---|---|---|
| 5-15 | 0.69 | 1.0 | 0.4 | 30 % | 34 % | 16 % | 19 frames (0.31 s) |
| 16-28 | 0.50 | 1.0 | 0.4 | 38 % | 15 % | 3 % | 19 (0.32 s) |
| 29-36 | 0.50 | 0.69 | 0.4 | 16 % | 28 % | 6 % | 23 (0.38 s) |
| 37-52 | 0.35 | 0.46 | 0.4 | 0 | 19 % | 0 | 27 (0.46 s) |
| 53-68 | 0.30 | 0.24 | 0.4 | 0 | 9 % | 0 | 29 (0.48 s) |
| 69-84 | 0.20 | 0.11 | 0.4 | 0 | 0 | 0 | 41 (0.69 s) |
| 85-99 | 0.12 | 0.10 | 0.29 | 0 | 0 | 0 | 92 (1.54 s) |

So Wii's ladder: every duellist attacks about as often; the strong are strong because they **guard**, **strike back out of
a block**, **feint** and **wind up quickly**. Its swing speed falls from 50 to 15 degrees a frame down the ranks; weak ones
throw combos of three with only 5 frames between (flailing), strong ones two cuts 10-15 frames apart. Some records are
personalities: all feints, all combos, a slow heavy hitter (records 0-4 are special ones with their own numbers). The
fields `offensiveAbility` (1.5 → 0.75) and `defensiveAbility` (1.2 → 1.0) scale the strong ones further. A field named a
stagger defence is a second guard chance used in one state of the player (falling with rank, 1.0 → 0); its trigger
wasn't named.

## Hits (0x80601F50-0x80603300, 0x805F4040)

- **A hit's class comes from the attacking sword's speed** (0x806020F8): too slow counts nothing, **under 8 is class 1,
  under 13 class 2, from 13 class 3**; one kind of hit is always class 3.
- **The push is the sword's own velocity × 0.15** (× 0.3 for one kind, by a flag) given to the target's body
  (0x805F4040): a harder swing pushes further. The ring-out is physical: the platform is a collision mesh over water.
- The target flinches by class (the avatar's clip table at 0x806EE330 and its groups at 0x805F7480): **class 1 a short
  flinch, class 2 the same and 15 frames of stun, class 3 a knock to the side (the 46-frame clip) and the 15 frames**. Each
  class its sound (`HIT_OFFENSE` small, medium, large); class 3 adds a short fanfare-like sting; the remote rumbles 5, 7
  or 9 frames.

## The guard and the recoil

- A cut into a guard **knocks the cutter's sword back** (0x805F45F0, the sword controller's states at 0x805FEAD0-
  0x805FEE1C): its clip "attack mistake" A (14 frames, to the side the cut came from), then its sword slides back, slowing
  by 0.0056 a frame, for at most 30 frames, then B, a stunned loop, then C, an 18-frame recovery. The bounce sounds in
  three sizes (`SWORD_BOUND` small, medium, large) and the blocker hears `GUARD_SUCCESS`. **That recoil is the blocker's
  moment**: the computer strikes into it at its `counterFreq`.

## Rounds, sound, the end

- **The last ten seconds tick** (0x80613A1C, played by the countdown layout once every 60 frames): a sound at ten, a
  tick from nine to four, an urgent one from three to one; then time up.
- A duel ends won, lost **or drawn** (a draw has its own fanfare and crowd sound); the match's end sequence drops a
  platform piece into the water with its own falling sound.
- **No melody during a duel**: two drum streams, and a crowd (three sizes of stand) with levels calm, normal, climax,
  accent, last hit, battle start, win and draw; a sea breeze, footsteps, sweat.
- The avatar's clips (`WS2_swf_ava.brres`): wait 40 frames, flinch 41, side-knock 46, the computer's cut 41, recoil A 14,
  B 40 (looped), C 18, guard 8, a dash forward 26, the fall 20 (looped), losing 180.

## Speed Slice and Showdown

- **Speed Slice** (`Makiwari`; its sounds are named `IAI`, its layouts `tameshi`): objects on a stand (fruit, a cake,
  bread, a TV, bamboo, a log, a candle, an egg, a pencil, a diamond, an acorn, a vase, a sliding door, ...), each with its
  own file of how it splits (`Makiwari.carc`'s `Proj/*.dat`); a judge with flags, a match point. Read from the code
  (2026-12-08, the Speed Slice session):
  - **The match is the first to ten** (0x8062D864: a point adds one to its side's count; at ten the game ends; at nine,
    once a match, the drum stream changes from `STM_SWF_IAI_DRUM_01` to `_02`: the match point). Each point its own sound
    for player 1 or 2, the judge's flag, the crowd's cheer (a bigger one for the last).
  - **The caution**: a layout `65031_swf_tameshi_caution` counts down from 180 frames (three seconds) on the left or the
    right side, ticking each second (`SE_SWF_IAI_JUDGE_TIMER_1_L/R`, then `_2` at zero): the side that cut wrongly waits.
    A thing a blade bounces off has its own bounce sounds (`CUTOBJ_*_BOUND_1ST`, `_BOUND`).
  - **The computer** (0x80610A88, 0x80610AE8, 0x8060FA98..0x8060FB84): it reacts to the arrow after
    `17 - 13 x clamp(makiwariResponse + band)` frames (17 for rank 99 down to ~8 for rank 0), and in Speed Slice its
    backswing's length and speed (otherwise its record's `m_backSwingLength`, `m_backSwingSpeed`) become `1 - s` and `s`
    with `s = clamp(makiwariSpeed + band)`: a shorter, quicker swing the stronger it is. **The band is a rubber band**:
    after every point, each computer gets `0.3 x clamp((the other's points - its own) / 5, -1, 1)`: up to 0.3 more of
    both when five behind, 0.3 less when five ahead. The values by rank (averaged over the bands of ranks): response 0.57
    (ranks 0-4), 0.44, 0.40, 0.30, 0.24, 0.17, 0.10, 0.03 (85-99); speed 0.40, 0.33, 0.31, 0.28, 0.24, 0.17, 0.10, 0.03.
- **Showdown** (`Kumite`): a path across the island in stages of light, waves of enemies from their own table (each's
  scale, head and leg size, colour, life; a boss), balloons, combos counted up to 5 and in tens, hearts, the enemies falling
  onto grass, sand, soil, stone or wood. Its enemies' records (100-110) hold their swords back 25-55 frames and never guard.

## What Shpata! took (2026-12-08; SwordLevel.cs, WiiSwordplay.cs, Duel.cs, Duel.Brain.cs, SwordGame.cs, FighterView.cs)

In our own style (chibis, our lettering and sounds), with the climb, the opponents and their lessons, the rewards,
`SwordLevel.StrengthOf`, the difficulties, versus and together as they were:

- **The block's recoil, both ways** (Wii's core: block, then strike back). An opponent's ordinary cut stopped by the
  hero's shield knocks its sword back: it is **staggered for `SwordLevel.Recoil`** (0.85 s for the gentlest .. 0.5 s for
  the strongest; a dodge's stagger stays longer: dodging is the harder answer) and a cut into it is a counter (×1.6). A
  strong one sometimes **presses its combo on** instead (Wii's rate by rank: only near the top). The hero's cut into the
  opponent's shield bounces back too: for 0.45 s a cut of the opponent's landing on the hero counts as a counter (×1.25),
  and the opponent strikes into that moment at its rank's counter rate. Two players: a blocked cut staggers its cutter.
- **Hit classes by the swing's speed** (Wii's three): **light under 4 torso lengths a second, hard from 6.5** (Wii's 8 :
  13 step). The push grows with the speed (Wii pushes by the sword's own speed): from `SlowPush` (0.95 on Easy, 0.85
  Medium, 0.8 Hard) of a plain cut's push for a lazy swing up to 1.25 for a hard one. The opponent flinches 0.25 / 0.35 /
  0.6 s by class (Wii's 15 frames more for the hardest), and shrugs off a light cut more often than a plain one (never a
  hard one). Each class its own spark, sound (a new hard-hit sting), hit-stop (0.035 / 0.05 / 0.11 s), shake and crowd.
- **The opponent's mind on Wii's curves**: Shpata!'s strength 0 .. 1 is Wii's rank 99 .. 25 (`WiiSwordplay.Rank`; Wii's
  strongest quarter answers in a sixth of a second, more than a camera and a child can). Its **guarding** (`DefendSkill`)
  and **striking back** (`CounterRate`, ×0.75 of Wii's) follow Wii's bands; the hardest opponents now strike back much
  more, the middle of the climb a little less.
- **Feints** (Wii's top third): from Hard's late duels (`FeintShare`, half of Wii's rate: at most ~16 % of the last
  opponent's cuts), the wind-up shows the cut the *other* shield stops (a slash's drawn-back sword for a chop) and turns
  into the real one at the commit, leaving at least 0.4 s to see it; the blade glides to its new pose, a quick whip sounds,
  and the first one in a duel says "Fintë!" with a tip. Never on Easy or Medium.
- **The countdown**: the round's last ten seconds tick (a deep double knock at ten, a woodblock to four, a bright double
  knock for the last three), with the clock's existing pulse. **The crowd**: a gasp as someone reaches the edge, a roar at
  the ring-out (Wii's "last hit").
- New sounds (`tools/music/sfx.py` `sword_wii`): `sword_tick`, `sword_tick_hi`, `sword_hit_big`, `sword_bounce`.

**Not taken**: Wii's tells (its strong duellists wind up in a third of a second; ours stay 0.6-1 s for the camera's lag),
its 1:1 sword angle (a camera reads a cut's direction from the hand's path, a shield's place from where the hand is),
the eight guard directions (our two shields), the stances that follow your sword, the draw (Shpata! keeps its sudden
death), music-free duels (the user's four duel songs stay), Wii's attack rate (ours spaces attacks wider for children),
Speed Slice and Showdown (modes of their own; proposed as follow-ups).

**Balance** (`DuelTests.Balance_ByDifficulty`, wins of 6 at the first / middle / last duel; the simulated players now
swing at their own speeds: a child 3-6 torso lengths a second, a good player 4-8, a perfect one 4.5-9): Easy everyone 6 6
6 (struggling was 6 6 5); Medium perfect, good, careful child 6 6 6, child 6 6 6 (was 6 6 4), struggling 6 6 0, masher 6 6
2; Hard perfect, good 6 6 6, careful child 6 6 3 (6 6 4), child 6 6 0, struggling 6 1 0, masher 6 6 0; a turtle and
standing still never win; duels 0.3-1.9 minutes. Per duel (six runs each) a good player meets up to 6 of the opponent's
recoils (more as the climb goes on) and lands a third to two fifths of its cuts hard (the simulated child, swinging under
6.5, none), a masher's sword bounces off shields 3-60 times, Hard's last opponent feints one or two times a duel.

## Showdown, read and built (2026-12-08; Showdown.cs, ShowdownLevel.cs, ShowdownProgress.cs, SwordGame.Showdown.cs)

**What the disc holds.** `Kumite/Cpu/Sp2SwfKumiteData.exbin` is a three-table database (its schema at the file's end; the
generic `exbin_dump.py` misreads it): **20 stages** (Wii's ten and their harder second walk), each a boss index and a count
of enemies (**35, 35, 35, 50, 50, 50, 70, 70, 50, 70, 35, 35, 20, 50, 50, 50, 70, 70, 70, 70**); **20 body types** (scale,
head, body, legs, a colour, a life: the plain ones 1, the big-bodied and the long-legged 2, the boss-coloured ones 3, scaled
up to 1.5); and per stage an **ordered list of enemies**, each a body type and a computer record. The records the grunts use
are 100-110 (and some stages put a ranked duellist, 37, 39 or 10, inside a boss's body). Those records: the commonest
(106-109) attack hardly ever (`swingFreq` 0.05-0.1: one cut in 8 s), draw their sword back at 1 degree a frame over 75
degrees and hold it 25 frames (**a 1.7 s tell**); 101-103 attack about once a second with a 0.8-1 s tell; 104-105 stand in
a guard stance, hardly attack, and **strike back every time** a cut bounces off it (`counterFreq` 1); 100 and 110 throw
combos of three. None guards against a cut on its way (`defenseFreq` 0). A stage is a crowd of fodder, a few that need a
plan, and a bigger one at the end. The parser: `D:\WiiStudy\scripts3\kumite_dump.py <the .exbin>` (every stage with its enemies).

**What Shpata! made of it** (the climb, duels, rewards, look and HUD untouched; the map's new first row "Loja" chooses the
duel, Speed Slice or Showdown):

- **The path is the climb's four places** (the lake, the cove, the castle, the clouds), a stage each, each opened by the one
  before at that difficulty; a stage is **five waves** (22, 24, 26, 28 enemies) and **the place's champion at its end**
  (Gjergji, Mjekërkuqi, the Queen, the Dragon Knight, 6-13 cuts by difficulty, with its power attack). Shorter than Wii's
  stages: a camera's cut takes longer than a remote's.
- **One enemy at a time in front of the hero**, a duel's gap away; the wave's others wait on the walkway behind it (four at
  most), leaping up out of the water (out of a cloud) at its far end; each knocked off tumbles back into it. Camera play
  can't aim a cut at one of several enemies round you, so Wii's crowd became a queue.
- **Kinds** from Wii's body table: **soldiers** (one cut; most hold their buckler down, more hold it up further along the
  path), **brutes** (big, two cuts, a hard cut counts two, their shield up about two thirds of the time), **long-legged**
  ones (two cuts, no shield, thrusts, and **sweeps at the legs from the cove on**: jump), **guards** (Wii's 104/105: behind
  a shield, slow to attack, **a cut into the shield bounces and they strike straight back**), **the boss**.
- **Their cuts are the duel's** (the same geometry, the shield's two places, Easy's any-shield, the defence window, the
  impact waiting for the camera's news) with **long tells**: 1.45 s at the gentlest down to 0.85 s, power attacks 1.65-1.15
  s, a glint at the end of each. **A cut in a soldier's wind-up stops it** (Wii's grunts); brutes, guards and the boss often
  **shrug it off** and their blade still comes ("S'u ndal: mbrohu!"). Some **step up already swinging** (15 % at the gentlest,
  55 % at the strongest): defend first.
- **Wii's recoil, both ways**: their cut into the hero's shield knocks their sword back (open: a cut counts double); the
  hero's cut into a shield knocks the hero's back, and **no cut counts until it's back** (0.5-0.65 s: Wii's stunned loop),
  which is when a guard strikes. A dodge leaves them open the same way.
- **Hearts** (6 / 5 / 3), **combos** counted on every cut that lands, called at 5, 10, 20, 30 (a hit resets it), **balloons**
  between waves (3 / 2 / 1; any cut pops one: a heart back), **the super** (knocked-out enemies, blocks and dodges fill it;
  both arms up knocks everyone on the walkway into the water, three cuts on the champion). Stars: cleared, at most 2 / 1 / 1
  hearts lost, a combo of 10 (Hard 15).

**Balance** (`ShowdownTests.Balance_ByDifficulty`, the duel's simulated players and their camera lag; stages cleared of 6
at the lake / the clouds, about a minute each): Easy everyone 6 / 6 (standing still 0); Medium perfect, good, careful child,
child 6 / 6, struggling 6 / 5, masher 6 / 5; Hard perfect, good, careful child 6 / 6, child 5 / 4, struggling 4 / 1, masher
4 / 1; standing still never. Showdown is meant as the climb's lighter, power-fantasy side (Wii's is): the duel stays the
place to learn.

## Speed Slice, built (2026-12-08; SpeedSlice.cs, SliceProgress.cs, SliceView.cs, MeshSlicer.cs, SwordGame.Slice.cs, SwordGame.SliceHud.cs)

Chosen on the map's "Loja" row (PRERJA), in our own style: our twelve things (art/sword/slice.py: a watermelon, a melon,
an orange, an apple, a pumpkin, a pineapple, a cake, a round loaf, a cheese wheel, a log, a candle, an egg) on a wooden
stand in the middle of the duel's platform, the two knights either side of it; each thing cut open at runtime along the
winner's cut (`MeshSlicer`: the cut face in the thing's inside colours, the rind round the flesh, the white round the yolk),
its halves tumbling onto the planks or off the edge into the water. Taken from Wii:

- **The first to ten**, a match point at nine (a snare roll into a timpani, the crowd's gasp).
- **The caution**: a cut the wrong way, or before the arrow, bounces off (the thing shakes, the knight reels) and its
  cutter can't cut for **2 s on Easy, 2.4 on Medium, 2.8 on Hard** (Wii's 3), a medallion over its head counting down.
- **The computer on Wii's curves** (`WiiSpeedSlice`, `SliceLevel`): the ladder's strength 0..1 is Wii's rank 99..0
  (Speed Slice uses the whole table); its reaction `1.3 - 1.6 x clamp(response + band)` s and its swing `0.99 - 1.6 x
  clamp(speed + band)` s (Wii's frames scaled up to a person seen through a camera), never under 0.3 s to react nor 0.2 to
  swing; **Wii's rubber band** as read. From the arrow to its cut: Easy's first rival 2.19 s, Easy's last 1.67, Medium's
  last 1.20, Hard's last 0.74 (a sharp adult's). It cuts the wrong way now and then itself (12 % for the gentlest, 3 % the
  strongest) and is stunned like a player.

For a camera:
- **The ways**: across both ways and down on Easy (within 50 degrees), and the two diagonals down on Medium and Hard
  (within 40 / 35 degrees); never up (a quick move up is the sword being raised). `DuelMoves` reads the cut's direction
  from the sword hand's fastest moment; on simulated arms with loose arcs and the box's glitches
  (`DuelMovesTests.SpeedSlicesWays_AreReadWithinTheirTolerance`) every way, the diagonals too, landed within 28 degrees at
  worst (means 3-9 degrees).
- **Judged at the moment the camera saw the cut** (its capture time in the match's time): a point waits until the other
  player's camera has told everything up to it; the computer's waits up to 0.35 s for the player's camera, so a player
  who cut first wins though seen later.
- **A wind-up isn't a mistake**: a cut the wrong way followed within 0.45 s by one at least 1.2x quicker back the arrow's
  way was the sword drawn back for it. A masher's equally quick swings both ways are mistakes.
- **The ladder** (`SliceProgress`, saved apart under "sword.slice"): the climb's twelve knights one after another per
  difficulty; beating one opens the next; the quickest cut kept. Two players side by side: the screen split, either the
  place chosen.

**Not taken**: Wii's eight ways (no cutting upward: a raise), its judge with flags (our score is on a board between the
crests, a seed a point under each name), its objects (ours), its drum-only music (the place's duel song plays).

**Balance** (`SpeedSliceTests.Balance_ByDifficulty`, `SliceSim`: simulated players who see the arrow a TV's lag late,
react, sometimes draw the sword back first, mix the way up or guess, their cuts reported 0.12-0.18 s late; wins of 6
against rivals 1 / 6 / 12): Easy perfect, good, careful child, child, struggling 6 6 6, masher 0 2 1, standing still 0;
Medium perfect, good, careful child 6 6 6, child 6 6 4, struggling 6 3 1, masher 1 0 0; Hard perfect, good 6 6 6, careful
child 6 6 1, child 6 5 0, struggling 1 0 0, masher 0 0 0; a match 0.6-1.4 minutes. Versus: a good player beats a child 8/8,
another good player about half the time.

**On the box** (2026-12-12): the game playing itself under the product's caps, every stage 30.0 fps (0-0.1 % of frames
late) heading for 77.8-78.6 °C against the duel's 77.7 °C at the same place; 9.5 minutes under the app's own heat policy
30.0 fps with the clocks never trimmed. The enemies waiting behind are drawn in low detail; the one in front and the
champion in full.

**On the box** (2026-12-12, the app's own heat policy): Hard's last rival by autoplay 30.0 fps for 5 minutes (0-0.7 % of
frames late), the split screen 29.4-30.0 fps; the scripted slicer over Wi-Fi had every cut read as its way.

## Running the duel in Dolphin (2026-12-16)

The user, done with Shpata! ("i hate it"): a fresh sword game, bare bones, on Wii's own mechanics, physics and fun, studied
first. Swordplay's Duel was run in Dolphin from the user's disc and its code read again from a clean decompile. Nothing of
Shpata!'s is used.

**How**: Resort booted from the bundle disc in Dolphin (`D:\Tools\dolphin\Dolphin-x64`; the emulated Remote with
MotionPlus, the Nunchuk off: `User/Config/WiimoteNew.ini`, the boxing one kept as `WiimoteNew.boxing.ini`; sound off), a
fresh save, Guest A against Ryan (rank 99, the guest's first opponent), Dolphin's saved state 2 = round 1 under way. The
clean decompile: `D:\WiiStudy\resort\swfc_v.c` (GQR0 = 0, `D:\WiiStudy\scripts\DumpCleanR.java`; data-section values noted
in place by `D:\WiiStudy\scripts5\subst_all.py`; one function: `scripts5\f.sh <address>`). The game's own Japanese class
names are in the program (`scripts5\sjis.py`): "control by gyro", "control by CPU", "player sword", "swing motion",
"player movement", "match rules", "CPU parameters". Tools in `D:\WiiStudy\scripts5`: `rig_swf.py` puts a 39-instruction
wrapper at 0x80002000 in front of the gyro control's update (its vtable entry 0x806eeca4 -> 0x8060f634) that overwrites the
player's B button and remote orientation from a mailbox (0x80002200) every frame, so a script points and swings the sword
exactly; `swf.py` (addresses in this state, `cpu_set` writes the computer's record live: it's at 0x929e6d24), `rec.py`
(both duellists once a frame), `guardtest.py`, `countertest.py`; captures in `D:\WiiStudy\dolphin` (`r*.png`).

Units: Wii's decimetres (1 dm = 0.1 m), 60 frames a second.

- **The arena**: a round platform (a 16-sided disc, `swf_platform.png`) of radius ~5 m over water. The duellists start at
  (0, ±2.28 m), 4.56 m apart. A duellist pushed to 4.96 m from the middle stayed on; the next hit from 4.64 m sent them in.
  "Watch out!" shows near the edge.
- **The sword** ("player sword", 0x806037f0): a capsule from 2 dm behind the hand to 10 dm past it (the blade 1 m, 3 cm
  thick; 8 cm when it's tested against a guarding sword), along the remote's pointing direction, which the gyro gives 1:1
  (relative to the way the duellist faces). The game reads the blade's turn each frame (the angle between last frame's
  axis and this one's, degrees a frame, smoothed half and half: the base control 0x805fc2a4) and its turning axis (the cross
  product of the two, smoothed 0.4).
- **An attack is a hard swing**: the remote's accelerometer over ~3 g (the gyro tracker 0x805f15ac; 5 g starts recording the
  swing's shape) **carries the duellist forward**: measured, 19 dm -> 6 dm in 8 frames, then it slides back to ~19 dm over
  ~45 frames. The orientation alone (scripted, no jolt) swings the blade where it stands and dashes nowhere. The computer's
  attack is the same: a backswing (its tell), then a dash from ~21 dm to ~6.5 dm in ~11 frames while it swings.
- **Distance**: the duellists hover ~19-21 dm apart, out of reach (a 1 m blade from a hand ~3-5 dm in front of the body).
  The computer circles at that range, alternating a stance and a guard; the player's duellist only moves when pushed, when
  it lunges, and when it walks back in after a push (~0.2 dm a frame).
- **A hit** (0x806022c8, one per swing per target): the blade capsule meets the other's body. Its class is the blade's
  turning speed: **under 8 degrees a frame light, under 13 medium, 13 and over heavy** (the minimum is 0: any touch counts).
  It **pushes the target along the blade's motion by 0.15 × that speed** (dm a frame at first): a medium hit (12.7) threw the
  player 2.05 dm in its first frame and ~7 dm in all over ~30 frames (the hit duellist sinks 1.4 dm and comes back up). A
  **stab** (the tip within 1.3 dm of the contact, moving within 45 degrees of the blade's own line) is always heavy and pushes
  twice as hard; only allowed where the mode flag says (not seen in a duel).
- **The guard** (B held; the game's card: "Hold down B to get in a defensive stance"): the sword stays where it's held; a cut
  that meets it (or the body behind it) is **stopped if the guard blade lies across the cut: within 50 degrees of the cut's
  turning axis, in the defender's view** (0x806022c8; the 50 shrinks to 0 as a guard's "weakness" +0xE8 goes from 0.3 to 1:
  not seen to change in a duel). So a cut gets past a guard only by going along it. A stab into a guard is always stopped.
  Measured against Ryan's horizontal slash: the blade held vertical or 45 degrees off it blocked (pushed 0.6-1.2 dm), held
  flat or 45 degrees from flat was hit (pushed ~7.5 dm). A guarding duellist doesn't attack.
- **Blocked**: the cutter's sword is knocked back (its "attack mistake" clips: 14 frames, a slide of up to 30, a stunned
  loop, an 18-frame recovery), the guard's sword jolts. **That's the blocker's moment**: a scripted cut 15 frames after
  blocking Ryan's slash landed on him.
- **Rounds** (the "match rules", 0x80609978): **45 seconds** (20 in another setting: the final), the last ten ticking; a round
  is won by a ring-out, at time-out it's a draw; **best two of three**, a final round when tied (its layouts have a fourth
  slot). Each round starts with "Point the Wii Remote at the screen and press A" (recentring the sword).
- **The view**: behind the player's see-through duellist, slightly above; the opponent in front, its sword clearly visible.
- **No slow motion** at a ring-out (the time scale stayed 1; a replay camera exists).
- **The game's own instructions**: hold the remote in both hands with + facing you (like a sword); "The bigger your swing,
  the more powerful your attack will be"; "Hold down B to get in a defensive stance".

## Dueli!: a fresh game from these mechanics (2026-12-16)

`Assets/Games/Blade` (namespace `MoveIt.Games.Blade`), its own home tile, nothing of Shpata!'s. The camera has no remote,
so Wii's inputs become a body's:

| Wii | Dueli! |
|---|---|
| the remote's orientation = the blade | the sword hand's place around the shoulders and the way it moves |
| a hard swing (over ~3 g) = an attack that carries you in | a hand moving fast (torso lengths a second) and far enough = a cut that carries you in |
| the cut's turning speed (8 / 13 degrees a frame) = its class and push | the hand's speed |
| B held = the guard, the blade where it's held | **both hands up and apart, held still = the guard: the line between them is the blade** (a sword held at both ends) |
| a cut stopped if the guard lies across it (within 50 degrees of its turning axis) | the same test in the picture's plane: a cut whose way crosses the guard's line by more than 40 degrees is stopped |

The rest is Wii's: the round platform, the push and the ring-out, the lunge and the return, hit classes, the recoil after a
block and the counter into it, the computer's brain from its record (ranks 99 .. 16), 45-second rounds, best of three. Ours,
marked so in the code: the reach test (a cut must cross the target's body in the picture), the camera's lag in the tells,
the speeds in torso lengths, the stun lengths. The CLAUDE.md bullet has the rest.

**What Dueli!'s core does, and what's ours** (`BladeRules` marks each number): Wii's arena, lunge (1.4 m in 0.13 s), hover gap
(1.95 m), hit classes, push by speed, guard rule, recoil and the counter into it, rounds and the computer's records are as
above. Ours: the reader (a guard = both hands up and apart, still, the line between the wrists its blade; a cut = a hand fast
and far, its way the hand's), the tells + 0.18 s for the camera's lag, a hit on an open duellist pushing 1.5x, a minimum push
of 0.3 m, how the duellists walk after a lunge and a push (the attacker back to the hover gap, the pushed one in by half its
push: Wii's measured 0.4 of 0.76 m), the computer attacking only while the other is free and taking a 0.5 s breather, dropping
its wind-up to guard, not circling toward the water. Simulated people (`BladeCpuTests`; wins of 6 against the six ranks
99 .. 22): perfect and good 6 everywhere, careful child 6 6 6 6 2 2, child 5 6 3 4 2 0, nonstop swinging 6 6 6 6 5 3, only
guarding or standing still never. Learned on the way (each in the code where it bit): the longer tells a camera needs leave a
computer that attacks at Wii's rate open most of the time; a lunging duellist that walks back only halfway, or a defender that
backs away from a recoiling attacker, hands the fight's ground to whoever swings most; a hit taken mid-lunge must not be
walked back in.

## What Wii's computer does with the player's sword, and Dueli!'s hands reworked (2026-12-17)

The user after playing Dueli! and Wii's Duel side by side: "the sword more responsive to the movement of the hand; a way to
tell blocking from attacking by the hands (maybe two hands for one, one hand for the other); read the Wii game again and see
what you missed that made it fun". Read and run again (`D:\WiiStudy\scripts6`: `follow.py`, `turnrate.py`, `noguard.py`;
Dolphin's saved state 2; the computer's choice tables, built once a match from its record at 0x80616BB8, written live at
0x80EF5834 in that state).

- **The computer watches the player's sword.** Between attacks it stands in a stance or a guard (its record's shares); then:
  - **a guard that follows** (action 9, 0x8060FDDC; chosen with `defenseFollowShare` against `defenseRandomShare`, and
    *always* when it guards against a swing: 0x80615C94) reads the player's sword every frame and turns its guard **square to
    the line the player's blade is held in** (measured: within ~20 degrees of square in 6-9 frames after the player's blade
    jumped 90 degrees; `defenseSpeed` 0.2-1.0 made no measurable difference while it waited). Since a cut goes along the line
    the sword was drawn back in, the cut the player's sword is showing is the one it stops; the player has to change line
    quicker than the guard turns, or strike when it isn't guarding. Records: the weakest never follow, rank 47 a quarter of
    its guards, ranks 33 and 22 0.4-0.5;
  - **a stance that follows** (action 6, `postureFollowShare`) leans its sword the way the player's leans, each in its own
    view (the player's blade out to the right: its own right);
  - **out of a stagger** (a state in which its own sword can't hit: `FUN_805F4C24`; the hit class is 0 for an attacker in it)
    the idle choice is a guard with `staggerDefenseFreq` (1.0 at the top, 0.3 at rank 82, 0 for the weakest), turning at half
    speed: the strong ones don't stay open to a counter for long.
- **A sword held without B stops nothing**: Ryan's slash hit a player holding the blade upright, level or diagonal without B
  (pushed 6.6-7.8 dm every time); with B, upright blocked it. Only the guard blocks.
- **What made it fun** (the user's question), as far as the code and the runs show: the sword is the remote at every moment
  (your blade where your hand is, so a guard is turned across a coming cut by the wrist, at once); the computer answers your
  sword (its guard across the line you hold yours in, its stance leaning with yours: the fencing game of changing your line
  quicker than it turns); a block knocks the cutter's sword back for the counter, the strong ones get their guard back up out
  of it; every hit pushes, harder ones further, toward the water.

**Dueli! now** (`BladeReader`, `BladeCpu`, `BladeView`; tests in `BladeReaderTests`, `BladeCpuTests`, `BladeDuelTests`):

| | before (2026-12-16) | now |
|---|---|---|
| the drawn sword | posed by the rules from the stance (a canned sweep for a cut) | **the hand, every frame**: the hilt at the sword hand, the blade along the arm from its shoulder in 3D (an arm that looks short points at the other), on the camera's clock as Boks!'s gloves (`PoseAt`); knocked back for 0.35 s when blocked; both fists drawn |
| the guard | both hands up and apart, **held still** 0.08 s | **both hands up and apart** (one at least at the chest), the line between them the blade, turned with the hands at once: nothing held still |
| a cut | a hand fast (3 torso lengths a second) and far (0.5) | **one hand, or both together on the hilt**, fast (2.6) and far (0.32): the lunge starts sooner; out of a guard, one hand breaking away while the other stays is a cut |
| the computer | guards at random lines between attacks | **watches the sword**: Wii's follow shares, square to the line the person holds their sword in, turning 480 degrees a second after its reaction; its stance leans with the person's; Wii's stagger defence (its guard up again from 0.85 s into a recoil, ours: when) |

Balance (simulated people who now wind up before each cut, the arm going to where the cut starts, which a following guard
reads; wins of 12 against Ari, Bora, Kreshnik, Dafina, Gjergj, Teuta): perfect 12 everywhere; good 12 12 12 12 10 3; careful
child 12 11 5 9 0 0; child 12 7 7 6 1 0; masher 12 12 12 12 8 1; only guarding or standing still 0. Harder at the top than
before (good 6/6 against Teuta then), as Wii's strong ones are: they guard the cut your sword is showing. Tests: Unity
EditMode `MoveIt.Games.Blade.Tests` 34/34, PlayMode `BladeGameTests` 2/2 (the scripted player: every guard read, 14 cuts).
On the box (2026-12-17 ~12:15, `builds/android/Tundu.apk`; the one before is
`builds/android/Tundu-2026-12-17-before-dueli-hands.apk`): playing itself 52.6-60.0 fps (settling at 60), the scripted
player over Wi-Fi through the hand path 45.8-56.8 fps with the details overlay on (main thread 11-19 ms), its guards and
cuts read in their ways, no errors, 60 °C. Some of its wind-ups read as light cuts (speeds 6-9 in Wii's measure: the lower
thresholds' price), to be tuned on a recording of the user.

## The whole of Swordplay, watched in Dolphin (2026-12-22)

For Dueli!'s full game: every screen of Resort's Swordplay photographed and its sounds recorded (Dolphin; the pictures and
recordings stay in `D:\WiiStudy`, nothing of Nintendo's is in the repo). Metres and degrees are Wii's own, read from its camera.

**How it looks.** Midday sun on water: a white platform with a blue middle and a coral rim on white truss legs, an arc of stands,
an island behind. Few, clear colours; long slanted shadows; people of plain parts lit by a picture of a ball (as in Boxing). Your
own body is see-through, its sword and forearm solid. One sword is blue, the other red. On the screen: two strips with a face and a
name, a pill a round between them, nothing else.

| Shot | Eye | What it does |
|---|---|---|
| The duel | 1.58 m behind you, 1.38 m up, 10 degrees down, field of view 50 | stays behind you, looks at the other |
| A round's start | from the side, (-8.1 -> -6.7, 2.8 -> 2.35, 0), 50 | both walk in from 4.1 to 2.3 m; "Round N" on a dark striped band; dissolves behind you ("Ready", "Fight!") |
| You fall | 0.8 s after the hit, fixed at (3.7, -8.0, -17.6), 27 -> 50 | follows the faller 16 m down to a tall white splash with rings |
| They fall | the duel's | walks up to the edge and looks over it |
| The replay | far to the side, (-2.1, 2.0, -13.7), a long lens 16 -> 40 | the last hit again, slower, a strip across the picture |
| The end | low in front of the winner, the sky behind | the result on a pale band, then "Play Again / Quit" |

**Effects.** A swing leaves a clear fan. Your hit: a cyan star and a ring. A hit on you: a pink burst, thin orange lines from the
edges, your body solid for a moment. A block: pale yellow sparks in arcs. Near the water: "Watch out!" and a yellow mark.

**Speed Slice.** A square in town, both side by side seen from behind, each with their own copy of the thing. The judge throws it,
it lands, an arrow appears over each; the first right cut has the point (a green check, that side's flag up). Ten beads a side.
About four seconds a point.

**Showdown.** A card with the stage's name, then a path with groups of about five in an arc. Three hearts at the bottom left, a
percentage at the bottom right, somebody bigger at the end.

**How it sounds** (peaks against the loudest). A medium hit -7..-9 dB, a heavy one -3..-4, 20 dB down after 450 ms: a third of it
under 300 Hz, a third at 800-2500 Hz, 5-15 % at 2.5-6 kHz. A hit on you -6 dB, brighter (~30 % at 2.5-6 kHz). A block -10..-12
dB, ringing for a quarter of a second. A swish -18..-21 dB. The crowd a bed at -25..-35 dB that swells. No tune in a duel: two
streams of drums, one calm and one hot, of the same length, faded into one another.

**The computer's hardest record**: the database goes on past rank 22 (Teuta's) to rank 0; Dueli!'s seventh opponent is rank 8's
with rank 0's share of feints.

## Dueli!, the full game (2026-12-22)

What Dueli! took from all of the above, and what is its own. Games over the same rules and the same camera reading
(`Assets/Games/Blade/Scripts`; the look as code in `art/blade` and `tools/blade`, the sounds in `tools/music/blade_sfx.py`):

- **Dueli** (`BladeDuelMode`): Wii's shots above, the last round on a smaller floor (5 -> 3.4 m: the outer ring breaks off
  in pieces), seven opponents, or two people with the screen split.
- **Prerja** (`BladeSlice`, `BladeCutMode`): first to ten, Wii's three-second wait after a wrong cut and its band that hurries whoever
  is behind. Ours: 42 degrees either side of the arrow counts; a hand going back the other way first is a draw-back, not a wrong
  cut, if the right one follows within half a second; things are really cut, along the line of the swing (`BladeSlicer`).
- **Kalaja** (taken out again on 2026-12-23: the user keeps the first two games; its code is in `D:\Backups\dueli-carved-look-2026-12-23`): six stages from the meadow to the castle. Wii's crowd round you became at most three in
  front at a time: a camera can say which way a cut went, not at whom of a crowd. A cut across goes through all three, a
  downward one meets the middle; a guard across stops it there.

## The sword follows the hand, and a plain look (2026-12-23)

The user after playing it: "the sword isn't responsive enough, the model or the game needs improvement to track the hand swings ... keep the
first 2 games only ... i didnt mean for the style to be albanian, just need cute normal production ready models ... keep it simple and less ai
looking. less is more ... do mii style characters for now".

**Why swings were missed.** Replayed on the user's own fast arms recorded on the box (seven Boks! bouts, the prompted punches and the routine of
punches and waves: 31 minutes of poses, the strikes labelled from the path smoothed both ways in time; nobody has recorded them duelling yet), the old reader (`BladeReader`) caught **70 of
207 strikes**. It wasn't the pose model: the rules asked for too much (0.32 torso lengths of way at 2.6 a second measured from a rest, a full
second before the arm might come back, nothing upward unless very hard, and a doubtful sample threw the swing away). Now:

- **185 of 207** are read, and 81 of the 92 upward ones, at the swing's fastest moment (the middle one 0 ms from it, eight in ten between 67 ms
  before it and 43 ms after). The price: 23 of 112 draw-backs and 73 of 272 arms coming home count as cuts too, mostly light
  ones. Both hands going up into a guard or down out of it are none (`NeedAlike`).
- **To and fro is a cut each way.** What tells a draw-back is that it's slower than what follows, not that it goes the other way.
- **A second quick cut waits its turn** (`Duellist.Waiting`, at most `CutWaits` 0.45 s) instead of being lost while the first is under way.
- **A person's lunge takes 0.08 s** (`PersonLungeSeconds`; Wii's 0.13 stays the computer's): the camera has already taken its share.
- **The drawn sword whips along the cut the moment it's read** (`BladeActor.Whip`: 0.10 s there, 0.06 held, 0.17 back to the hand), so a swing the
  camera saw in three pictures looks like a swing.
- **Prerja**: a cut the arrow's way counts at once; one any other way is judged once the swing is through (its first part often points
  elsewhere), and the wait after a wrong one is 1.5 s for a person (3 for the computer).
- A guard may stand nearly upright (the lower hand down by the belly).

Simulated people win as before (duels of 6 against the seven: good 6 6 6 6 5 2 2, child 6 4 3 6 0 0 0; cuttings of 24: good 24 24 24 24 22 18 15,
child 24 24 14 5 0 0 0); standing still never. The strikes are counted by `tools/motion/blade_bench/score.sh <recordings>`.

**The look.** The carved animals in costume are gone (`D:\Backups\dueli-carved-look-2026-12-23`); so are helmets, pads, stands, crowds, a village and
the drum. What's left:

- **People** (`art/blade/people.blend`, made once by `people.py`, then the user's to change by hand: `art/blade/README.md`): one simple body for
  all ten, different hair, skin and shirt; plain clothes; one skeleton with ordinary names. Unity reads the file's own material colours
  (`BladeArtImport`). Names: Ari, Bora, Niko, Lea, Tomi, Dea, Maks.
- **Two places**: a white round platform with a blue middle and a red ring on one foot in a calm sea, five low islands, a sail
  (`arena.py`); a round of pale stone on a lawn with a hedge, round trees and hills (`park.py`).
- **The screen**: flat colours, one round edge a word, no shine; two names, three dots, a word now and then; the menu's two pictures are taken in
  the game (`BladePicturesTests.Cards`, then `tools/blade/hud.py`).
- **You, see-through**: pale glass, clear in the middle and seen at its edge; hands and sword solid.
- **Sounds**: steps on a firm floor, a real splash, the sea underneath; soft drums, sticks and a shaker, bongos and claps when it gets close.

## A field of cherry trees, and nobody falls (2026-12-25)

The user: "fully polish the new sword game. i dont like that at the moment it is in a platform like in the wii game. find another environment (not round like and where you
fall off) i dont want the game to look like ai at all". Shown three finished pictures (a ship's deck, a wooden hall, a cherry garden) they chose the garden, then: "make it an
open field cherry field, something (only in concept) you would find in tsushima". So the mood only: wind, long grass, petals, two people under two trees; no place, figure or design of that game.

**What replaces the edge.** Two old cherry trees stand 10.7 m apart, each duellist starts before their own (`BladeRules.TreeAt` 5.35, `StartOffset` 2.28). A hit pushes the other back as before
(Wii's measured push); at `BackAt` 4.6 m their back is against the tree and they're **cornered** (the last `Corner` 0.95 m). **The next clean hit there knocks the sword out of their hand**: it turns over in the
air and sticks in the ground, they sit down against the trunk, the tree sheds its petals, and the round is lost (`Stance.Disarmed`; `DuelEventKind.Cornered`, `Against`, `Disarmed`). A guard still
holds at the tree, and whoever blocks there can fight their way out again. The sides are soft: nobody leaves the way (`Side` 0.85). 45 seconds a round, two rounds win; when the time is up whoever
has gained more ground has it, and if that is nearly even (`Ground` 0.35 m) the next hit decides (`LastHit`). Gone: the platform, the fall, the splash, the smaller floor of the last round, draws.

Simulated people, duels of 6 against Ari .. Maks: perfect 6 everywhere; good 6 6 6 6 6 4 3; careful child 6 6 5 6 0 0 0; child 6 6 4 5 4 0 0; nonstop swinging 6 6 6 6 6 0 1; only guarding, standing still 0.

**The look** (`art/blade/field.py`): the way is trodden grass, the field long grass in two greens with silver plumes and a few red flowers, more cherry trees, soft hills, a pale mountain. Every
corner carries its light (three painted tones and rays to the sun), the wind moves the corners (`Tundu/BladePlace`); a duellist stepping hard stirs the grass and the crown over them. A morning, an afternoon and an evening, a round each.
You are solid now, not glass: the camera stands over your left shoulder (`BladeShots.Behind`), further out when the two are close, round your side when you're driven back to your tree.
Hits are one white stroke and petals thrown the way of the cut. On the screen: the two faces on the line between two little trees, a flower for a round won, cream letters cut by one stroke.
Prerja is in the same field, on two stumps. The menu's tune is "Fusha me Lule"; the wind instead of the sea.
