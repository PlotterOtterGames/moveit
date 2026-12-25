# Wii Sports' boxing, read from its code (2026-12-07)

The user's own disc (Wii Sports + Wii Sports Resort, USA, SP2E01) was studied to take more of Wii Boxing into Superboks!,
the way Tenis! was studied the day before (`docs/wii-tennis.md`: the tools and the method are the same). This page is
what was found, in our own words and numbers, and what Superboks! took. Nothing of Nintendo's code, art or sound is in
the repository; the extracted and decompiled files stay outside it (`D:\WiiStudy`).

## How it was read

- Boxing's archives: `DolphinTool extract -s US/sys/sports/Common/RPBoxScene` (also `Stage/RPBoxScene`,
  `US/RPBoxScene`), unpacked with `D:\WiiStudy\scripts\u8.py` into `D:\WiiStudy\box_common`, `box_stage`, `box_local`:
  the avatar's and the punches' clips, the gloves, the ring and the gym, the sandbag, the thrown balls; no parameter
  files (every number is in the code or its data).
- Where the code is: the decompilation's split (github.com/doldecomp/ogws) puts boxing right after golf and before
  bowling; in this disc's build that is **0x802FC0B4-0x8034A000** (eight static constructors, numbers 116-123 of the table
  at 0x8038B380, from 0x803162E4 to 0x8034858C), found by its strings (`box_ring`, `box_glove_L`, `Box_hit01_blue`,
  `rp_Box_sound.brsar`) and confirmed by the code that uses them. Decompiled with Ghidra 12.2 and the Gekko CPU as for
  tennis: `D:\WiiStudy\out\box.c` (751 functions), constants put in by `subst.py` (`box_v.c`), the paired-single noise
  taken out by `D:\WiiStudy\scripts2\clean.py`, one function at a time with `scripts2/fn.sh <address>`.
- The sound list (`rp_Box_sound.h` in ogws) led in: the punch and hit sounds are played from tables indexed by the
  punch's kind and the hit's class (0x803C9DF0, 0x803C9E40), and the one function that picks them (0x8031E43C, the
  replay recorder) names the fighter's fields that hold them.

Addresses below are in SP2E01's `SportsPackUP.dol`. Units: frames of a 60 Hz game; the gloves' physics runs **8
sub-steps a frame** (0x8032D0CC: 480 a second), times a global time scale that the slow motion changes.

## What a fight is made of

- **Two fighters** (0x68C-byte objects, constructor 0x8030CC24, vtable 0x80403658), each with a **punch** object inside
  it (at +0x2D0, functions 0x80334xxx-0x80335xxx): a state machine 1 ready, 2 out, 3 on the target, 4 back.
- **A per-player input record** (6 values a player: three floats of where the controllers are held, flags, a strength):
  the fighter reads it every frame. A flag starts a punch; others choose its kind. The body (leans, the guard) follows the
  held position, smoothed.
- **The gloves are physical**: they fly along curves per punch kind and collide with the other fighter's gloves, head and
  body (0x803081A8). What they hit decides everything: the other glove = **a block**, the head = **a clean hit**, the
  body = **a body blow**.

## Punches (the table at 0x803CA740, 14 values a kind)

| kind | sound | damage scale | notes |
|---|---|---|---|
| 0 | jab | 5 | a straight thrown from the stance becomes a jab for one side, at half scale, always a small hit |
| 1 | straight | 10 | the default punch |
| 2 | jab | 6 | a punch thrown while leaning away (the body leaned past a threshold) |
| 3 | uppercut | 15 | |
| 4 | hook | 15 | |
| 5 | jab | 0 | never hurts (a punch that can't land) |

- **Damage** (0x803349DC) = the kind's scale × the punch's **strength** (from the swing, at least 0.1) × **how square it
  landed** (0.1 for a glancing touch up to 1 for straight into the surface: the glove's direction against the surface it
  hits, mapped from -1 .. -0.1) + a bonus (0, a counter's below).
- **Hit classes**: damage ≤ 3 = small, > 7 = big, between = medium, a counter's flag = **counter**. Each its own hit sound
  and spark; the crowd reacts to the class.
- **The glove stays on the target** 1.5 frames per point of damage (0x10E, divided by the kind's own factor: a jab's
  touch 5× shorter, an uppercut's twice as long): a full straight 15 frames, a full hook 22. That pause is the hit's weight.
- **A counter**: a punch thrown as the other fighter's punch starts gets the counter flag and a bonus of **the other
  fighter's own punch damage** (its strength × its kind's scale) added to its own (0x8030B614, state 2). A punch landing in
  the slow window after a missed punch gets the same.
- **Hitting a glove that is punching** (the other fighter mid-punch): a parry, knocked back twice as hard as a block
  (sound list: `parrying_wait`, `parrying_ok`).

## The damage gauge (0x8033CBE8 .. 0x8033CFEC, 13 values)

- **Health** 0..1. A head hit takes `damage × 0.02` (× 0.8 for one side of a match against the computer: a handicap
  flag), **a body blow half that** (0x80311170): a full straight 0.2, a full hook or uppercut 0.3, a jab 0.1. A block takes
  nothing (only a knock-back).
- **A punch can only knock down if it's big enough**: one that would empty the gauge but takes less than 0.06 leaves the
  fighter at 0.001.
- **Stagger** (the "how rocked" value): every hit adds `min(0.3, 3 × the full damage)` (body blows count fully here),
  capped at 1. It drains only once the fighter is left alone: a recovery speed that climbs from 0 as `1 - 0.992^frames`
  since the last hit (half after 1.4 s, nearly full after 4 s), times 0.012 a frame (0.72 a second at full speed).
- **No health comes back during a round.** Between rounds +0.1 health and the stagger wiped (0x8033CE84).
- **Knockdown** at 0 health: down, knockdowns + 1, and the count it gets up at is set: **`2 × (4 × stagger +
  knockdowns)`**. If that is under 9 the fighter gets up when the referee's count passes it (0x8033CD28); otherwise it
  stays down and it's a knockout at ten. So a knockdown after a quick flurry (stagger near 1) is a knockout even the first
  time; a slow, scattered knockdown is up at two; every knockdown makes the next one longer.
- **Getting up**: health back to `1 - 0.1 × knockdowns` (90 %, 80 %, 70 %, then 60 %), and the gauge's top shrinks by a
  fifth a knockdown (shown on the meter).
- **A stamina gauge exists but is switched off**: punches would cost it, the code passes -0.0 (0x8033D008).

## The count, rounds and the end

- The referee's count: **50 frames a number** (0.83 s), the voice 2 frames into it, ten = out (0x803055A4).
- **Three rounds** (voices "Round 1", "Round 2", "Final Round"), the round clock 3600 frames (60 s; another mode 70 s).
- **The opponent**: 39 computer boxers in a ranked list; the one you meet is `38 × (1 - skill points / 1500)` with a
  jitter of ±50 points (0x8033C1D0): the champion at 1500 points, a random one of all 39 above 1600. The computer's own
  moment-to-moment choices weren't traced (the fighters are driven through the same input records, and its writer
  wasn't found in the boxing code); its punches look like the body clips below.

## Feel

- **Slow motion presets** (0x803CA120: speed, ease-in, hold, ease-out frames): 0.02 (6, up to 500, 6: the knockout,
  held up to 2 s), 0.05 (3, 25, 8), 0.5 (6, 20, 6), 0.05 (6, 80, 6), 0.1 (0, 30, 1), 0.1 (6, 20, 6).
- **The crowd's excitement** (the scene's +0x3C4, -1..1): a clean hit +0.3, misses and some events -0.2 / -0.6, drifting
  back to 0 at 1 % a frame; its level picks the cheers (`Kansei` small and big, `KanseiHit`, `KanseiHitMid`,
  `Daikansei`), plus a gasp at a knockdown, a cheer when the fighter gets up, at the round's end, the match's end and a big
  one for a knockout.
- **No music during a fight**: the disc's boxing music is the results, the replay and the three trainings' tunes.
- **The body clips** (`box_punch.brres`): a straight, hook or uppercut is 40 frames: the arm drawn back over frames 0-12
  (0.2 s), the strike in 6 (frames 12-18, 0.1 s), held 2, back in 20 (0.33 s); the jab clip 24 frames. A weave (dodge) 40
  frames, a knockdown fall 221 (3.7 s).

## Training (three drills)

- **Mitts** (`Mituchi`): the trainer holds up mitts in one of 7 patterns (left or right, high or low, one open and one
  closed, by chance: 0x80335D6C); punch the open one (`open_mitt_punch`), not the closed one (`close_mitt_punch`, the
  trainer's "no" voice), praised for good ones.
- **Dodging** (`Tamayoke`): the trainer throws balls at you; ten levels (0x803CA510, 0x18 bytes a level): a speed 0.7-2,
  how many (20, 16, 4, 8, 2, 3, 3, 5, 10, 5), a spacing, a spin, and the ball: ping-pong, tennis, baseball, golf,
  bowling (each its own hit sound). Hit = you didn't lean away.
- **Sandbag**: punch the bag as often and as hard as you can; it swings and at the end flies off (`futtobu`), hits the
  wall and the floor.

## What Superboks! took (2026-12-07; Bout.cs, Bout.Brain.cs, BoxingLevel.cs, BoxingGame.cs)

In our own style (chibis, comic bursts, our own sounds), with Superboks!'s climb, opponents, stars and difficulties as
they were:

- **Wii's knockdown rule**: the opponent's **stagger** (`Bout.Stagger`, 0..1) builds with every punch landed and drains
  only when it's left alone (Wii's ramp: half speed after 1.4 s, 0.72 a second at full); a knockdown gets up at the count
  **`2 × (4 × stagger + knockdowns)`**, from ten it stays down (`Bout.GetUpCount`). A flurry that ends in a knockdown is a
  knockout; a scattered one is up at two or three. Adapted to Superboks!'s scale: Wii's punches take a fifth of the health
  and add its cap (0.3), ours take 1/44-1/80, so a punch adds 0.13 × its damage (a straight 0.13, a hook or an uppercut
  0.2, a counter into a stagger the cap), times the opponent's chin (`BoxingLevel.StaggerScale`, 1 .. 0.85 with
  strength); strong opponents (strength from 0.5) and champions each shrug off one knockdown in the count
  (`ExtraGetUps`); and the climb's ceiling stays (`DownsToKO`: never up from the third knockdown, the gentlest the
  second, a champion one more). **Superboks!'s addition**: when the opponent lands a punch on the hero it keeps only
  35 % of its stagger (`Bout.StaggerKept`): a flurry rocks it only while it can't hit back (without it a player who
  punches nonstop and never defends won 79 % of Hard's middle fight, the old rules 46 %). The HUD shows the stagger as a
  gold gauge under the opponent's plate, twinkling with a star at its end when a knockdown now would be a knockout.
- **Getting up**: Wii's 90 / 80 / 70 / 60 % health after the 1st / 2nd / 3rd / later knockdown, as a share of
  Superboks!'s larger health (`GetUpShare` 0.6 for the gentlest .. 0.55 for the strongest, who get up more often); the
  stagger gone. Between rounds the opponent gets Wii's +10 % and loses its stagger.
- **The count** at Wii's 0.83 s a number (the hero's on Hard too).
- **Damage by how hard**: a hook counts as much as an uppercut (1.5 × a straight: Wii's 15 against 10), a punch's speed
  a little more (0.85 × slow .. 1.2 × hard; was 0.92 .. 1.17: the camera's speeds are noisy and a child's slower).
- **Hit classes and the hit's weight**: small (a slow straight), medium (a straight), big (a hook, an uppercut, anything
  counting extra), counter (`Bout.ClassOf`, `BoutEvent.Class`), each its own burst ("" / POW, BAM / BAM, WHAM / WHAM),
  sound, size, shake and a **hit-stop** after Wii's glove that stays on the target longer the harder it landed (0.03,
  0.05, 0.09, 0.13 s; the hero hit 0.06, a power punch 0.11).
- **A knockout's slow motion**: when a knockdown won't be got up from, the fall at 12 % speed (Wii's 2 %, kept watchable).
- **No music during the rounds** (Wii has none; `BoxingGame.FightMusic` true brings it back): the ring's crowd instead,
  new sounds as code (`tools/music/sfx.py`): `box_crowd` (an 8 s arena murmur loop with claps and shouts), `box_ooh` (a
  "whoa" from the seats), `box_cheer` (a rising cheer). An **excitement** level after Wii's (clean punches and combos
  build it, by class: 0.05 .. 0.3; it settles at Wii's 1 % a frame) makes the murmur louder and sets off cheers past 0.6;
  a "whoa" for counters, broken covers and the hero hit by a power punch; cheers for knockdowns, getting up, the round's
  end and the result. "Champion's Corner" plays on the intro and the results.

Balance kept (`BoutTests.Balance_ByDifficulty`, wins of 6 at the first / middle / last fight; the old numbers where they
changed in brackets): Easy everyone 6 6 6 (struggling 6 6 5); Medium perfect, good, careful child 6 6 6, child 6 6 3,
struggling 6 6 0 (6 5 0), masher 6 6 1; Hard perfect, good 6 6 6, careful child 6 6 4, child 6 3 0 (6 2 0), struggling
6 0 0, masher 6 3 0 (6 2 0); a turtle and standing still never win; fights 0.4-2.9 minutes (were up to 3.3).

Not taken: the glove physics (our punches are read from a camera, not a held remote: kinds, not curves), the 0.06
"big enough to knock down" rule (too strict for a child's slow punches), body blows at half damage (they are the way
through a high guard in our climb), the stamina gauge (switched off on the disc too), the computer's skill points
(Superboks! has its climb and difficulties), the getting-up rule for the hero (the hero still gets up by punching).
**The training drills** (mitts, dodging thrown balls, the sandbag) are a mode of their own: a follow-up.

## The trainings, built (2026-12-07 evening; Drill.cs, DodgeDrill.cs, MittsDrill.cs, BagDrill.cs, BoxingGame.Training.cs)

The dodging table read again with the code that uses it (0x80332B3C picks a throw, 0x803333B4 runs the drill): each of
the ten levels is 0x18 bytes: **its ball speed** (float: 0.8, 1, 1.1, 1.1, 1.3, 2, 0.7, 2, 1.5, 2), **a per-ball value**
copied to every ball of the throw (0.1, 0.1, 0.5, 0.6, 1, 0.3, 1.5, 0.3, 0, 1: taken as the spin, the path's bend),
**the pause after a throw** in frames (u16: 20, 16, 4, 8, 2, 3, 3, 5, 10, 5: what the section above called "how many"),
**the score past which the next level starts** (u16: 3, 6, 10, 15, 25, 35, 40, 50, 55, then 1000: never; one step a
throw), **the chance of a special throw** (float: 0, 0, 0.1, 0.4, 0.6, 0.1, 0.1, 0.5, 0, 0.25; a special is pattern 4 or
5, half each) and **two patterns** (u32: the first 7 times in 10: 1, 1, 2, 3, 3, 1, 3, 3, 3, 1; the second 3 in 10: 1,
1, 1, 1, 3, 3, 1, 1, 2, 1). A pattern is the throw's balls: 1 one ball, 2 two (kinds 1 and 2), 3 two (kinds 1 and 3), 4
one of kind 4, 5 one of kind 5. **The score is dodged minus hit, never below zero** (the end of 0x803333B4: two
counters, the difference). The balls in `box_ball.brres`: tennis, golf, baseball, bowling ball, a bowling pin, a shuttlecock.
No end condition was found in the drill's own code (the trainings' shared timer wasn't traced).

What Superboks! made of it (`Drill` and its three drills, engine-free, `TrainingTests` on simulated players with the
camera's lag; the coach is the referee's chibi, `TrainingView`; the gym's ring; the map's new first row):

- **Dodging**: Wii's ten levels as they are (speed, spin, pause, the score marks, the special chance, the patterns);
  pattern 1 a tennis ball (a ping-pong ball on the curving levels, spin from 1), 2 a tennis ball at the head and a second
  one beside it (0.24 m, the other hand, 0.14 s later: it says which way not to go), 3 the same with a baseball, 4 a
  bowling ball thrown underhand with both hands (big: a full lean or a duck), 5 a golf ball (small, quick). Aimed at the
  head as the camera last showed it when it leaves the coach's hand (the wind-up is the tell, moving before it is no
  use); judged on what the camera saw in the quarter second before it arrived (`Bout.Meets`' geometry, the arrival
  waiting for the camera's news as the fight's punches do). Our lean is a whole body seen by a camera, slower than Wii's
  tilted remote: in a minute only the middle levels came and every good player scored the same, so **the third hit ends
  it** (at most 100 s: the coach tires). Score dodged minus hit, Wii's.
- **The mitts**: seven patterns (a straight's, a hook's or an uppercut's mitt for either hand, or a one-two), taught one
  at a time (hooks from the 4th mitt hit, uppercuts from the 9th, the one-two from the 14th, the closed mitt from the 4th
  call), the time to punch 2.3 s shrinking to 1 s; the open mitt's hand = good (1), its punch too = perfect (2), the closed
  one = the coach's "no" (2 off: punching anything that's up doesn't pay), too slow = missed. A minute.
- **The sandbag**: half a minute; Wii's punch table for the points (a hook or an uppercut half again a straight, times
  how hard), punches in a row up to double; it swings as a pendulum by each punch, and at the whistle flies off over the
  ring as far as the score sends it.
- **Medals** like Wii's trainings (bronze, silver, gold, platinum; `Drill.MedalScores`, set on the simulated players:
  a child bronze or silver, a good player gold, only the best platinum) and each drill's best (`BoxingProgress` "b3").

## The computer boxer and the two gloves, traced (2026-12-12)

The user, after playing the climb: "make the box hands move independently like in the wii game, the ai more behaving like
ai and not quick time events, but rather boxing like in the wii game, where you move the hands to try and find openings.
reduce overall sloppiness and ai wordings, effects. less is more". The computer's moment-to-moment choices, left untraced
on 2026-12-07, were found: it is its own small object (functions 0x80342E30-0x80347000) that writes the same per-player
input record a player's controllers fill (a punch flag on one hand, a second flag, a strength, where its "controllers"
are held), so the computer boxes with exactly the player's means. Read with `D:\WiiStudy\scripts2\fn.sh` and `clean.py`
(the functions are in `D:\WiiStudy\out\g_8034*.c`).

- **A mode a frame** (0x80346C4C): from the player's state and its own numbers it picks one of a few modes: wander
  (0x80343F10), close in and line up (0x80344594), the attack (0x80345094), keep its distance (0x80345DE8). Each mode is a
  little state machine of its own (a byte at +0x51 of the object).
- **Its personality is a row of bytes** (+0x64 .. +0x79, each read as 0 .. 1): how soon it throws (a wait of 90 frames,
  1.5 s, for 0 down to 30 frames, 0.5 s, for 1, ±10 %), how hard (its punches' strength = that byte ±10 %), which hand it
  favours, how often a punch carries the second flag (the punch's kind, by its use), how quickly and how exactly it lines
  up with the player, how far it weaves, how readily it slips an incoming punch, how often a punch is followed by another.
  The 39 ranked opponents are different rows of these.
- **What it watches**: the player's body (sideways: the lean; up and down: the crouch), the state of the player's punch
  (ready, out, on the target, coming back) and the player's damage gauge. It doesn't choose a guard.
- **Lining up**: its body moves toward the mirror of the player's sideways place, at a speed from two of its bytes; it
  counts as square when within 0.1 .. 0.2 of its sideways range (× 1 .. 2 by its precision byte). Square, it attacks;
  not, it closes in. It crouches with a crouching player (its height follows twice the player's).
- **Attacking**: after its wait it sets the punch flag on one hand and a strength, and with a chance throws again. Even
  while it wanders a stray punch comes at 0.5 % a frame (one every ~3 s).
- **Defending**: when the player's punch is out it may weave (a slip aside, up to half its range × its slip byte), by a
  reaction chance; else it stays. Blocks are not chosen at all: its gloves rest in front of it, and a punch that meets a
  glove is a block (the glove physics read on 2026-12-07). Its gloves leave their place when it punches.
- **The controllers and the gloves**: each controller is one glove. Where the Remote and the Nunchuk are held sets each
  glove's resting place (smoothed): holding them up in front of the face is the guard; a swing of one is that glove's
  punch. Nothing ties the two together.

### What Superboks! took (Bout.cs, Bout.Brain.cs, BoutMoves.cs, BoxerView.cs, BoxingGame.cs)

- **Each glove is the player's own hand.** `BoutMoves` reads each wrist (a median of three: a one-frame glitch never
  moves a glove), carried on along the arm as `Body.HandPoint` does, into the fight's metres (`HeroPose.LeftGlove`,
  `RightGlove`); unsure wrists keep the glove where it was. The game draws each glove there, smoothed on the camera's
  clock (`HandInterpolator`, Lunapark!'s hands' numbers); a punch carries the glove out toward the opponent and back.
  Seen from behind, the left hand is the left glove.
- **Blocks are physical, both ways.** The hero: a glove in the face's zone (from just under the chin line to above the
  head) on the side a punch comes down, or in the body's zone (the belly) on its side, blocks it (`HeroPose.Guards`); an
  uppercut comes up between the gloves, a power punch goes through; a glove out punching guards nothing
  (`HeroPose.LeftOut`, 0.4 s, Wii's clip out and back). The opponent: two gloves, each holding the face or the body on its
  side, or hanging down (`Bout.HoldOf`, `GloveAt`); the hero's punch down a side (`BoutPunch.Side`: where the fist was
  heading) is blocked by its glove there; an uppercut is stopped by a glove held low; the glove it punches with is out,
  its side open (`Bout.GloveOut`).
- **The opponent boxes into openings.** It sees the hero's gloves through its reaction time and throws into a zone they
  leave open (a straight or a hook down an unguarded side of the face, a body blow into an open belly, an uppercut against
  gloves held high), sooner when it sees one; a smart one finds it nearly always. Its gloves go where it was being hit
  and, by its defence skill, to where a punch is coming (`SeesPunch`); one glove at a time reconsiders its place while it
  waits (readable). Each opponent's stance comes from its profile: Rina both gloves up, Magneta both low, Beni mostly
  down, the rest mixed; the shadow guards the zone the hero hits most.
- **Wii's counter**: its punch landing while the hero's glove is out (a trade) counts 1.3 × (`Bout.TradeHit`; Wii adds
  the other's punch); a hero punch into its glove invites its counter into the side that punched.
- **Shorter wind-ups**: 0.8 .. 0.45 s (were 1.0 .. 0.55), the jab 0.58 .. 0.32, power punches 1.3 .. 0.9 (Wii's clip
  draws back in 0.2 s; a camera and a child need more), the gaps between attacks 2.2 .. 0.95 s.
- **Less is more**: the fight's screen is the names, the health, the round and its clock (and the super's gauge); the
  calls are the round ("RAUNDI 1", "RAUNDI I FUNDIT"), the count, the result; gone: the popups (block, dodge, counter, the
  cover broken, dizzy, combos), the tips about the guard, the power punches' names, the stagger's gauge, the red flash,
  the dodge's speed lines, the glint at the end of every tell, the comic words on ordinary punches (a few sparks now),
  the camera's kick; kept: the hit-stops, the slow motion on a dodge and the knockdowns, the bursts on knockdowns and the
  knockout. The map lost its subtitle, its tips and the places' lines; the intro its lines; the drills their popups.

Not taken: lining up (our ring has no sideways footwork: the opponent stays in front), crouching with the player, the
computer's weave as a constant (its slips stay a defence), its stray punches while wandering.

## The gloves read Wii's way, the opponent in focus (2026-12-14)

The user, after the 2026-12-12 build: "the boxing game is not working correctly. what i need: cleaner, simpler and less
is more design, while giving focus to the enemy movements. i need the boxing hands to be tracked better, following the
logic how the wii game does the boxing game, this is the big issue. i need to make the combat feel very smooth like in the
wii game".

What was wrong, seen in the PlayMode screenshots and measured on the box's routine recording against the heavy teacher
(`tools/motion/box_bench/GloveBench.cs`, `teacher_jsonl.py`): from the fight's camera (3.1 m up, 2.35 m behind the hero)
the hero's gloves were small, drawn over the opponent's belly and in the same red as most opponents' gloves: four red
gloves in a heap in the middle, the player's own impossible to pick out, the opponent 37 % of the screen's height. Each
glove was the wrist's point, lightly smoothed, so the pose model's glitches where a guard puts the hands moved it (9.2 cm on
the chibi a glitch, ~33 glitches a minute on the recording) and flipped the guard the rules saw. A Wii controller's glove
doesn't do that: where the controller is held (a clean, slow signal) sets where the glove rests, and a swing plays a clip.

Now:

- **Each glove is read Wii's way** (`GloveTracker`, engine-free, `GloveTrackerTests`): the hand is trusted only for moves
  a hand can make (a step over 0.15 m in one sample waits for four samples that agree; the way back from a jump that
  passed is never held up); its **hold** (the face, the body, nothing) is what the rules see (`HeroPose.LeftGlove` is the
  hold's own place): raising a glove counts at once, lowering it only after three samples say so (the model's collapses
  drop a wrist), a margin to stay in a hold; a punch's way out and back moves neither. Drawn at the trusted hand through
  the camera-clock interpolator as before. On the recording: a hand held still 0.34 cm a frame (the teacher 0.27, before
  0.46), the glove moved 7.5 cm on the model's glitches (9.2), the guard switched 49 times a minute (65; the teacher's own
  hand crossed the zone's border 60 times), missed against the teacher 1.4 % of frames (1.3 %), forgiven 6.8 % (0.6 %: a
  lowered guard counts a tenth of a second longer), the drawn glove ~33 ms later (67 against 33 ms by the moves'
  correlation; a rope and holds snapping the glove cost more lag and were left out).
- **Wii's punch clip** (`BoxerView.HeroPunch`): from where the glove is when the camera sees the punch, out to the
  opponent's face or belly (or its glove, when that glove guards the lane: the block you see is the block you get) in the
  punch's travel, held 0.07 s, back in 0.24 s to the hand; the body leans in and turns the punching shoulder forward.
- **The view** (`BoxingGame.FightView`): the camera close behind the see-through hero (1.95 m up, 1.15 m behind it,
  centred; higher, further and wider for a bigger opponent), the opponent 63-75 % of the screen's height, its face above
  the hero's head, its wind-ups big; the hero a little smaller (0.78); its gloves at its
  cheeks, big at the bottom on either side of its head, in its corner's blue (the hero's own gloves were red); the referee
  by the ropes outside the picture while they box.
- **The opponent moves**: never still while it waits (a weave, its weight in and out, its shoulders turning, its gloves
  circling a little), every action starts from where its glove is (the wind-up's and the strike's poses jumped before),
  between actions its gloves ease on springs, a punch it lands steps into it, a hit snaps its head and body back on an
  under-damped spring and it settles.
- **The screen**: a face, a name and one slim health bar a side (the lost part trails off), a small clock; the super's
  gauge gone (the hero's gloves glow when it's ready).

## Boks!: a fresh game from these mechanics (2026-12-14)

The user, done with Superboks!: "i need a box game that matches the mechanics of the wii sports boxing game ... start by
ignoring all the work in superboks, and do the very basic bare bones game and work only on physics and mechanics. no other
graphics." Boks! (`Assets/Games/Ring`) is a new game built from this page; nothing of Superboks!'s code is in it.

Read again for it: the punch table at 0x803CA740 (`D:\WiiStudy\scripts\rd.py <dol> 803ca740:84`), 14 floats a kind, and
the punch's update (0x80334C6C, `D:\WiiStudy\scripts2\fn.sh 80334c6c`): +0x00 the damage (5, 10, 6, 15, 15, 0); +0x0C the
glove's speed out as a share of the base (1, 1, 0.8, 0.5, 0.5, 0.3), eased toward each frame; +0x10 its speed back (1.5,
1, 1.3, 0.7, 0.6, 0.3); +0x14 what the hold on the target divides by (5, 1, 1, 0.5, 0.8, 1: a jab's touch five times
shorter, an uppercut's twice as long); +0x34 the amplitude of a turn curve (1, 1, 2, 0.5, 0.7, 0.8). The punch's progress
advances by its speed × (0.4 + 0.6 × strength) a step: a weak punch flies at 0.4 of the speed. Its path is Hermite curves
per kind whose keys sit in data the static constructors fill at runtime (0x804E3C18 .. 0x804E3DF0, not in the DOL): not
read; Boks!'s paths are ours (a straight down the fighter's own lane, a hook swinging out and across, an uppercut forward
low then up). The judges after three rounds have a layout (`boxJudge`, `T_pointL`, nine `PJudge` panes) whose sums weren't
traced.

Taken as the disc has it: two fighters, two physical gloves each resting where its hand is held, what a glove touches
first deciding (a glove = a block, a punching glove = a parry, the head, the body, nothing = a miss), the 8 sub-steps a
frame, the punch table, damage × strength × squareness + the counter's bonus, the hold on the target, the health
(× 0.02, the body half, the handicap 0.8), the 0.06 knockdown minimum, the stagger and its drain, the get-up count, the
health back after a knockdown, three rounds of 60 s with +0.1 between, the count's 50 frames, the jab for the lead hand and
the lean jab; the computer writing the same input record, lining up, waiting 1.5 .. 0.5 s, its stray punches, slipping,
crouching with the player, keeping its distance, never choosing a guard. Ours: the paths and body sizes, the computer's
wind-up as its tell (Wii's clip draws the arm back 0.2 s: 0.4 .. 0.22 s here, the person's own arm being theirs), the
judges' sums, a light hit not stopping a drawn-back punch, the buffer for a camera's punches. The CLAUDE.md bullet "Boks!"
has the rest (the balance, the tests, what's not done).

## Running the disc in Dolphin, part 1 (2026-12-15)

The user, after playing Boks!: "this doesnt behave at all like the wii game? did you really analyze it?". Boks! was built
mostly on assumptions. Now Wii Sports runs in Dolphin (`D:\Tools\dolphin\Dolphin-x64`, portable, its config in `User/Config`:
the emulated Remote and Nunchuk's swings and tilts on keys, `G` = A+B), and its memory is read from outside
(`D:\WiiStudy\scripts4`: `wiimem.py` finds MEM1/MEM2 in Dolphin's process, `dolwin.py` captures the game window,
`record.py` records objects, `watch_input.py` logs the input records, `start_dolphin.sh`, `topmost.py`; captures in
`D:\WiiStudy\dolphin`). Found so far, and what it overturns in Boks!:

- **The objects are one per glove, not one per boxer.** The 0x68C-byte object (vtable 0x80403658, stored at +0x144; +0x148
  = which hand: 0 left/Nunchuk, 1 right/Remote; +0 = its owner) lives in MEM2 (heap ~0x91D0xxxx). Each glove has its own
  punch object (+0x2D0) and state machine: two punches can be on the way at once.
- **Each controller writes one 0x18-byte record** in its owner (+0x20 the Nunchuk, +0x38 the Remote; the computer writes
  the same into its own owner): three floats = **the controller's tilt** (its gravity direction, filtered over every
  accelerometer sample of the frame, turned forward by 0.14π for the Nunchuk, 0.1π for the Remote), flags (8 = a punch,
  0x20 / 0x40 / 0x80 = its kind 1 / 2 / 3, 0x100 = moving too hard to read the tilt), a kind byte, a strength 0..1.
  At rest, Remote level and pointing at the screen: (0.01, -0.21, -0.98); pitched up (-0.98, ...); rolled (±1, ...).
- **Where a glove is comes from how its controller is tilted, not from where it is.** The tutorial: "Hold the Wii
  Remote and Nunchuk in front of your torso and tilt them inward" guards the body; held upright = before the face; the
  glove's orientation on screen follows the controller's. Boks! reads the wrist's position: wrong model.
- **A punch is a swing read by a detector per controller** (Wii Sports' shared motion code, fed by FUN_8032D418; the
  detectors at owner+0x18 / +0x1C report kind and strength at their +0x88 / +0x8C), with a cooldown at owner+0x20. With
  the Remote level, a swing left gave a hook (flags 0x148, strength 1.0); forward, up and right gave nothing: what the
  detector reads depends on how the controller is held. Not traced yet: the detector's thresholds and how it tells
  straight, hook and uppercut apart.
- **The dodge is both controllers tilted the same way** (FUN_8032D1AC): when the two gravity vectors differ by at most
  0.7, their average's sideways and forward parts become the lean (owner+0xA4, +0xA8, +0xAC), and punches are held off
  2 frames. Boks! reads the shoulders.
- **The punch tables at 0x804E3C18..0x804E3E10 are easing curves** (cubic Hermite: x0, y0, slope0, x1, y1, slope1 per
  kind), not paths: the straight starts slowly and finishes fast (slope 0.01 → 3), the uppercut 0.3 → 3, the hook 0 → 3;
  the way back eases both ends. Where the glove goes is computed elsewhere (not traced yet).
- The first opponent for a guest Mii is Ryan, skill level 88.

Next: drive both controllers together (a guard held while punching), trace the swing detector (thresholds, kinds,
strength), the glove's target and path, the body's lean and duck, record the computer's moves and timings frame by
frame, then rebuild Boks! on that.

## Running the disc in Dolphin, part 2: how a swing becomes a punch (2026-12-15)

Decompiled with the Gekko Ghidra project (`D:\WiiStudy\scripts4\ghs.sh DumpRange.java <lo> <hi> <out.c>`; the shared
motion code 0x801F0000-0x801F6000 in `D:\WiiStudy\out4\motion_801f.c`).

- **The player's reader** (FUN_8032D418, every frame, both controllers): every accelerometer sample since the last frame
  (the Remote's from its status +0x0C..+0x14, the Nunchuk's from +0x68..+0x70) goes into a per-controller filter object
  (owner+0x18 the Nunchuk's, +0x1C the Remote's; FUN_801F1DF4: a low-pass = the gravity direction, a high-pass = the
  motion). The low-passed vector, if its length is near 1 g, is normalised, turned forward by 0.14π (Nunchuk) or 0.1π
  (Remote) and written as the record's three floats; when the controller moves too hard to tell, the last good one stays
  and bit 0x100 is set. Then the punch recogniser's result (+0x88 kind, +0x8C strength) becomes the record's bits: 8 = a
  punch, kind 1 → 0x20, 2 → 0x40, 3 → 0x80; strength clamped 0..1. Left-handed players' records are swapped.
- **The punch recogniser** (FUN_8030002C, a virtual function, per controller): it keeps the last 80 accelerometer samples
  of four channels (x, y, z and the total) and, each frame while its cooldown (+0x90) is zero, compares the mean of the
  last 6 samples with the mean of the last 80 (`d` = recent − average, per channel):
  - **a hook-type swing (kind 2)**: the total's jump `d_total` > **1.6 g** and the long axis's `d_y` ≤ 0;
  - **a straight (kind 1)**: otherwise `d_total` > **0.4 g** and `d_y` ≥ 0;
  - **strength** = (the total's peak in the last 6 − its 80-sample mean − 0.4 g) / 1.2 g, clamped 0..1: 0.4 g over the
    average is the weakest punch, 1.6 g over is full strength;
  - after a punch the cooldown is **20 frames (0.33 s)**; a further guard (+0x92 / +0x94 counters) holds detection off
    after a big jolt until things settle.
  So a punch is a jolt, not a distance or a direction: what kind it is comes from how big the jolt is and which way along
  the controller's length it went.
- **There is no uppercut swing.** The glove's update (FUN_8030BAE8) turns the record's bits into Wii's punch kinds: a
  plain punch = a straight (kind 1), or a lean jab (2) when the glove's state bit 0x200000 is set (leaning); bit 0x40
  (the big jolt) = a hook (4), or an **uppercut (3) when the glove's state bit 0x80000 is set**; bit 0x80 = an uppercut,
  or a hook with bit 0x100000. Those state bits come from the glove's held orientation against the owner's tuning
  constants (+0x2E4, +0x2E8: not read yet): the same swing is a hook or an uppercut depending on how the controller is
  held.
- **The dodge** (FUN_8032D1AC): when the two controllers' gravity vectors differ by at most 0.7 (tilted together), their
  average's x, y, z, each mapped from a threshold to full (the thresholds at 0x803CA168.. read 0 and 1 in this build:
  linear), are the body's lean (owner+0xA4, +0xA8, +0xAC); while tilted together, punches are held off 2 frames.

For Boks!: a camera has no accelerometer, but the rules translate. A punch = a jolt of the hand (its speed jumping above
its recent average), strength by how far above, a 0.33 s cooldown per hand; hook against straight by the jolt's size and
direction; uppercut against hook by how the glove is held; the guard and the glove's place by the hand's held
orientation; the dodge only when both hands move the same way.

## Running the disc in Dolphin, part 3: measured in a match (2026-12-15)

Tools (`D:\WiiStudy\scripts4`): `pad.py` drives the emulated Remote and Nunchuk through keys, several at once, only while
Dolphin is the window in front; `swingtest.py` (every tilt × every swing through the game's own recogniser),
`exp_guard.py` (what blocks what), `exp_punch.py` (each punch's timing and damage); logs in `D:\WiiStudy\dolphin`. Sound
off (`User/Config/Dolphin.ini [DSP] Backend = No Audio Output`). The guest Mii always meets **Ryan** (skill shown 88-122).
Glove positions are world coordinates in decimetres; the two boxers drift about the ring during a bout (2 m and more).

**The game's own instructions** (the cards over round 1): fighting stance (the Remote in the dominant hand, the Nunchuk
in the other, both held like fists); **guard your face**: both held up in front of the face; **punch the face**: jab with
the Remote (held upright); **punch the body**: jab with the Remote held low (the figure holds it flat at the waist);
**guard your body**: both in front of the torso, tilted inward.

**How the controller is held = where the glove is and what a swing becomes** (the glove's held values and state bits
read for each hold; the punch kind from the glove's own punch object):

| hold | the glove | a small jolt (> 0.4 g) | a big jolt (> 1.6 g) |
|---|---|---|---|
| upright | high, in front of the face (glove y ≈ 8.2 dm, 1.4 dm further forward) | straight (kind 1) | hook (kind 4) |
| flat, pointing ahead | low, at the waist (y ≈ 4.7 dm) | body jab (kind 2) | uppercut (kind 3) |
| rolled inward | turned across the body (state bit 0x800000): the body guard | | |

The glove's "low" state (bits 0x280000) is set when its held height is under the boxer's threshold (owner +0x2E8 =
-0.8, and +0x2E4 = -0.8 for the side). Kind 2 is the **body jab** (the table's 6, speed 0.8), not a "lean jab". **A
straight from the Nunchuk hand is a jab** (kind 0, 5); **a lone straight from the Remote counts half (5)**: the punch
starter (FUN_80335288) halves a straight unless a flag from the other hand is set (read as a one-two; not verified).
With Dolphin's emulated swings (violent: strength always 0.4-0.75 or 1), held upright almost every swing direction read
as a straight; held flat, rolled or pointing down most read as the big jolt.

**Timing at strength ~0.75** (state 2 out → 3 on target → 4 back → 1 ready): straight out 0.17-0.18 s, on the target
0.08 s, back 0.27 s; left jab out 0.13-0.17 s, 0.02-0.03 s, back 0.2-0.6 s; hook out 0.33-0.38 s, on the target
0.27-0.55 s; uppercut out 0.44 s, 0.1 s, back 0.4-0.5 s. Ryan's straights at strength 0.1: out 0.25-0.35 s, back
0.25-0.3 s (the speed's 0.4 + 0.6 × strength). **No wind-up state**: the request goes straight to "out" (the arm's draw-back
is part of the out clip).

**Damage, measured**: the health drop = damage × strength × squareness × 0.02, full for a head hit (hit code 3), half for a
body hit (code 4), nothing when a glove stopped it (the punch shows "on target" with code 0; code 1 also no damage): a
straight 5 × 0.75 to the head took 0.075, a hook 15 × 0.72 to the body 0.107, a jab 5 × 0.75 to the head 0.055-0.074;
Ryan's straight (0.1) to the head 0.009, to the body 0.005 (the player's 0.8 handicap included).

**Where a punch goes**: not down a fixed lane. Each punch starts at the glove and flies at a target point blended between
two points on the opponent (the head's and the body's: glove +0x4B0 and +0x4BC) by a factor in the puncher's own struct
(owner +0xDC, its float at +0xC); the computer changes that factor from punch to punch (0, 0.45, 0.9 seen): it chooses its
own aim between head and body. With the player's face guarded, Ryan's straights landed on the body 9 times, the head once,
and were stopped twice; with no guard 3 head, 5 body; with the body guard 9 body, 1 head (his strength 0.1 made every hit
tiny). **Leaning both controllers the same way**: no damage at all in 28 s, every punch of his ended without a hit.

**Ryan** (the first opponent): almost only right straights, strength 0.1 (the minimum), every 0.9-2.5 s; a whole bout
against a player who never punches back ended on points with the player at 0.42 health.

## What Boks! assumed, against what Wii does

(Corrected by "Review and re-study (2026-12-15)" below: the one-two, the aim, the 0.8, blocks, dodging, the computer's tell.)

| | Boks! (2026-12-14) | Wii Sports Boxing (measured / traced) |
|---|---|---|
| where a glove is | the wrist's place in the picture | how the controller is held: upright = high before the face, flat = low at the waist, rolled in = across the body |
| what makes a punch | the shared punch detector (a fast fist, arm straightening) | a jolt: the acceleration's total jumping 0.4 g over its last 80 samples' mean; a 0.33 s cooldown per hand |
| strength | the fist's speed 2.2-6.5 torso lengths/s → 0.2-1 | the jolt's peak 0.4-1.6 g over the mean → 0-1 (min 0.1), and it sets the glove's speed (0.4 + 0.6 × strength) |
| kind | straight / hook / uppercut from the move's direction | small jolt vs big jolt (> 1.6 g) × the glove high or low: straight, hook, body jab, uppercut; the Nunchuk's straight is a jab; a lone straight counts half |
| head or body | a glove held below the chest sends it to the body | the punch kind (the body jab) and the puncher's aim factor between the head and body points |
| the path | fixed curves down the puncher's own lane | from the glove to the chosen target point on the opponent, eased by per-kind timing curves |
| the computer's tell | a 0.22-0.4 s wind-up state | none: its punch leaves at once, slower when weak (Ryan's 0.1 punches take 0.3 s to land) |
| dodging | the shoulders' lean from the hips | both controllers tilted the same way (their difference ≤ 0.7) |
| the computer's aim | its lane, lined up with yours | its own blend between your head and body, chosen per punch |
| health on screen | bars | none: a pie beside the boxer |

## Boks! rebuilt on these (2026-12-15)

(Rebuilt again the same day after the review below.)

Taken as measured: the kind from the glove's height and the jolt's size, the non-dominant hand's jab, the lone straight at
half, the punch leaving at once with Wii's speed, the 20-frame cooldown, punches held off while leaning, the computer's aim
chosen per punch between head and body, its lining up (its punches fly straight ahead of it). Ours where Wii wasn't traced:
the one-two's window (0.6 s), what a glove still coming back may do, a blocked puncher open to a counter (from the traced
computer's habit of striking back into the side that punched), how far a body guard covers, the camera's jolt (the fist's
speed in torso lengths a second standing in for the accelerometer's g), the opponents' bytes (Arta shaped on Ryan).

## Review and re-study (2026-12-15)

An independent pass over every rule behind Boks!, against the disc. **Where this section and an older one disagree, this one
is right**: the older ones read a decompile full of paired-single noise and a game driven by keys. Two things were new:

- **A clean decompile.** Ghidra told that GQR0 is 0 (plain floats: `D:\WiiStudy\scripts\DumpClean.java`): the whole module
  reads as ordinary C (`D:\WiiStudy\out4\boxc_v.c`; one function: `scripts4/f.sh <address>`).
- **Both boxers scripted, frame by frame, with no keys** (`scripts4/rig.py`): a 40-instruction wrapper put in unused Wii
  memory in front of the glove's update (its vtable entry, 0x80403670) replaces a glove's input record from a mailbox.
  Punches asked for on an exact frame, every state logged once a frame; the round's clock and the gauges held.
  `trial.py` (one exchange, its transitions), `matrix.py` / `matrix2.py` (each punch against each guard), `cpu_levels.py`,
  `cpu_fit.py` (the computer at any skill: its parameter row written into Ryan). Dolphin's saved state 1 = round 1. Sound off.

### Each decision

| Boks! had | verdict | the evidence | Boks! now |
|---|---|---|---|
| a punch's kind = the glove high or low × a normal or big jolt | **confirmed** | 0x8030BAE8; every kind thrown | as it was; "low" only at the waist (Wii: the controller flat) |
| jolts 0.4 g / 1.6 g, strength over 1.2 g, 20 frames' cooldown a hand | **confirmed** | 0x8030002C: last 6 samples' mean over 80; strength from the peak. New: a normal jolt only if it pushes one way along the controller, a big one the other | as it was |
| a lone straight halved; in full within 0.6 s of the other hand's *punch* | **wrong** | 0x80335288 takes a combo count (the boxer's +0xDC, 0x8033DEA0): it counts punches that **landed**, by which hand, for 40, 20, 8, 8, 4, 2 frames. Measured: 5 alone, 10 after the other hand landed | the same counter; a block, a miss, being hit or blocking ends it |
| the other hand's straight always a jab | **wrong** | in a combo either hand's straight is the full one (10) | so |
| the computer *chooses* an aim between head and body (0, 0.45, 0.9) | **wrong** | that number is the combo's time left (0x8033DF60). It pulls the punch from straight ahead toward the nearest of the other's head, chest and belly (0x80310ED0) | no aim: a punch goes at the height its glove was held; in a combo it homes by the time left |
| punches fly down a fixed lane | **confirmed**, outside combos | target = the puncher's middle, 18 dm ahead of the glove, its height from the controller's tilt, its side from the lean (0x80308C0C). A lone right missed a leaning boxer 6 times of 6, after a landed left it reached him 9 of 9 | fixed reach, both hands come in to the middle |
| 0.8 damage = the player's handicap | **wrong** | 0x8033497C: flag 0x20 is the dominant hand. The **weaker hand's** punches do 0.8, both boxers (a left jab at 0.89: 0.071 = 5 × 0.89 × 0.02 × 0.8) | `WeakHandShare`; no handicap |
| damage = kind × strength × squareness × 0.02, half to the body | **confirmed** | to the digit (5 × 0.89 × 0.02 = 0.089) | as it was |
| strength = the jolt | **incomplete** | times how close together the gloves are, seen from the front (0x8031437C): full to 5 dm, nothing at 10. One up, one at the waist: 0.57 | `Fighter.Together` |
| squareness at least 0.1 whatever the angle | **wrong** | seen from above only; under a cosine of 0.1 **no hit at all**: 0.97 at 1.2 dm off the middle, 0.35 at 1.7, past at 3 | grazing punches slide past |
| any glove in the way blocks, also while the other punches | **wrong** | code 1 needs the other boxer's **both gloves at rest** (0x803081A8). Measured: with its left out, its raised right stopped nothing | `Fighter.Guarding` |
| two gloves meeting = a parry | **wrong** | code 2 exists behind a global flag (+0x4A bit 2) that is off in a match | gone |
| a hook goes round a guard before the face | **wrong** | blocked by every raised guard; only the glove on the side it comes round counts: that one down = the head, 0.21-0.26 | so |
| an uppercut comes up under a high guard, stopped by gloves at the belly | **half right** | never blocked by any of 8 guards, always the body, ~0.08 | nothing stops it |
| a body jab stopped by the body guard | **wrong** | blocked once in 37 tries (by a glove at the waist); under an up guard always in (0.05), past a chest or belly guard it mostly ended with nothing (why: unknown) | goes in under |
| (not modelled) | **new** | **a block is a height match**: gloves stop straights at the height they're held, what comes higher goes to the head, lower to the body | so |
| a punch asked for while its glove is busy waits 0.35 s | **wrong** | dropped (asked while out, stuck and coming back: nothing; at rest: thrown) | no buffer |
| a glove coming back may punch from 60 % of the way | **wrong** | only once home: a landed straight keeps its glove 27 frames in all, a jab 15, a blocked straight 40, a blocked hook 90 | `Throw` asks for `Ready` |
| both hands can be on the way at once | **wrong** | the second stops the first (hit code 0) | `StopPunch` |
| a miss leaves the puncher open to a counter for 0.45 s | **wrong** | a counter = the other's latest punch between half its way out and the end of its hold (0x80311704, 0x26), 3 frames at the end of a miss; then it's only unguarded | the same phase rule |
| a blocked puncher is open to a counter (half the bonus) | **right, for another reason** | the glove sticks to the guard (hook 24 frames) and comes back at 0.6 of the speed, no guard meanwhile; the bonus is whole but only while it sticks. The blocker's struck glove is knocked for 10 frames, its other hand strikes at once | so |
| the hit one can't punch for the hold + 0.05 s, at most 0.25 | **wrong** | 30 frames, its own punch on the way stopped; more hits don't add | `HitSeconds` |
| leaning holds punches off | **wrong** | what holds them off is **both controllers jolting alike** (their smoothed accelerations within 0.7 g: 0x8032D1AC). A leaning boxer punches, straight ahead of where it leans | the camera's reader ignores both hands jolting together |
| a dodge = both controllers tilted together | **confirmed**, and how | the body leans by the mean of both tilts: aside (head 9 dm, belly 6) or **back** (both raised back: head 4 dm further, out of reach). A fifth of a full lean already clears a straight | lean aside 0.12 m, lean back 0.12 m |
| ducking | **not in Wii** | no such input or pose | shoulders dropping in the picture = the lean back |
| the 0.06 knockdown minimum leaves 0.001 | **nearly** | such a hit *takes* 0.001 | so |
| stagger + min(0.3, 3 × the hit), its drain | **confirmed** | 0x8033CBE8, 0x8033CD28 | as it was |
| up at the first whole count past 2 × (4 × stagger + knockdowns), out from 9 | **wrong twice** | the running count (50 frames a number) passes it: 2.0 = just after "two"; out only from **10** | `CountFrame` |
| the judges: health taken + 0.3 a knockdown, 0.05 | **wrong (ours)** | 0x803041EC: a round to whoever lost less health in it by more than 0.1 (a knockdown's lower ceiling counts), else even; more rounds win, equal = a draw | so |
| the stamina gauge is off | **confirmed** | its costs are in the code (a miss 0.3, a block 0.4) but its update needs +0x4A bit 0, which is 0 in a match | none |
| no wind-up | **right for the rules, wrong for the computer** | a punch leaves the frame after it's asked for; the computer asks late, after a tell | below |

**Times** (frames; asked for → contact, on the target, back): straight at 0.9: 8, 6, 12; jab 6, 2, 6; straight at 0.1: 16, 1,
12; hook 17, 24, 23; uppercut at 0.57: 20, 10, 18. Full speed 1.8 dm a frame out (the kind's share, × 0.4 + 0.6 × strength),
1 dm back × 1 landed, 0.8 missed or stopped, 0.6 blocked. A straight creeps and snaps (7 % of the way at 0.43 of its time, 54 %
at 0.8); a hook swings 7-10 dm out at 0.68; an uppercut dips 4.5 dm.

**Hit codes** (glove +0x3E0): 0 nothing (the end of the reach, the other hand thrown, or hit meanwhile), 1 blocked, 2 a parry
(off), 3 the head, 4 the body, 5 a tight guard (its condition always says no), 6 the sandbag, 7 / 8 the mitts, 9 the balls.

**Which punch beats which guard** (strength ~0.9; `D:\WiiStudy\dolphin\matrix.txt`):

| | gloves at the face | at the chest | low | its left up, right low | its left low, right up |
|---|---|---|---|---|---|
| straight from the face | blocked | head or blocked | head | head | head |
| straight from the chest or lower | body | body or blocked | blocked, or body | | |
| right hook | blocked | blocked | head | blocked | head |
| uppercut | body | body | body | body | body |
| body jab | body | nothing, or body | body | nothing | nothing |

### The computer boxer, read in full

- **No hand-made opponents.** Five rows of 19 bytes (0x803CB390) for skill 0, 0.1, 1/3, 2/3 and 1 are blended by skill
  (0x8034724C); the 39 boxers add three bytes each (0x803CB404), of which the third is how high they hold their gloves.
  Ryan is skill 0.
- **It never reacts to a punch on its way.** It is hard to hit because it sways: aside by 0.1 .. 0.8 of a full lean, a round
  in 100 .. 25 frames, by turns with coming to your line, 60-120 frames each.
- **When it attacks**: a mood of 200 frames, half of it on. On: at once if in front of you, or as it comes to your line (it
  closes ~4 % of the gap a frame, and throws within ~0.12 of a full lean). Off: only if your guard is wide apart in front of
  it, or your punch missed.
- **It tells its punches**: one of four little moves of the glove before a first punch, one of which is none (12 told of 16):
  46, 37, 33, 31, 24 frames at skill 0, 0.1, 1/3, 2/3, 1. Strength 0.1, 0.24, 0.47, 0.67, 0.86 (× its gloves' closeness). Big
  ones (hooks) 0, 0, 4, 31, 35 % of the time, half as often for a first punch.
- **After a punch** it looks whether it landed (then the other hand, 16-47 %), but often a frame after throwing, before the
  punch has started: true one-twos are rare (1-3 full straights in 20 s). Not landed: the stronger, the more often it moves
  about for 1-2 s first. So the strong ones hit harder and quicker, **not oftener**: 13-16 punches in 25 s at skill 0, 16-20 at 0.1, 4-15 at 1/3, 6-14 at 2/3, 6-17 at 1.
- It punches from its gloves' height: against a raised guard it mostly lands on the body, against low hands on the head.

### What Boks! does with it

`RingRules`, `RingFighter`, `RingFight` and `RingCpu` are rewritten on the tables above; the six opponents are six skills of the
same blend, each with its own guard height (also where it punches), so each is beaten its own way. Ours, and marked so in the
code: the bodies' sizes (Wii's decimetres across and ahead × 0.04 m), the cosines at which a punch grazes a head, the computer's
±0.12 m of height (its rocking forward and back), the camera's jolt (a fist's speed in torso lengths for the accelerometer's
g), the shoulders' drop as the lean back. A hand's held place now waits while the hand swings, as Wii keeps the last tilt it
could read: an uppercut thrown from the waist stays one.

Wins of 6 against each opponent (`RingCpuTests.ThePeoplesFights_AgainstTheLadder`; simulated people with a camera's 0.12 s lag):

| | Arta | Dritan | Mira | Genti | Lori | Kampioni |
|---|---|---|---|---|---|---|
| perfect | 6 | 6 | 6 | 6 | 6 | 6 |
| good | 6 | 6 | 6 | 6 | 6 | 5 |
| careful child | 6 | 6 | 6 | 5 | 6 | 3 |
| child | 6 | 6 | 6 | 0 | 3 | 0 |
| masher (nonstop, no defence) | 6 | 6 | 5 | 6 | 0 | 0 |
| turtle (only guards), standing still | 0 | 0 | 0 | 0 | 0 | 0 |

### Still unknown

- Why a body jab from the waist often ends with nothing against gloves at the chest or belly (no block, no hit).
- Whether the game's slow motion after big hits and counters (they held a glove up to 36 frames where the rule says ~25) is part
  of the feel worth copying: Boks! has only its own on a knockdown. (Measured and taken the next night: the last section.)
- A single raised glove never stopped a straight in Wii (8 of 8 went past it); Boks!'s stops one on its own side: its gloves
  stand closer to the middle.
- What real swings read as: everything here was asked for exactly. (Answered the same evening, from the user's own
  recording: the next section.)

## The free gloves (2026-12-15, evening)

The user, after playing the reviewed Boks! on the box: "it isnt working at all. do you want to do a recording first to see? i
think the hands are too linked to the arms, they should be freeform". So they were recorded: 173 s of the box camera's own
frames (`motion-service-py/sessions/clips/boks-20261215`, gitignored; ~3 m away, evening light) while the TV told them each
move and flashed for each punch, so every moment is labelled; the box's engine run on it (full and lite:
`D:/rknn/bench/ring`) and the heavy teacher (`D:/rknn/bench/boks-20261215.heavy.teacher.npz`). The scripts (the TV's prompts,
the recorder started by any key of the remote, the plots, the bench that replays the recording through the reader and the
fight) are in `unity/captures/ring-20261215` (gitignored).

**What real boxing looks like to this camera**
- Nobody punches from the chin. Asked for straight punches at the TV, the hands set off before the belly (0.4-0.8 torso
  lengths under the shoulders) and swing **up and across** to face height, the whole body turning; they end 0.3-0.5 torso
  lengths past the middle, 0.2-0.45 over the shoulders. 0.25-0.4 s from setting off to all the way out; left-right as fast as
  they like = a punch every 0.48 s; strengths (by speed) mostly 0.3-1, the middle 0.5. The other hand hangs by the belly.
- A wrist "at the chin" is at the shoulders' height (the fist is above it), "at the chest" 0.1 torso lengths lower: the
  camera can't tell those two guards apart; "at the belly" is 0.47 lower.
- The world joints do show how far ahead a hand is: -0.5 torso lengths drawn back, 0.5-0.6 in a guard, 0.75-1 punched out.
  But a hand hanging at the waist flips 0.8 ahead within two samples while the body turns.
- The nose swings ±0.3 torso lengths as the body turns into a punch, the shoulders' middle only ±0.07: that is the anchor.
- Covering the face and dodging (±0.6 torso lengths, both hands together), the pose model loses the right hand to the hip for
  4-6 frames, sure of it.

**Why it didn't work**: not the seeing (it read 68 of the 72 real punches, with 73 others). (1) A glove stood still in every
sample in which its hand moved fast, and a ready-made punch played instead. (2) A punch was aimed by where its hand set off:
from the belly = a body punch or an uppercut, though it went to the face. (3) The strength was scaled by how close together the
gloves were: one hand punching with the other hanging = the weakest punch there is. (4) Hands at the chin were a chest guard.
(5) Punches asked for while a glove was coming home, or within half a second of being hit, were dropped. (2), (3) and (5) are
Wii's rules, right for a tilted remote and a canned punch, wrong for a hand.

**Now** (`RingReader`, `Fighter.Free`, `RingFight.Punch`; the computer keeps Wii's gloves and `Throw`)
- **A glove is its hand, all the time**, across, up and ahead, every frame on the camera's clock (~140-150 ms behind the real
  hand in all, ~85 of it the camera and the AI; half a centimetre a frame of trembling in a held guard). No arms are drawn: the
  gloves float, as a Mii's.
- **A punch is the hand rushing at the other boxer**: its speed toward a point ahead of the face at least 2.4 torso lengths a
  second (the speed ahead counts only up to 0.8 + what the picture shows, 1.6 for a hand held up in the guard: a jab straight
  at the TV hardly moves in the picture), the hand itself moving about its own shoulder, not down, not both hands alike; then
  it must come back before it punches again. It's seen ~0.13-0.16 s after it set off.
- The fight carries the glove ahead to the other (0.09-0.16 s) **while it goes on following the hand**: it lands where the
  hand goes. Drawn 0.9 to the face if the hand is higher than just under the shoulders, else to the body at its height; up and
  across first, ahead last, so that it doesn't run into gloves at the chest on its way to the face. The other leaning away
  after it was thrown = a miss.
- Every punch flies: no waiting for the glove to come home, both hands may be out at once, hit = only 8 frames without
  punching and a punch on its way goes on. Strength = the hand's speed alone, growing while it's on its way. The computer, hit by
  a person, can't punch for 16 frames (30 would be always).
- A person's glove stops what meets it whenever it isn't punching itself, also while the other one punches, and guards taller
  than it is (heights count half).
- A hand that jumps more than 0.6 torso lengths in a sample is waited out up to 0.24 s; coming back from one is no punch.

Kept from Wii: the damage by kind and how square it lands, the lone straight's half and the combo, the weaker hand, blocks as a
height match against the computer, stagger, knockdowns, the count, the rounds and judges, the computer.

**On the recording**: 70 of the 72 real punches read (lite 58; at 15 poses a second 67), 61 others in 115 s of boxing (hands
raised or swung forward, most of them weak; before 73); 21 of the scripted boxer's 22 jabs and swings from a proper guard
(`fake_sender --script box`). Replayed as a bout (it goes differently each time): Arta knocked out within
a minute or two, Genti after ~2 minutes with two or three knockdowns each, the Kampioni wins. Sent to the box over Wi-Fi
(`motion-service-py/replay.py`): 30.0 fps, no errors, 55 of 58 punches landed on Arta, two knockdowns. Simulated people now have the recording's speed, strength and
hanging hands (wins of 6):

| | Arta | Dritan | Mira | Genti | Lori | Kampioni |
|---|---|---|---|---|---|---|
| perfect, good | 6 | 6 | 6 | 6 | 6 | 6 |
| careful child | 6 | 6 | 6 | 4 | 6 | 0 |
| child | 6 | 6 | 0 | 0 | 0 | 0 |
| masher (nonstop, no defence) | 6 | 6 | 6 | 6 | 6 | 5 |
| turtle, standing still | 0 | 0 | 0 | 0 | 0 | 0 |

Not known yet: a real jab straight at the TV from a guard at the chin (the recorded person threw none; the scripted one's world
joints are cleaner than the pose model's), a child's punches, whether the other moves read as punches are felt as wrong.

## What makes it fun: hits, turns, openings (2026-12-15, night)

The user, after the free gloves: "this feels much better ... study again the boxing in the wii game, study again the recording
i did. try to match the movements, need to make the gameplay feel more fun and more responsive. you need to find what is it
about the mechanic and physics that make the game fun and what are we lacking. again the focus is only on the core system".

**Wii, measured again** (Dolphin, muted; `D:\WiiStudy\scripts4`: `react.py` the hit body's place frame by frame, `slow.py` the
game's time scale through hits of every size, `dodge2.py`, `first.py`; the code: 0x80311170 the hit's push, 0x80339F10, the
slow presets 0x8032CE6C):

- **A hit throws a real body.** The head, the torso and the whole boxer are rigid bodies on springs; a hit is an impulse at the
  point it met. A lone straight snaps the head back 2 dm in 5 frames (the heads stand 20 apart), the body 0.9; a one-two 2.5
  and 2.1; a hook throws the head 2.8 and the body 1.7 to its far side; the uppercut 2.8 up. The head swings back over ~45
  frames, the body over a second and a half. **The gloves fly too**: 1.5 dm up and 1.6 back after a straight, 3.4 aside after a
  hook, home in ~40 frames: that, with the 30 frames it can't punch, is the opening the next punch goes through. The punch that
  knocks down throws up to 4.5 times as far, by how rocked the boxer was.
- **Time slows by what you did.** Damage over 7 (a strong hook, an uppercut, the full second straight of a one-two): half speed,
  6 frames in, 20 held, 6 out. **A counter** (your punch landing while the other's is past half its way): **5 %** speed, 3 in, 25
  held, 8 out: the game all but stops for half a second. Nothing else slows it: not a lone straight however hard, not a block,
  not a dodge by itself. So the ladder of rewards is: touch, snap, slow, stop.
- A dodge is only worth something through the punch after it, and that counts as a counter only until the missed glove starts
  back (a lean at the right moment and a straight 1-16 frames later: a plain hit every time).
- A glove moves visibly 3-4 frames after the swing is recognised and is at the other after 8.

**The recording, looked at for the body** (`body.py`, `sweeps.py`, `Kinds.cs` in `unity/captures/ring-20261215`):

- Every punch turns the shoulders ±60°. Left to box as they like, the person throws **big swings**: the hand out to its own
  side at shoulder height, then right across the face; and between flurries brings both gloves to the face and **ducks deep**
  (the shoulders 0.7 torso lengths down, ~38 cm, twice in three seconds). A lean takes the shoulders 0.5-0.6 and the head 0.75
  aside in ~0.35 s.
- Their kinds are far apart as the punch is first seen (~0.14 s in): a hook's hand has just been > 0.7 torso lengths out
  (straights never over 0.62); an uppercut sets off from under -0.7, or shoots up at > 8 a second 60 ms later (nothing else
  does); a body punch goes straight in from low near the middle, where one at the face first swings out and up, and tops out at
  the shoulders' height (0.0) where a face punch goes to 0.25-0.35.
- A fifth of what had been read as punches was a hand coming **back** from the far side, another fifth the idle hand swung up a
  little while the other one punched.

**What Boks! lacked** (the build of that evening): every punch flew the same short straight way (36 % of the distance between
the boxers, Wii's 60), whatever the hand did; a body punch went to the face; a duck was drawn as leaning back; a hit moved the
other's head 12 cm for a blink and nothing else; time never slowed; a blocked punch cost nothing; and there were **no turns**:
the computer always had a hole and every hit stopped its punch (of 186 wind-ups 30 landed), so nonstop swinging beat everyone.

**Now**

*The person's body* (`RingReader`): the kinds as above (a punch that turns out to be an uppercut becomes one within the first
half of its way: `KindNow`, `RingFight.Press`), a real duck (`FighterInput.Down`, up to 0.42 m: a punch at the face goes over it,
one at the body doesn't), the shoulders' turn drawn. The way back and the idle hand are no punches, nor, while the body
dodges (the shoulders over 1.15 torso lengths a second: punching they stay under 0.95), anything but a hard swing: before, a
glove flew off by itself as the person leaned. A hand that vanishes from the guard to the hip is waited for half a second (the
pose model loses hands before the face). The camera losing the person for longer than 0.8 s stops the bout until they're back. The gloves are drawn at the
newest sample and the game runs at 60 frames a second: 110 ms behind the hand instead of 140 (as steady), and the TV shows each
frame sooner.

*Punches fly the way they're thrown* (`FreeAt`): a straight ahead, a hook out beside the head and in, an uppercut low and up
under the chin, a body punch at the hand's height. The boxers stand 1.2 m apart (0.8 before): a glove flies 60 % of it, in
0.09-0.2 s.

*Hits have weight* (`RingFight.Knock`, `Fighter.HeadOff/BodyOff/GlovesOff`): Wii's throw (a little more of it: no arms or faces to
tell it by), along the way the punch went; the thrown body is where it's drawn, so a next punch follows it, and gloves knocked
away stop nothing. Wii's slow moments (`SlowBig`, `SlowCounter`, `SlowDown` for a knockdown), at most one in 3 s. **The person's own
gloves and body never slow down**: they're theirs, and in a slow moment they're quick. A hit on the person kicks the view.

*Every guard has its hole* (`GuardShape`): gloves before the face stop straights (a hook goes round them, the body is open), at
the cheeks they stop hooks (a straight goes between them), low they stop body punches (the face is open); an uppercut gets
through all of them, as Wii's does. Arta keeps low, Dritan before his face, Mira at her cheeks, the others change every 3.5, 2.6
and 2 s. A punch into the gloves is often answered at once.

*Turns* (`RingCpu`): yours, while it sways behind its guard. Hit two to four times in a row it **closes up** for 0.6 s (only an
uppercut gets in) and then, or when Wii's mood takes it, it's **its turn**: one to three punches, each drawn back to the side and
held (Wii's tell, 0.15 s longer for the camera's lag), and only a big hit or a counter stops it then. Blocked or dodged, it's
**spent**: the gloves drop and it's wide open for 0.7-1.1 s. After its turn it leaves you 0.8-1.7 s; where it was last hit it keeps
its gloves for a while. A person's punch is a counter any time the computer's glove is on its way or coming home from a punch
that didn't land (a camera is too late for Wii's window).

*The ladder*: against a person the first boxer takes 1 / 0.8 and gives 0.5 times Wii's, the champion 1 / 1.75 and 1.5 (`Tough`,
`Hurts`; a person's punches 0.4 of Wii's health, their stagger 0.45: they land far more of them).

**On the recording** (at 60 frames a second): 69 of the 72 real punches read (lite 58), each kind as thrown (5 of 6 hooks, 6 of
6 uppercuts, 4 of 4 body punches, all the straights), 33 others instead of 61. Played through the real game beside the camera's
frames (`pair.py`): the swings, the follow-through to the far side, the guard and the ducks go together. Replayed as a bout (the
recorded person doesn't see this opponent, so never defends on purpose): Arta down two or three times in the two minutes, Genti
about even, the Kampioni ahead. On the box (the recording sent over Wi-Fi): 55-60 frames a second, no errors.

**Where a bout's time goes** (a good simulated person against Dritan): behind its guard 28 %, drawing back 22 %, open 15 %, closed
up 13 %, punching 12 %; slowed 11 %. **Balance** (wins of 6; minutes in brackets):

| | Arta | Dritan | Mira | Genti | Lori | Kampioni |
|---|---|---|---|---|---|---|
| perfect | 6 (0.8) | 6 (1.5) | 6 (1.7) | 6 (2.2) | 6 (2.4) | 6 (2.6) |
| good | 6 (2.0) | 6 (2.4) | 6 (3.2) | 6 (3.5) | 5 (3.7) | 6 (3.9) |
| careful child | 6 | 6 | 6 | 4 | 2 | 2 |
| child (hardly defends) | 6 | 6 | 0 | 0 | 0 | 0 |
| masher (nonstop, no defence) | 6 (1.5) | 6 (2.2) | 6 (2.6) | 5 | 1 | 0 |
| turtle, standing still | 0 | 0 | 0 | 0 | 0 | 0 |

Ours, not Wii's: the guards' shapes and their changes, closing up, the answers, the turns and the open moment after them, the
shrugged-off light hits, the duck, the longer counter window, the person's hands outside the slow moments, everything under
"The ladder". Not known yet: how all of it feels to a person (the slow moments' length, whether the tells and the open moment are
long enough with the camera's lag, whether a child's hook is wide enough to read as one).

## The punch's feel (2026-12-16)

The user, after playing the core: "create the basic effects that make the game feel fun: the gloves, impact, effects etc.
whatever you can find what the wii game used to increase the punch feel. no hard focus on graphics yet, just need to develop the
feel".

**How it was read**: boxing's own effect file (`box_common/Effect/sports_boxing.breff`, 120 emitters: `D:\WiiStudy\scripts4\breff.py`
prints how many particles, how long they live, how they start), the game run in Dolphin at 15 % speed, muted, every punch
scripted with `rig.py` and photographed frame by frame (`fxshots.py`, sheets in `D:\WiiStudy\dolphin\fx`), and its sound written to a
file while it stayed silent (`-C Dolphin.DSP.DumpAudio=True` with the null output), each punch thrown three times and measured:
loudness, rise, decay, where its energy lies (`sounds.py`, `soundlook.py`). Nothing of it is in the game; ours is drawn and
synthesised from scratch.

**What Wii does**

- **The gloves carry it.** Big, glossy and solid while the rest of your boxer is see-through; a thrown one turns its cuff to you and
  leaves a wisp in its colour behind it, each piece of it gone after 7-8 frames.
- **A hit is a burst in the colour of the boxer it lands on** (red on him, blue on you), over the face but behind the glove:
  one jagged star, 5 / 6 / 8 streaks and 4 / 14 / 15 sparks with a halo by size, **all gone in 7-8 frames**. A light straight's is
  under a head wide, a full straight's a head, a hook's three heads; a big one adds a ripple of bent air (16 frames). In a slow
  moment the bits hang in the air.
- **The head turns away**, ~50 degrees for a straight, ~70 and over onto its side for a hook, up for an uppercut, the face
  wincing. ~10 drops of sweat fly off it for 40 frames: the longest-lived thing of all, long after the flash.
- **A block is another language**: a pale green ring that pops out with ten little dashes, 7 frames. Never red, never a star.
- **Being hit is a screen effect**: orange lines in from all edges, drawing back over 24 frames (they reach further in for a
  strong one); your see-through boxer turns **solid** for ~0.6 s and is thrown aside; the view rolls 10-15 degrees and comes back.
  Nothing like it happens for your own hits: his head tells those.
- **The sounds** (there is no music): a swish 40-60 ms after the swing, quiet (-20 dB), its middle 0.5-2.5 kHz. A small hit is a
  bright **slap** (60 % of its energy at 2.5-6 kHz, as loud as the swish). A big one is **10 dB louder**: two thirds of it under 120
  Hz, a fifth in a crack at 2.5-6 kHz, and an echo every ~50 ms for 0.2 s. A block is a dry thud (up in 15 ms, 8 dB down 80 ms
  later), a body blow a dull 300-800 Hz one. Every one exists a second time for slow motion. The crowd murmurs at -35 dB and
  reacts to the size of the hit.

**What Boks! had**: none of it. A punch landed and the bar went down.

**Now** (`RingFeel` the numbers, `RingFx` the effects, `RingBoxer` the boxers as drawn, `RingSounds`, `RingShapes`;
`tools/music/ring_sfx.py` the sounds): all of the above, at Wii's counts and times, sized by eye against the photographs.

- Gloves with a thumb and a white cuff, pointing along the forearm they'd be on, drawn out as they fly, **flattened on what they
  hit** and wobbling back; a wisp behind every fast one.
- The burst, streaks, sparks, sweat; a counter's is gold (Wii has a yellow set too; a bout wasn't seen using it) and a knockdown has the
  biggest; a thin ring with the big ones. They age in the bout's time: a counter's sparks and sweat stand still in the air
  round the turned face for half a second, while the flash clears in front of it.
- Faces: two eyes, brows, a mouth, that wince; the head squashes and turns. **His gloves are knocked apart** by a clean hit on the
  head (`Fighter.GlovesApart`, up to 0.2 m each): you see the face you hit, and it's open for the next one (Wii's fly 1.5-3.4 dm).
- The block's green ring. The lines, the solid boxer, the roll and a kick of the view when you're hit.
- Ours: stars round a head that's rocked (from 0.7 stagger: the next knockdown is nearly a knockout; Wii bends the air round it),
  ghosts of your head as you slip a punch and its rush past your ear, dust and a thud as someone lands on the mat, the view in a
  little closer during a slow moment, and what a hit took hanging white on the gauge.
- 17 sounds shaped to those measurements, with their octaves up (a TV hardly plays 60 Hz), everything lower in a slow moment, a
  bell, and a crowd that warms up with every clean hit, gasps at the big ones and roars at a knockdown. The menu's music stops.

Checked picture by picture (`RingGameTests.TheFeel_OfEveryHit_PictureByPicture`: ten kinds of hit and a dodge, a sixtieth of a second
each, into `unity/captures/ring_feel`; `unity/captures/ring-20261215/strip.py <name>` makes a sheet to lay beside Wii's).

On the box (the recording sent over Wi-Fi, the NPU loaded like two people): 57-58 frames a second, the effects ~0.5 ms of the main
thread; filmed there (`screenrecord`), they look as on the PC. Balance with the gloves knocked apart: unchanged but for a careful
child's last two opponents (wins of 6: 1 and 0 instead of 2 and 2). Not known yet: how it feels and sounds to a person.

## Six punches, read as they're thrown (2026-12-17)

The user, after playing the effects build: "the swings are not registering, everything looks like punch to the face. upper
cuts, swings (at the head and at the stomach/body area), straight shots need work. also the ai is not correctly tracking the
hands and sometimes it counts as a punch because the ai keeps jittering". (Their session itself was gone: the box's log rolls
over within ten minutes. Boks! now keeps `ring-punches.txt` beside its saves: each punch as read and what came of it, text
only.) So back to the recording of 2026-12-15, this time with each of its 79 punches labelled by kind **and** height, the
free boxing at its end judged by eye on the camera's frames (`unity/captures/ring-20261217`: `truth2.txt`, `read.sh` scores the
reader, `fake.sh` counts punches read while the heavy model's hand hardly moved, `frames.py` cuts the camera's frames).

**What was wrong**
- **Real punches aren't boxes.** Asked to box "as in Wii Sports", the user mostly throws swings: elbow out, fist round from the
  side, the hand 0.55-0.7 torso lengths out (asked for hooks: 0.7-1.1; their straights: 0.35-0.63, they come round a little
  too). Only from 0.7 was it a hook, so nearly all were straights, and every one was then pulled 0.92 of the way to the face.
- **A fast swing was thrown away.** It crosses up to a torso length between two pictures (98.1 s: 1.0 out, then 0.08); any step
  over 0.6 was taken for the pose model's mistake and the glove frozen for 0.24 s.
- **Nobody could swing or uppercut at the body**: a swing went to the head, an uppercut under the chin, always.
- **False punches**: of the 23 extra ones nine were the idle hand, hidden behind the turned body, jumping in one picture between
  samples **the pose model itself marked unsure** (visibility 0.2-0.6). The reader only asked for 0.3.

**Now**
- **The shape of a punch** (`PunchShape`: kind, at the body, how far round 0..1), told as it's first seen and again with every
  picture for the first 0.65 of its way (`RingReader.Now`, `RingFight.Press`); the glove bends to it without a jump. *Round*:
  how far out at its side the hand was within 0.45 s, 0.42 → 0.74; from 0.64 a swing; a straight bends with it too, up to 0.4
  of a swing. *Uppercut*: from under the belly (-0.66) rising, or from lower than -0.35 near the middle shooting up at 5.5
  torso lengths a second, more up than across or ahead. *Height*: a punch goes as high as its hand does. Straights: low near
  the middle, or down and ahead from a guard = the body, at the head after all once the hand is over 0.06; swings by the height
  they come round at; uppercuts under the chin if the hand gets over -0.05 or shoots up at 6.5, else into the belly.
- **The ways** (`FreeAt`): a swing goes out beside the head or the ribs (0.33-0.5 m, as wide as the hand came) and in; an
  uppercut dips low and comes up; each **goes on past** what it hits (`Follow`: a swing 0.34 m across, an uppercut 0.34 up, half
  of it at the body; a blocked one bounces back). Swings and uppercuts take 1.5 times a straight's time (0.15-0.23 s; Wii's
  take twice). A person's glove may be drawn 0.62 m aside (0.42), so drawing back shows. Drawn: the glove points across or up
  along its way, a longer and wider trail, the body bends sideways from a swing at the ribs, folds over a straight, is lifted by
  an uppercut.
- **Sure or not**: a punch needs the model sure of the hand now (0.6) and a picture before (0.5); an unsure hand that steps more
  than 0.22 waits; a hand at rest that springs 0.34 in one picture must be seen there again. A bigger step than 0.6 is the hand if
  the model is sure (0.75, and was within 0.11 s) and it comes in from its side or shoots up from low. Within 0.2 s of the
  other hand's punch a hand must rush at 3.6 (it swings along with the body).
- From the guard **down at the belly** counts: ahead faster than down, ending low near the middle.

| on the recording (full model) | before | now |
|---|---|---|
| real punches read | 76 of 79 | 76 of 79 |
| read as another kind / at the wrong height | 4 (all swings) / 1 | 4 (one swing) / 1 |
| false punches (some are real moves nobody labelled) | 23 | 13 |
| read while the hand hardly moved, a minute (this, the routine, the spells) | 2.1, 0.8, 0 | 0.7, 0.8, 0 |
| swings read as swings (all / in the free boxing) | 9 of 13 / 4 of 7 | 12 of 13 / 6 of 7 |

On the box (2026-12-17 ~12:05 its time) with the recording sent over Wi-Fi: 88 punches read, each flying its way, 55-58 fps, the
pose AI 30 a second, no errors. Its punch list showed an uppercut at the chin landing on the belly of a boxer thrown back a
moment before (the glove went straight for the head, now further than the belly): it goes up close before the belly first
(`RingFreeHandsTests.AnUppercutAtTheChin_...`).

The **lite** pose model is far worse at this (58 of 79, 32 false): Boks! must keep the full one. Not recorded yet, so only
checked on simulated hands (`RingReaderTests.TheSixPunches_...`): swings and uppercuts at the body, straights down from a chin
guard. A second recording with all six prompted is the next thing to tune on.

## Swings by their two ends, one punch once, and the King (2026-12-17, afternoon)

The user, after the six punches: "some left swings are not registering, sometimes 2 shots consecutively are being registered. make a
very difficult npc as well for me to test against". This time `ring-punches.txt` had their bout (54 punches in 113 s against Arta;
kept in `unity/captures/ring-20261217/play1`).

**Two from one.** 13 of the 54 were a punch the hand never made, 0.1-0.4 s after a real one: 8 set off from **across the body**,
where a swing ends (a right at -0.38, a left at +0.42), 4 from **over the head**, where an uppercut ends, one was the idle hand held
still at the chin. In none of them does the hand go anywhere in the picture: the pose model's *depth* flickers there (8 torso
lengths a second). Now no punch sets off from across its own middle or from over the head, nor within 0.25 s of the same hand's
last one; a hand still on its way across isn't "back"; and within 0.4 s of the other hand's punch a hand must have moved 0.15 in
the picture.

**Missing swings.** Left ones were read late (first seen at -0.16, -0.31, -0.33, past the middle) or not at all. The list didn't say why,
so the labelled recording was made harder (`stress.sh`: 1.3 times as fast, 1.3 times as wide, half of the fast pictures blurred: the
model unsure, the wrist slid toward its elbow). There it is: a swing goes by in three or four pictures, and one blurred in the
middle was taken for a mistake; the next sure one then counted as "just back from a jump" and nothing was a punch for 0.12 s. Now a
swing (and an uppercut) is also told **by its two ends** (`RingReader.CameThrough`): surely far out at its side (0.55), and within
0.3 s surely 0.5 further in, at 3.2 torso lengths a second or more, the other hand not doing the same; whatever is in between.

| swings read, left / right | before | now |
|---|---|---|
| as recorded | 9 of 9 / 12 of 12 | the same |
| half the fast pictures blurred | 40 of 54 / 62 of 72 | 48 / 70 |
| blurred, 1.3 times as fast and as wide | 32 of 54 / 38 of 72 | 48 / 63 |

(Uppercuts there 13 of 24 / 18 of 36 → 16 / 26.) The extra punches stayed as they were (11 as recorded). The list now also says
which rushes were **no** punch and why ("unsure", "not back yet", "dodging", "both hands", ...): `RingReader.NearMisses`.

**The King** ("Mbreti", the seventh; `CpuStyle.Reads` and its neighbours are 0 for the six of Wii's ladder). Wii's never react to a punch on its
way and never look at you; he does, 0.17 s late and only at what you show:
- a hand drawn out wide is a swing coming: his gloves go to his cheeks (or ribs, `GuardShape.Ribs`, new: what stops a swing at the
  body), or he ducks under it. **Draw back wide and go straight** and the middle is open;
- his guard follows what you throw most, and goes where you just hit him: the same punch twice rarely lands;
- he punches where your gloves aren't, one to five a turn, right behind your misses and blocked punches, with the other glove up
  (`Fighter.KeepsGuard`; Wii's drop the whole guard), weaves in, rests little, is hard to shake;
- still fair: every first punch of his own accord mostly drawn back (0.42 s), open for ~0.5 s when one comes to nothing.
Against simulated people (24 bouts each): perfect 24, good 0, careful child, child, masher 0. Against the user's own recorded punches (6
bouts): half of them land (Arta: nine in ten), and he wins each in about a minute.
**← → on the remote** choose whom to box (the box had no way to; it remembers), keys 1-7.

**Punching at a bout that's over.** After their win on points the user threw 13 more punches into nothing: the screen said so only in
small letters and waited for OK on the remote. The result now stays on the screen, and two punches (0.4 or harder within 2 s) start
the next bout, against the next opponent after a win.

## A punch as hard as it's thrown, and none lost (2026-12-17, evening)

The user, after the King's build: "good job ... there are some movements not being translated that well into punches". Their two
bouts against him were in the punch list (228 punches read, 182 fast hands refused: `unity/captures/ring-20261217/play2/FINDINGS.md`;
the pose AI was healthy: 30 poses a second, nothing skipped). Tools and numbers of this round: `unity/captures/ring-20261217/moves`. (Five more bouts on that build, found on the box before the new one went on,
`play3`: the same faults, 40 of 113 read punches did nothing.)

**Every punch was a full-strength one.** A hand's quickest speed was never forgotten, so after one hard punch every later one of that
hand was as hard (172 of 228). And the speed it took was the wrong one: the hand's speed *toward the other boxer* hardly follows
how fast the hand really goes (correlation 0.19 with the heavy pose model's hand on the labelled recording; the hand's own speed 0.69).
Now each punch has its own strength: the hand's own speed, across, up and ahead (ahead at most 3 torso lengths a second, 6 from the
guard, where a jab at the TV is nearly all ahead), on a scale for each kind, since a swing or an uppercut crosses two or three times as much
of the picture as a straight: straights 3.2 -> 6.6 torso lengths a second, swings 4 -> 14, uppercuts 4 -> 16, from a tap (0.12) to 1.
On the recording: a tenth of the punches under 0.22, half under 0.51, a tenth over 0.9. A punch is as hard as its hand has shown by the time its glove
lands (0.1-0.17 s after it's seen): for swings and uppercuts that follows the heavy model's hand well (0.71-0.86), for straights loosely (0.3), and
waiting longer wouldn't help them (0.38 at best).

**What strength is worth** (`RingRules`, `RingFeel`, `RingSounds`): a hit throws the head 4 cm + 1.6 a point of damage (7 + 1.2 before):
a tap 4-6 cm, a normal swing 13, a full one 23; bursts, sparks and shake grow within each size of hit too; a tap is a light high pat, the
hardest the loudest and lowest. A free glove's way takes 0.12 s at the weakest (0.15 before: punches are first seen light, and a soft one
mustn't come late); since 2026-12-21 0.095-0.08 s, a swing 1.4 times that: the picture itself is another 0.11-0.17 s on its way to the TV).

**A read punch always answers** (49 of 228 did nothing on the screen). Thrown while the person is being hit (0.13 s), it's held
and goes when that's over, with what the hand has shown meanwhile (`Glove.Held`); the wait is the person's own time, so a slow moment
no longer stretches it. While someone is down, between the rounds and after the end the glove still flies, stops short of one who stands
there and counts for nothing (`Glove.Air`, `FightEvent.Idle`). A knockdown's own punch goes on through, and the bell doesn't snap a
person's gloves home.

**Refused: a doubtful punch is a light one** (`RingReader.Strike`). Yes or no made every rule a choice between lost punches and phantoms. A
hand the model is sure of that really went somewhere in the picture (0.25 torso lengths, also about its own shoulder) now throws a punch of at
most 0.22 where a rule says "probably nothing", and a full one as soon as it has gone 0.5:
- *from across its own middle*: people hold a hand there, or stand side on (four left ones within two seconds, the last left punch nine
  seconds before). A hand coming home goes sideways or down; one that goes up is a punch, also outward once its last one is a second ago.
- *while the body moves* ("dodging": the recording was prompted one move at a time, a fight isn't), and *slowly* (down to 1.8).

**Doubles and depth**: a swing's drawing back counts only for that swing (`WidestOf` from when the hand came back); within half a second
the same hand must go out again in the picture, not only in the depth. A hand the picture shows before the body but the depth puts behind
the hips has usually flipped there, and is then back where it was: nothing. (Making such depths possible instead, by moving the hand
forward, showed every punch ~25 ms later: not done.) But in two of the seven bouts the hands sat at a negative depth all the time, and
jabs came from there: one that does *not* come back to where it was is a doubtful punch, so light, and full once it has gone 0.5 ahead.
**Straight at the TV from a guard** a hand hardly moves in the picture: a jab that goes 0.4 ahead in the depth counts now, and so does
the second hand of a quick one-two (every second punch of the scripted boxer's flurry was "with the other's"). **Both hands brought up into the guard** were two punches, in every version
so far: they're compared by where both went now, not by their noisy speeds at one moment.

**Uppercuts from the hips.** This person lets the hands hang between punches, and whatever set off under -0.66 rising was an uppercut for good.
The labelled punches tell them apart, but only two pictures after they're seen: by then uppercuts have risen 1.4-2.9 times as far as they
went ahead, straights from low 0.4-0.8 times. 22 of the 52 "uppercuts at the body" in their bouts were already going ahead more than up.
So an uppercut that goes ahead becomes a straight on its way (`GoesAhead`); all seven labelled uppercuts stay uppercuts. (That those 22
*were meant* as straights is likely, not proven.)

| | before | now |
|---|---|---|
| labelled punches read, of 79 | 76 | 77 |
| the right kind / height | 72 / 70 | 74 / 71 |
| false ones, median strength | 13, 1.00 | 13, 0.38 |
| the same hand twice by mistake | 3 | 1 |
| swings read with half the fast pictures blurred, left / right | 48 of 54 / 70 of 72 | 50 / 70 |
| the scripted boxer's flurry from a chin guard | 3 of 6 | 6 of 6 |
| **a simulated fight** (`Free.cs`): a hand held across the middle punches up from there | 16 % read | 90 % |
| punching while stepping aside | 73 % | 98 % |
| a jab at the TV from the chin | 74 % | 78 % |
| a straight at the body from the hips read as one | 4 % | 96 % |
| a soft punch after a hard one of the same hand: its strength | 0.92 | 0.45 |
| both hands up to the chin, phantom punches in 100 | 130 | 25 |

Tried and left out: punches of both hands going only roughly alike as light ones (real swings went light), a light punch for a blurred hand
that went far (never fires on any recording: no evidence, though "unsure" was the commonest refusal of the five later bouts: the pose log
will tell), a shorter travel from the guard (one more punch, one more phantom).

**The balance with true strengths.** Simulated people always had true strengths (0.35-0.7), so the table held; the person in front of the
camera got weaker. A person's punches take 0.55 of Wii's health (0.4), the upper ladder takes that much more (`Tough` 0.8 .. 2.7, the King
2.8): the recorded punches knock Arta out in 107 s (119 with every punch a full one). Wins of 6:

| | Arta | Dritan | Mira | Genti | Lori | Kampioni | Mbreti |
|---|---|---|---|---|---|---|---|
| perfect | 6 | 6 | 6 | 6 | 6 | 6 | 6 |
| good | 6 | 6 | 6 | 6 | 6 | 6 | 1 |
| careful child | 6 | 6 | 6 | 5 | 0 | 0 | 0 |
| child | 6 | 6 | 1 | 0 | 0 | 0 | 0 |
| masher | 6 | 6 | 6 | 6 | 4 | 0 | 0 |
| turtle, still | 0 | 0 | 0 | 0 | 0 | 0 | 0 |

**The punch list** (`ring-punches.txt`) now starts every line with the bout's seconds and has the rounds, both boxers' knockdowns, why a read
punch was held or flew in the air, and where the hand went in the 0.3 s after (`went (x,y,z) ...: what it became, how hard`).
**The pose log** (`RingPoses`): the numbers the camera AI gave for a bout (nose, shoulders, elbows, wrists, hips, how sure, when; never a
picture), one file a bout in the protocol's format, the newest 12, each at most 5 MB, written by another thread. **Off unless a file
`ring-poses.on` lies beside the game's saves**: it's on the developer's box since the user said yes to it (2026-12-17: "Yes, save them"); no
other box has it. `moves/pull.sh` fetches list and logs into `unity/captures/ring-poses` (gitignored) and plays each bout through the
reader (`RING_SET=Field=value,...` tries other numbers on the very bout somebody complained about): checked on the box with the recording sent
over Wi-Fi, 88 punches read there and the same 88, each of the same kind, from its log.

## How it looks (2026-12-17, night)

The user: "lets on the graphics on the box game. i dont want to take anything at all from superboks. i want to first build from the wii
games box. mimic their graphics, then on another session we will adapt to my style. at first i want a baseline ... heavily
stylized, not heavy on the box, not ai like, less is more design, no useless texts. study the wii game very closely because
they have great design."

**How it was read**: the boxing models, textures and light files of the disc parsed (`D:\WiiStudy\scripts7`: `brres.py` lists a
`.brres`' models, triangles, materials and textures, `geo.py` their sizes), the game run in Dolphin, muted, every moment
photographed with the camera's place read from memory (`cams.py`, `where.py`, `down.py`, `win.py`; pictures in
`D:\WiiStudy\dolphin\look`). Nothing of Nintendo's is in the game: every model, face, letter and picture is made by our own scripts.

### What makes Wii's look

- **No lights at all.** Every shiny thing reads one 64 x 64 picture of a ball by which way its surface faces the eye: black, one
  big soft lamp high up, five small ones in an arc round it, a soft grey band low down: the arena's spotlights and the bright
  canvas, mirrored. The same trick gives skin and hair their soft sheen. One texture read a pixel, and it's what makes the
  gloves look like wet leather.
- **The hall's light is painted.** The canvas is a pale blue, nearly white in its middle (#DDF0F7), falling to #7CA8B7 at the far
  ropes and #3F7283 in the corners, with a soft dark band under the ropes. The stands fall from light grey to black within three
  rows. So the eye has one bright thing, and the boxers stand before darkness.
- **Little geometry**: the ring 338 triangles, a corner 1042, the gloves ~900 each, the hall 11.8 thousand, the people 6 to 32
  thousand by distance.
- **The people are the players**: a cone, a big head with a painted face, two round hands in the air, half as big again as the boxers,
  few, in plain strong colours, each row darker.
- **The boxers**: 1.46 m tall, a third of it the head; a plain cone for a body, flared shorts with a white band and stripe, thin legs in
  big white shoes, no arms, gloves 0.28 m wide and 0.43 long (the head 0.4).
- **The camera is a long lens, low**: 30 degrees high, 1.3 m up, 2.35 m behind the person (who stands 1.98 m from the other), looking 9
  degrees down. The other's head is *behind* yours in the picture: that's why yours is see-through (one clear shape, its
  highlights at full strength, the gloves solid). They box on your side of the ring's middle, so there's a whole empty ring behind him.
- **A knockdown**: the camera rises slowly over the two (to 3.2 m, 35 degrees down) as the count goes on. **The winner**: from
  very low (0.27 m, 45 degrees wide, looking up), under the roof's lamps, the loser small in his corner; paper in blue and silver.
- **The screen says almost nothing**: two names with a face low in the corners, a scoreboard like a wrist watch in the middle (three
  discs for the rounds, the time in orange lamps). **Health isn't there**: a pie of ten pieces appears beside a boxer when it's hit, for two
  seconds. Words only as letters of fire in the middle: Fight, Down, 1 .. 10, KO. No music, no meters, no tips.

### What Boks! does with it

Built as code: `art/ring` (Blender, headless; `art/ring/run.sh --boxers --arena --portraits --preview --export`; previews in
`art/ring/previews`, worked out with the game's own sums) and `tools/ring` (`light.py` the light ball, `faces.py` the painted faces,
`hud.py` the screen's sheet and `RingSheet.cs`). In Unity: `RingStage` (where the rules' places are drawn), `RingBoxer`, `RingLooks`,
`RingArena`, `RingHud`, `RingFx`; shaders `Tundu/RingShine` (the light ball: boxers, gloves, posts, ropes), `Tundu/RingHall` (painted
light, the people hopping as they get worked up), `Tundu/RingDepth` (before the see-through boxer), `Tundu/RingFx`.

- **The rules didn't change.** They box 1.2 m apart with heads the size of a fist; since nobody has arms, the way between them can be
  drawn longer than it is (`RingStage`: 1.65 times ahead, 1.5 across): a glove that meets a head in the rules meets it on the screen, at
  Wii's distance and sizes. The computer's raised gloves are drawn 10 cm lower, so that its eyes look over them, and two gloves
  side by side push each other apart.
- **Our own people**: you (short dark hair, green shorts), Arta (long hair), Dritan (a parting), Mira (a tail), Genti (curls), Lori
  (red spikes), Kampioni (slick hair, a beard), Mbreti (bald, a crown, a moustache). Four painted faces each: looking, blinking, hurt, glad.
- **Our name** where Wii's is: on the canvas, the pads, the hall's screens (shapes, not pictures: sharp however near).
- The burst of a hit: a crown of many thin rays, white to red, its middle clear so the face it hit shows; streaky trails.
- The two before each bout ("VS", 2.7 s, OK skips it), the winner's picture after it: the result on a band, then who is next
  with ‹ › and two gloves knocking together (two punches = the next bout).
- Words: `Boks!`, `Rrëzim!`, `K.O.`, `FITOVE!`, `HUMBE`, `BARAZIM`, `Kthehu para kamerës`, the names. Nothing else. Letters: Inter (OFL, it
  comes with Blender), painted into the sheet: the game has no font of its own.
- H (PerfLab `hud=full`) still shows what the camera reads, and the skeleton then.

Left out of the baseline: Wii's replay of the knockout, its blur of what's far, the training's cards, a menu.

## The full game (2026-12-25)

The user: "i want to make the new box game into a full game. what i like about it is everything. the mechanics physics and the character setup. but ... it
literally looks like it [Wii] at the moment. so i want to update only the graphics to match more our system, dont make it ai looking ... main thing is that it
should have a boss system where you fight from easiest to hardest x amount of enemies. enemies should not be very unique to each other, should be easy for me to
change by hand each of them. also most important here is the multiplayer and it should be very performant". The rules, the reader, the computer's mind and how a
punch feels are as above; what is new round them:

**The ladder** (`RingRoster.Opponents`, `RingProgress`, engine-free). Twelve, weakest first, four in each of three places, the last of each four its boss with a
belt: the club (Arta, Beni, Mira, **Dritan**), the square by the sea (Sara, Genti, Lori, **Goni**), the big night (Elira, Toni, Kampioni, **Mbreti**). One line
each in the code: a name, how good (0..1 on Wii's ladder), their guards, a few habits. Whoever is beaten opens the next. Three stars each: won, by a knockout,
never down. Somebody who keeps losing to one of them is told nothing: that one takes 14 % less to wear down and hits 16 % softer each time, to 0.4 / 0.35 at
the most, until beaten. Simulated people (24 bouts each; bouts needed for the whole ladder): perfect 12, good 14, a careful child 22, a child 41.

**Two people** (`RingSeries`; chosen with the remote on the title, never because two are seen; each their side of the room, `PlayerSlots`). Each behind their own
see-through boxer in their half of the screen, the other before them; the same free gloves, no computer. Two persons' punches meet other rules than one against
the computer only where a bout would otherwise be over in half a minute or never (`RingRules`, the People numbers): two alike box 3-4 minutes, 11-19 of 32 bouts
each. Whoever is behind in the series wears down 7 % less and hits 7 % harder for every bout of the difference (to seven): a parent and a child come closer, two alike
never notice. Nobody wins by hanging back. One steps away = it waits for them, a small person steps in between two arrows in their half. The next bout: both go on
punching, or OK.
The camera's AI gives each ~15 poses a second then (its runs are shared). Replayed on the labelled recording at half the rate the reader still finds 74-75 of
the 79 punches (77 at 30), with the full model; the lite one is worse at any rate, so full stays.

**The first bouts teach themselves** (`RingLessons`): a small white person beside the ring shows one move until it's done (punch four times, the gloves before the
face, out of the way); later only when four punches in a row were stopped, the one that gets past that guard. No words.

**The look** is the other games' (Vrapo!, Vishu!, Volejboll!, Iks!): soft light worked out by Cycles, plain colours, few pieces.
- *The boxers* are **`art/boks/boxers.blend`**, the user's to change by hand (`art/boks/README.md`): one body, fourteen heads of hair and colours. `export.py`
  thins them (5.0-5.4 k triangles; their gloves 2.3 k more; a plain shape for the shadow). In the game a boxer is three meshes moved by bone matrices in the
  shader (`RingFigure`, `RingBody.shader`): no skinning, no animator; the light is a small picture of a ball for each side one looks from, taken from the place itself
  (`boks_<place>_light.png`); the shadow is the plain shape laid flat (`RingShade`).
- *The places* are code (`places.py`, `scenes.py`), all their light baked (`bake.py`): the big flat things in one 2048 picture, everything else in the
  corners' colours: a pixel is one read. People who watch sway and hop with what happens (`_PEOPLE`), nobody animates them. The two sides of the ring one looks over from
  behind are left out of that camera's picture by layers.
- *The screen* (`RingHud`, `tools/boks/hud.py`: one sheet, one draw): two health bars with the faces, the clock with three dots for the rounds; the title with the ladder;
  words only where they're the moment (Boks!, Rrëzim!, 1-10, Fitove! ...). A hit's star is flat, its points fly on as short rays.
- *Sound*: the punches' as before; the title's song "Rruga për te Brezi", two short tunes for a win and a belt (`tools/music/ring_songs.py`). Bouts have none.
- The Wii-like first look: `D:\Backups\boks-wii-look-2026-12-25`, git up to bbcd27f.

**Pace**: 0.7 of the screen, 60 frames, four samples an edge (PerfLab `msaa=1|2|4`); the split screen 0.6, and a split bout that can't keep 60 runs at an even 30 until it's over
(`RingGame.KeepPace`); the title rests at 10 with nobody there. PerfLab: `autoplay=1` (goes up the ladder by itself, nothing kept), `opponent=0-11`, `mode=versus`, `msaa=`.
