# Knife & Gun-Feel Research

Status (2026-12-10): **Reference video download failed for all four clips.** yt-dlp 2026.12.06 + ffmpeg 9.1 (winget Gyan.FFmpeg) were installed fine, but Bilibili's CDN returned HTTP 403 / 567 on every media stream (metadata and format lists worked; 720p AVC/HEVC/AV1 streams were listed). A retry using yt-dlp browser impersonation (curl_cffi) was **blocked by the permission system** and was not pursued; no cookies/login were used. `docs/ref/` exists (empty) and is in `.gitignore`.

> **SUPERSEDED (2026-12-10):** the owner later saved the clips manually. The measured timelines are in **"## 视频逐帧分析"** at the end of this file. Where they disagree with the estimated sections 1-4 below, use the measured values.

So **no frame extraction or contact sheets were made**, and the per-knife timelines below are **not measured from the reference clips**. They're starting values based on how the usual FPS knife archetypes (CS-style karambit/butterfly, dual daggers, throwing axe) generally move. Replace them with measured values once the clips are available (see "Re-run" at bottom).

Conventions: times in ms at 60 fps sampling; wrist angles relative to the neutral grip. Flex = palm-ward, Ext = back-of-hand-ward, RD/UD = radial/ulnar deviation, Pro/Sup = pronation/supination. "Screen region" is for a 16:9 viewmodel at roughly 68-74 deg horizontal FOV.

---

## 1. Karambit (爪子刀)

**Idle hold.** Reverse grip, index finger through the ring. Blade curves down and forward with the edge facing inward toward screen center. Hand sits in the lower-right, about x 62-88% and y 60-100%; the blade tip reaches about x 60%, y 62%. Wrist at about 10 deg Ext, 5 deg UD, 20 deg Pro. Middle, ring and little fingers wrap the handle; the thumb rests on the spine or pommel. Add an idle breathing bob of ±0.4 cm at 0.25 Hz, plus a ±1.5 deg roll.

**Equip (about 600-750 ms).**
- 0-150: hand rises from below the frame, blade hidden.
- 150-400: one full forward spin around the index-finger ring. The pivot is the ring centre and the axis is roughly the finger axis, pointing left-right. Angular speed peaks at about 1800 deg/s and the motion blur is visible.
- 400-550: the handle slaps back into the palm. Overshoot by 8-12 deg, then damp out (critically damped, about 120 ms).
- 550-700: settle to idle.
The sound cue lands on the catch, not on the spin.

**Light slash (about 450 ms total, chainable from about 300 ms).**
- Anticipation 0-60: small cock to the right, 10 deg Ext, 10 deg RD.
- Acceleration 60-110: horizontal right-to-left hook. Forearm pronates by about 40 deg and the wrist goes to 20 deg Flex and UD.
- Contact window about 100-130.
- Follow-through 130-220: blade crosses screen centre to about x 35%.
- Recovery 220-450: ease-out back to idle.
Alternate swings should mirror: the second swing is a backhand from left to right.

**Heavy (about 900-1000 ms).**
- Anticipation 0-200: the arm pulls back and up and the blade rises toward the upper right. 25 deg Ext, 30 deg Sup.
- Acceleration 200-300: a downward diagonal rip from upper right to lower left.
- Contact window about 280-320.
- Follow-through 320-500: the hand exits the screen at the lower left.
- Recovery 500-950.

**Inspect (about 3-4 s).** Signature move: the karambit spins around the index-finger ring 1-2 times.
- 0-500: bring the blade to the centre-right and rotate it 60-90 deg to show the flat (supinate).
- 500-1300: a pair of ring spins at about 900 deg/s, with a visible pause each time it lands.
- 1300-2200: a slow "admire" roll of the wrist from Pro to Sup (about 70 deg) with a slight tilt toward the camera.
- 2200-3200: a final flick spin, then return to idle.
Let a re-press restart the inspect from the spin phase. Players like inspects they can chain.

## 2. Butterfly knife / Balisong (蝴蝶刀)

**Idle hold.** Closed or open in a hammer grip. Open is more common for "ready" poses. Hand in the lower-right, about x 60-88%. The blade points up and forward toward about x 58%, y 45%. The two handles are together, the latch handle is on the outside, and the thumb sits on the handle seam. Wrist at 0-5 deg Ext and 15 deg Pro.

**Pivots.** Each handle rotates about its own pin at the blade tang. The pins are about 6-8 mm apart. For a "flip", the blade plus one handle swings 180 deg about one pin while the hand holds the other handle. For a "twirl", the whole knife spins about the finger gap between the index and middle fingers.

**Equip (about 900-1100 ms).** This is the signature open.
- 0-150: the closed knife rises.
- 150-350: flip 1. The bite handle swings about its pin, 180 deg in about 120 ms.
- 350-550: flip 2 the other way, with a wrist snap of 20 deg UD to RD.
- 550-800: an optional aerial or twirl about the index/middle gap.
- 800-1000: the handles snap together into the hammer grip. Use a hard stop with 3-5 deg overshoot and a metallic clack on the close.

**Light slash (about 400-450 ms).** Fast diagonal stabs or slashes with very small anticipation (about 40 ms). Contact about 90-120. Wrist motion: Ext then Flex over about 35 deg with Pro +30. The handles stay locked during attacks.

**Heavy (about 900 ms).** An overhand stab.
- 0-220: wind back with the blade raised, 30 deg Ext.
- 220-320: drive forward and down.
- Contact about 300-330.
- Follow-through 330-480.
- Recovery to 900.

**Inspect (about 4-5 s, loopable).** The selling point is that players can loop the flips indefinitely by re-pressing.
- 0-600: open the knife and show the blade flat.
- 600-2600: a cycle of 3-4 flips alternating between pins, each about 250 ms. Leave about 100 ms of hang between flips. The wrist oscillates ±25 deg in RD/UD.
- 2600-3600: a close-open "zipper", then a twirl.
- 3600-4500: return to idle.
Make the flip loop a separate state that can be re-entered at the 600 ms mark.

## 3. Dual daggers (双刀)

**Idle hold.** Both hands are on screen in a reverse grip. Left hand in the lower-left, about x 10-35%; right hand in the lower-right, about x 65-90%. The blades point down and inward, and the tips frame the crosshair at about x 40% and 60%. Keep the hands asymmetric so it doesn't look mirrored: the right hand is about 3 cm higher and rolled 10 deg differently.

**Equip (about 700 ms).** The two hands draw 80-120 ms apart, right hand first. Each does a short reverse-to-reverse flip about the palm, 180 deg in about 150 ms, then crosses briefly in front at about 450 ms and settles.

**Light slashes (about 350 ms each, alternating L/R, chain window from about 220 ms).** Each is a short horizontal inward hook. Anticipation 40, contact 80-110, recovery 110-350. While one hand swings, the other drops back 2-3 cm (counter-motion). The 3rd hit can be a faster cross-slash with both hands, contact about 120.

**Heavy (about 850 ms).** Both blades raise into an X at about 0-200 ms. Then they drive down and apart in a scissor, contact about 260-300. The hands exit low, and recovery runs to 850.

**Inspect (about 3.5 s).**
- 0-1000: the right hand spins its blade about the palm (2 spins).
- 1000-1800: the left hand mirrors it, offset in time.
- 1800-2600: the hands tap or cross the blades. Add a small clink with a 2-frame flash.
- 2600-3500: return to idle.

## 4. Tomahawk (战斧)

**Idle hold.** One-handed, gripping the lower third of the haft. The head is up and forward, the bit faces the screen centre, and the hand is in the lower-right. The head occupies about x 55-75%, y 35-60%. It's heavier than the knives, so give it an idle sway of about 0.6 cm and lower the frequency to about 0.2 Hz. Wrist at 15 deg Ext and 10 deg RD.

**Equip (about 800 ms).** Pull up from the lower right. A half-flip of the axe about the hand (head travels over the top, 180 deg in about 250 ms). Catch it at about 500 ms with a heavy settle: 10 deg overshoot and a damped wobble over about 250 ms.

**Light slash (about 600 ms).** A wide horizontal or diagonal chop. Anticipation 0-120 (Ext 30, Sup 20), acceleration 120-220, contact about 200-240, follow-through to 380, recovery to 600. It needs more anticipation than the knives to sell the weight.

**Heavy (about 1100-1200 ms).** An overhead chop.
- 0-350: big wind-up with the head behind the shoulder, 40 deg Ext.
- 350-450: drive down.
- Contact about 430-470.
- Then a hit-stop of about 50-70 ms on hit.
- Follow-through to 700.
- Recovery to 1150.
An optional throw variant could reuse the same wind-up.

**Inspect (about 3 s).**
- 0-1000: rotate the haft through the hand so the head spins once, with the pivot at the grip.
- 1000-2000: tilt the bit toward the camera, then a thumb-check of the edge (a small finger move).
- 2000-3000: toss it 15-20 cm, catch it, and return to idle.

---

## General animation notes (apply to all melee)
- Animation timing must match hit detection. Valorant players complain that swing sound, animation and hit "feel out of sync". The hit window there is only 1-2 frames, which makes knifing feel "clunky". Put contact on a clearly visible frame, use a slightly wider window (about 30-60 ms), and play the hit sound at contact, not at the start of the swing.
- Keep the swing whoosh quieter than the impact sound. That's the CS approach, which players prefer; Valorant's equal volumes get criticised.
- Make the heavy attack clearly slower (2-3 times the light) but rewarding: a bigger hit-stop and a distinct sound.
- Make inspects re-triggerable and loopable (butterfly loop, Talon spin). Players praise that more than raw length.
- After switching to the knife, don't silently apply a reduced-damage period. CS2 players reported this as confusing.

## Forum research: player opinions

**Knife inspects and slash feel**
- In CS2, the butterfly is consistently rated the best animation set, mainly because its inspect "can be infinitely looped". The karambit is the usual runner-up; its finger-ring spin is its identity. M9 gets mentions for its draw, Talon for a spin that holds up under repeated inspect presses. Many players pick a knife "for the animation", not the stats. https://tradeit.gg/blog/best-cs2-knife-animations/ , https://steamcommunity.com/app/730/discussions/0/2741975115075667064
- Valorant: knifing is widely called clunky and unforgiving. The reported causes:
  - a hit window of only 1-2 frames
  - left-click at about 50 ms vs right-click at about 150 ms
  - audio volumes that make it hard to judge when a hit lands
  - visuals and hit results out of sync
  Players still say a knife finish is "extremely satisfying". https://thespike.gg/news/a-deep-dive-into-the-pros-and-cons-of-valorant-s-knifing-system/301
- Valorant melee skins: players love flashy inspects like the butterfly and spinning kunai. Some feel inspects are "way too fast". Others want kill animations or a less "boring default" draw. https://www.vlr.gg/34640/butterfly-knife-is-here , https://bo3.gg/valorant/news/why-is-there-no-melee-kill-animation-valorant-community-asks-developers
- CS2 launch-era complaints: backstab hits audible to the player but not registered, and a damage penalty after switching or firing. Players hated feedback that lied about whether a hit landed. https://dotesports.com/counter-strike/news/knife-in-cs2-is-so-broken-that-not-even-twistzz-can-land-a-kill
- Chinese wiki and guide pages (no 贴吧 or NGA threads surfaced) stress that knife inspects are pure 观感 (visual enjoyment), separate from combat value. Two inspect variants per knife (spin vs balance trick) are appreciated. https://community.skin.club/zh-hans/collections-zh-hans/cs2-knife-types

**Gun feel**
- **Recoil:** players accept a learnable, fixed pattern plus a small random spread. They dislike pure RNG and "flat-line" patterns that feel unpredictable. Visual recoil that doesn't match the real recoil "messes with" aim. https://forums.ea.com/discussions/apex-legends-feedback-en/re-gun-recoil/8589155 , https://steamcommunity.com/app/2073850/discussions/0/4202489789151362729
- **Hit feedback:** hit confirmation is the most satisfying moment. Use distinct impact sounds, a separate headshot sound and a kill confirm, and avoid any latency between the shot and the feedback. https://www.strayspark.studio/blog/fps-game-design-fundamentals-ue5
- **Weight:** players want guns to feel "heavy and impactful" rather than floaty.
- **Hipfire vs ADS (Apex):**
  - Hipfire works only up to about 10-20 m.
  - SMGs are fine from the hip; ARs aren't.
  - Players complain when hipfire feels inconsistent or "RNG". A clear, readable spread (crosshair bloom that matches the real cone) is the fix.
  https://forums.ea.com/discussions/apex-legends-general-discussion-en/hipfire-is-still-totally-trashrng-in-this-game/5479005/replies/5479014
- **Movement accuracy:** the community splits.
  - CS2 running accuracy draws "out of this world" complaints, i.e. run-and-gun feels too rewarded.
  - Valorant movement is called "running on gravel", CS2 "ice skating".
  - Counter-strafing is seen as a core skill in CS; its value in Valorant is disputed.
  - Pick one model and keep it consistent. Players are most annoyed when accuracy-while-moving is unclear.
  https://win.gg/news/run-and-gun-in-cs2-looks-worse-than-valorant/ , https://www.thespike.gg/valorant/beginner-guides/is-counter-strafing-in-valorant-slower-than-csgo
- **Chinese sources:** players praised Valorant's shift toward spray control making the game more accessible. Players praise skins whose shots feel 手感偏重 (weighty) with clear hit feedback (命中反馈清晰). https://www.bilibili.com/opus/841991182620819478 , https://news.17173.com/content/05082026/004257761.shtml

---

## Re-run (when downloads are possible)
Tools: `C:\Users\chouc\AppData\Local\Programs\Python\Python313\python.exe -m yt_dlp` (note: plain `python` is the MS Store stub). ffmpeg is at `%LOCALAPPDATA%\Microsoft\WinGet\Packages\Gyan.FFmpeg_...\ffmpeg-9.1-full_build\bin`. The owner can save the four videos manually into `docs\ref\` as karambit.mp4, butterfly.mp4, dual.mp4 and tomahawk.mp4. Then build the sheets with:

```
ffmpeg -i karambit.mp4 -vf "fps=12,scale=320:-1,drawtext=text='%{pts\:hms}':x=4:y=4:fontsize=14:fontcolor=yellow:box=1:boxcolor=black,tile=6x5" sheets/karambit_%02d.png
```
For fast segments, use `fps=30` with `-ss/-to`.

---

## 视频逐帧分析

Measured 2026-12-10 from the four clips in `docs/ref/`. All clips are 1920x1080 at 30 fps, so one frame is 33 ms. Overview sheets are 0.5 fps. Action sheets are 4-15 fps, and fast parts are 30 fps with a 4x4 grid overlay (`docs/ref/sheets/*`). Times are **video timestamps (mm:ss.mmm)**. Screen positions are % of frame (x from left, y from top). Key frames for side-by-side checks are in `docs/ref/key/<knife>_idle.png` and `<knife>_inspect.png`. We use these for motion reference only. We copy no art.

**What each clip actually contains:**
| File | Content | Usable actions |
|---|---|---|
| 爪子刀.mp4 (307 s) | CS2 skin showcase, ~30 skins in about 8-10 s loops, plain sky background | idle + inspect only (same anim every loop). **No draw, no slashes.** |
| 蝴蝶刀.mp4 (295 s) | Valorant butterfly-knife skin showcase, ~8 skins | draw, idle, 3-hit slash combo, inspect (2 variants) |
| 双刀.mp4 (211 s) | Apex dual-blade heirloom with a chapter card. 握持 0:02, 切刀(draw) 9 types 0:40, 近战 10 types 1:12, 检视 4 types 1:52. Skins change per chapter. | idle/stances, 9 draws, 10 melee attacks, 4 inspects |
| 战斧.mp4 (644 s) | Valorant melee-skin ranking with voice-over and subtitles. Most items are hammers, scythes or bats. **The real tomahawks are 未来开拓者 7:20-7:53 (used here) and 手工达人斧 0:56-1:33.** | draw, idle, 3-hit combo, inspect |

### 1. Karambit (爪子刀): clip 0:00-0:07 (first skin). Every later skin repeats it identically.
**Idle** (key/karambit_idle.png): two hands low.
- Right fist centre ≈ 62%x 82%y, palm down, fist pointing forward-left.
- Ring sits on the index side (screen-left of fist, ≈53%x 75%y). The index finger is through the ring, the other fingers wrap the handle and the thumb is on top.
- The blade exits the pinky side (screen-right) and curves **up and forward**, tip ≈ 86%x 69%y. The cutting edge is on the concave (inner/upper-left) side.
- Left hand is empty and open, palm down, at 20-43%x 72-100%y, fingers pointing right.
- The weapon hand + blade cover ≈ 20% x 30% of the screen (lower-right quadrant). Idle sway is barely visible (<0.5% per 2 s).

**Inspect** (total **1.97 → 6.33 = 4.36 s**):
| t | beat |
|---|---|
| 1.97-2.17 | Anticipation: the fist dips down-right and leaves the bottom edge (≈62,80 → 80,98). |
| 2.17-2.20 | The hand comes back up as a vertical fist at ≈75%x. The knife hangs blade-down. |
| 2.20-2.65 | **Spin 1 (one full revolution, clockwise on screen).** The blade goes down (2.20) → left/horizontal (2.27) → up-left (2.33) → straight up, tip near 90%x 25%y (2.40-2.43) → over the right (2.50) → behind/under the fist (2.53-2.70). Pivot = index finger in the ring. Peak speed ≈ 45°/frame ≈ 1350°/s at 2.23-2.43. The wrist only rises/supinates about 30°. It does **not** turn with the knife. |
| 2.70-2.93 | Ease-in catch: the blade comes out of the fist bottom and settles down-left (≈7 frames, slow-in, tiny overshoot). |
| 2.93-5.40 | **Display hold, 2.47 s** (key/karambit_inspect.png). The forearm is vertical and the fist upright at ≈73%x 55%y. The palm faces screen-left, the ring is at the top (≈70%x 35%y) and the thumb runs up the right side. The blade curves down-left from the fist bottom to its tip at ≈46%x 84%y. The hand covers ≈ 25%W x 60%H. Drift is <1% (no visible sway). |
| 5.40-5.60 | The wrist pronates and pitches forward. The blade swings down to hang vertically, and the hand moves right to ≈88%x 65%y. |
| 5.63-5.80 | The forearm tilts to point up-left (flex then extension flick). The blade is mostly hidden. |
| 5.83-5.97 | **Spin 2 (≈½ revolution, counter-clockwise).** The blade goes up (5.83) → up-left (5.87) → horizontal left (5.90) → under the hand (5.93) → down (5.97). Same pivot, ≈1350°/s. |
| 6.00-6.33 | The hand drops down-left back to the idle pose (arc through ≈85,75). It settles by 6.30 with a one-frame overshoot. |

Why it looks cool: a fast spin is always followed by a long still hold (2.5 s). The catches decelerate over about 6-7 frames, while the spins are linear and fast. The wrist translates and the knife rotates.

### 2. Butterfly knife (蝴蝶刀): Valorant, purple skin 2:28.9-2:40.2 (draw/inspect) and green skin 0:31-0:41 (slashes)
**Idle** (key/balisong_idle.png):
- Right hand at ≈82%x 90%y, palm down, holding the **closed** knife in a hammer grip. Both handles are in the palm, the index wraps the front and the thumb is on top.
- The blade comes out of the index side pointing forward-left and up about 25-30°. It runs from ≈57%x 82%y to the tip at ≈46%x 70%y, edge down.
- Left hand is open and relaxed at 22-38%x 68-100%y, fingers spread, palm down.
- Hand + knife cover ≈ 35%W x 30%H. Sway is negligible.

**Draw** (2:28.967 → 2:29.700 = **0.73 s**):
| t | beat |
|---|---|
| 28.97-29.03 | The hand enters from the lower right (≈85,90) with the knife already flipping (handles splayed). |
| 29.07-29.23 | The hand rises to ≈85%x 65%y. The knife does a vertical **rollover**: blade up, the bite handle swings over the top and around. The two halves make a V, and the pivots are the pins at the tang. |
| 29.27-29.33 | The hand dips to ≈88%x 75%y. The blade points down, briefly closed. |
| 29.37-29.47 | The wrist pronates and the knife goes horizontal to the right edge (wind-up). |
| 29.50-29.63 | Final flip: the blade arcs from up, over the left, down into the forward-left idle angle, with a light trail. |
| 29.67-29.70 | Idle. Overshoot is about 1 frame. |
About 2 handle rotations of ~360° each, roughly 0.13 s per half turn.

**Slash combo** (green skin; the same pattern repeats at 0:33.9-0:35.9 and 0:38.9-0:40.6):
- **S1, horizontal right→left** (0:34.10-0:34.50, 0.40 s).
  - Wind-up 34.10-34.17 (3 f): the hand drops down-right off-screen.
  - Strike 34.20-34.30 (3 f): the arm extends from the right edge (100%x 45%y). The blade, palm down and edge leading, sweeps left to ≈40%x 40%y. The trail is nearly flat and rises about 5° to the left. It crosses screen centre at ≈34.23-34.27.
  - Recovery 34.33-34.50: back to idle.
  - The wrist goes from extension to flexion by about 40°, with the forearm pronated. Blade roll is about 10°. The left hand stays still.
- **S2, rising backhand** (0:34.53-0:35.00).
  - Wind-up 34.53-34.63: the hand leaves past the bottom right.
  - Strike 34.67-34.73 (2-3 f): the trail runs **from lower-left (15%x 98%y) up to centre (55%x 45%y)**. The hand comes up from the bottom centre and ends supinated, about 90° from idle.
  - **Hold** 34.77-35.00 (7 f): blade straight up at ≈50%x 60-90%y, hand at 50%x 85%y.
- **S3, big left→right sweep / finisher** (0:35.03-0:35.90).
  - Cross-body wind-up 35.03-35.20: the arm reaches across to the left, hand at ≈20%x 75%y, the forearm spans the screen.
  - Strike 35.23-35.30 (3 f): a wide flat arc across the upper middle from ≈10%x 45%y through centre (≈50%x 38%y) to ≈85%x 55%y. The hand ends at the right edge. The wrist goes from flexion to extension by about 60°.
  - Off-screen 35.33-35.50.
  - Returns with a **flip-open flourish** 35.53-35.67 (handles open and close). Idle ≈35.90.
  - This is the heaviest-looking hit. The clip has no other separate "heavy".
- In all three, the active frames are only 2-3 frames (≈0.07-0.10 s). The arm, not just the wrist, carries the arc. The left hand never helps.

**Inspect A** (2:34.95 → 2:40.10 = **5.15 s**, key/balisong_inspect.png = 2:35.37):
| t | beat |
|---|---|
| 34.97-35.03 | Anticipation: the hand lifts and supinates about 60°. The blade rotates from forward-left to up. |
| 35.07-35.40 | Vertical rollovers in front of the hand at ≈78%x 60%y. The bite handle swings over the top, the blade stands up (35.37: blade tip ≈87%x 15%y). The thumb and index pinch the safe handle. Pivots are the two tang pins and the hand stays almost still. About 2 half-turns. |
| 35.43-35.57 | The hand slides right to ≈90%x 60%y, then one big flip with the blade swinging up-left. |
| 35.60-35.77 | Comes down and closes, hand at ≈80%x 80%y. |
| 35.77-36.00 | Moves left to ≈65%x 70%y, closed, short pause. |
| 36.03-36.47 | **Horizontal "fan"** flips with the palm down. The handles orbit in a near-horizontal plane, ≈3 half-turns at ≈0.13 s each. |
| 36.50-36.70 | Closed vertical, blade down, the hand dips right. |
| 36.73-37.03 | A second horizontal fan series while drifting left to ≈50%x 65%y. |
| 37.07-37.37 | Drops to ≈85%x 85%y, closed (rest beat, 0.3 s). |
| 37.40-38.07 | Fast vertical aerial series at ≈70-80%x 55-70%y, ≈5 half-turns (≈0.13 s each). The wrist only rolls ±30°. |
| 38.10-38.33 | Dip and pause low-right, closed. |
| 38.37-38.97 | A final burst of 4 half-turns, ending open with the blade pointing left (38.90-38.97). |
| 39.03-39.70 | **Hold, 0.67 s**: the knife hangs vertically, blade down, beside the hand at ≈75%x 60-90%y. |
| 39.73-40.10 | The hand lowers, then snaps back to idle in about 2 frames. |
Inspect B (2:41.2-2:46.2, ≈5.0 s) is the same set of flips in a different order. Spin speed stays constant within a burst, and the spins end in a close/rest beat. The variety comes from alternating vertical and horizontal planes.

### 3. Dual blades (双刀): Apex dual-blade heirloom
**Idle** (0:03, key/dual_idle.png):
- Both fists are low, left at ≈28%x 92%y and right at ≈62%x 88%y. Both use a forward hammer grip, palm down, with the knuckles toward the camera.
- Each long blade points **across** the body: the left hand's blade runs right to its tip at ≈85%x 73%y, and the right hand's blade runs up-left to ≈17%x 53%y. They cross in an **X at ≈50%x 75%y**. The blades sit 10-20° above horizontal, edge up.
- They cover the whole width and the bottom ~45% of the screen. The sway is a slow breathing bob of about 1% per 2-3 s.
- The other stances (0:04-0:22) lift the blades upright for sprint/crouch and are not needed.

**Draw #1, long/first draw** (0:40.73 → 0:43.40 ≈ **2.7 s**):
| t | beat |
|---|---|
| 40.73-40.80 | Both hands rise from the bottom. |
| 40.80-41.33 | **Pose hold 0.53 s**: fists high at the sides (L ≈20%x 55%y, R ≈80%x 55%y). Reverse grip, blades pointing down/inward to make a V that meets at ≈50%x 100%y. |
| 41.40-41.53 | Both wrists snap out (≈90° ulnar). The blades flip outward with trails and the hands drop off-screen. |
| 41.80-42.13 | The right blade twirls 2 revolutions around the fingers at the lower right (60-90%x 75-95%y). |
| 42.20-42.47 | The left blade does one big twirl on the left (≈25%x). |
| 42.53-42.73 | The right blade comes up vertical at ≈55%x, then swings flat to the left. |
| 42.80-43.20 | The left blade is raised diagonally (from 50%x 95% to its tip at 15%x 15%y) and held. |
| 43.20-43.40 | Sweeps down into the idle X. |

**Draw #2, normal "滑转"** (0:45.07 → 0:45.93 = **0.87 s**):
| t | beat |
|---|---|
| 45.07-45.23 | The right arm sweeps in from the right edge to ≈60%x 70%y, blade hanging. |
| 45.27-45.37 | 1 twirl, pivot at the fingers. |
| 45.40-45.47 | The left hand enters from the bottom-left, blade up. |
| 45.50-45.77 | Both settle and dip low (blades nearly off the bottom). |
| 45.80-45.93 | Rise into the X. |
The other draws (0:47-1:11) are variations of 0.8-1.2 s.

**Melee** (1:12-1:50, red skin). The camera lunges forward on each hit, so the arcs below are relative to the screen.
| # | t (anticipation → strike → contact → follow-through → back to idle) | arc |
|---|---|---|
| #1 right ↘ | wind-up 1:12.70-12.97 (0.27 s): the right forearm swings across, close to the camera, up to the left. Strike 13.00-13.13 (4 f). **Contact 13.07**. Hands off-screen 13.20-13.67. Return 13.70-13.90. **Total ≈1.2 s.** | Upper-left (20%x 10%y) → centre → lower-right (90%x 95%y). Pronated, flexion about 70°. Left hand off-screen. |
| #2 right ↙ | wind-up 1:15.43-15.67 (blade lifts right, then up-right off-screen). Strike 15.70-15.83. **Contact 15.77**. Gone by 15.87. Return ≈16.4. | Upper-right (85%x 30%y) → centre → lower-left (20%x 95%y). Supination about 40° during the swing. |
| #3 X | wind-up 1:18.20-18.33: both arms spread wide left and right. Off-screen 18.37-18.43. Both strike 18.47-18.53, **blades cross at centre, contact 18.53**. Follow-through to opposite bottom corners 18.57-18.63. Return 19.20-19.33 (blades come up into the X). **Total ≈1.15 s.** | Mirrored diagonals from the top corners (15%/85%x, 20%y) through centre to the bottom corners. **Both hands.** |
| #5 heavy "双刃断川" | Pull-in 1:24.10-24.17 (the X tightens). Left blade upward sweep 24.20-24.27. Right blade cocked back horizontally at the right 24.30-24.43. **Thrust/slash through centre 24.47-24.60, multi-hit sparks 4-5 f**. Follow-through 24.63-24.70. Off-screen 24.73-25.13. Rise with blades in a V 25.13-25.27. Idle 25.30. **Total ≈1.2 s.** | Two-beat: left rising, then right horizontal right→centre. |
#6/#7 are left-hand mirrors of #2/#1 and #8 repeats #1. Every hit has only 2-4 active frames, then the hands leave the screen for about 0.4-0.5 s, then rise back. That hide-and-return is the main "snap" trick.

**Inspect #1 "瞅瞅"** (1:53.0 → 2:04.5, **≈11.5 s**, pink skin):
| t | beat |
|---|---|
| 53.17-54.50 | The left blade is lifted across to a horizontal display (hand ≈15%x 75%y, blade to 75%x 50%y), palm turned toward the camera. Hold ≈1 s. |
| 54.67-55.17 | Lowered. The right blade tilts diagonally. |
| 55.33-56.17 | The right blade is held horizontally across the screen at ≈55%y. Hold 0.8 s. |
| 56.33-57.17 | The blades are crossed and compared near the centre. |
| 57.33-57.67 | The right blade flips to vertical. |
| 57.83-2:00.50 | **Long hold 2.7 s**: the right hand is raised near the centre (≈45-55%x 50-70%y), blade up along the forearm. The wrist turns ±20° slowly (key/dual_inspect.png = 1:58.5). |
| 2:00.67-01.50 | Swing, then the blade goes flat to the left. |
| 2:01.67-03.17 | The left hand is raised top-centre, palm out, with the right blade crossing low. Hold 1.5 s. |
| 2:03.33-04.0 | Back to the X. |

**Inspect #2 "试刀"** (2:05.3-2:18.3, ≈13 s): about eight practice swings and twirls split by 0.5-1 s holds. Twirls (pivot at the index/middle fingers, the wrist stays put) run about 0.15-0.2 s per revolution. #3 "开香槟" (2:20-2:29) and #4 "吃寿司" (2:30-2:41) are gag props (bottle, chopsticks). Skip them.

### 4. Tomahawk (战斧): Valorant "未来开拓者", 7:20-7:53
**Idle** (7:21.0, key/axe_idle.png):
- The handle is **almost vertical** at ≈88%x, coming up from below the bottom edge and leaning about 5° left at the top. The fist is below the frame and never shown in idle.
- The head is at the top right: ≈70-98%x, 10-55%y. The bit/edge faces **left** (toward screen centre), the beard hangs down to ≈73%x 55%y, and the poll points right.
- Covers the right ≈25% of the screen, full height. Sway is a very slow bob of about 1%.
- The left hand is usually off-screen, and sometimes peeks in at the lower-left (0-25%x 85-100%y) during attacks.

**Draw** (7:20.23 → 7:20.80 = **0.57 s**):
| t | beat |
|---|---|
| 20.23-20.37 | The hand rises from the bottom right (≈85%x). The handle tilts up-left and the head is off the top. |
| 20.40 | The head shows up-left of the hand (≈45° tilt). |
| 20.43-20.73 | **One full flip (≈360°) around the grip**, counter-clockwise on screen. The head swings down and back (20.43-20.50), the handle goes vertical (20.53-20.57), then horizontal pointing left (20.60-20.67), then up (20.70-20.73). The pivot is the fist, and the wrist only rises. |
| 20.77-20.83 | Lands in idle with a 1-2 frame overshoot and settle. |

**Combo** (7:27.53-7:29.5. The same combo again at 7:44.5-7:46.75 lasts 2.25 s):
- **H1, overhead diagonal ↙** (7:27.57-7:28.07).
  - Wind-up 27.57-27.70 (4 f): the axe is lifted up and back over the right shoulder, forearm vertical at the right edge, head above the frame.
  - Strike 27.73-27.80 (2-3 f): the head passes ≈60%x 25%y → 45%x 50%y.
  - **Contact ≈27.77**. Follow-through off-screen to the lower-left 27.83-28.07.
  - The trail runs upper-right → centre-lower-left. The wrist goes from extension to flexion by about 90°.
- **H2, backhand →** (7:28.10-7:28.33).
  - The forearm enters horizontally from the left edge (0-60%x 60-80%y) at 28.10-28.20. The head is at ≈25%x 30%y at 28.23.
  - The streak runs left → centre-right at 28.27 (**contact**).
  - The palm turns from down to up (supination about 120°).
- **H3, low flat sweep →** (7:28.73-7:28.87, or 7:45.63-45.83 in the second combo).
  - The axe enters horizontally at about 70-85%y from centre-left and sweeps right. Streak at 45.77.
  - After that the hands go off-screen for about 0.5 s, then the axe **rises back from the bottom head-first** (7:46.50-46.75), like a short draw.
- No separate heavy is labelled in this clip. Treat H1 (biggest wind-up) as the heavy model: 0.17 s wind-up, 0.07 s strike.

**Inspect** (7:41.0 → 7:43.8 = **2.8 s**; variant A at 7:24.0-7:26.8 is the same):
| t | beat |
|---|---|
| 41.00-41.10 | The axe tips left about 35° (head to ≈70%x 30%y). The gloved fist rises into view at ≈85%x 80%y. Radial/ulnar deviation plus slight supination. |
| 41.10-42.00 | Hold, tilted, with a slow roll of ±10° (0.9 s). |
| 42.05-42.15 | **Drop**: the axe falls flat to the left (about 3 frames, ≈90°). |
| 42.20-43.35 | **Display, 1.15 s** (key/axe_inspect.png = 7:42.6). The handle **lies across the open, palm-up hand** (hand ≈85%x 78%y, fingers extended, not gripping). The handle runs from the right edge to the head at ≈28-50%x 55-100%y, bit facing up. A slow roll shows the cheek and then the edge (≈30° over 1 s). |
| 43.40-43.65 | **Flip back up**: the hand closes and the axe rotates about 180-200° around the grip (head down-left at 43.5, then up). 0.25 s with an ease-out. |
| 43.70-43.80 | Idle, with about 1 frame of overshoot. The left hand peeks in at the lower-left near the end. |

### Takeaways for the procedural re-animation
1. **Contact is short.** Every slash has a 0.1-0.3 s wind-up, **2-4 frames (66-133 ms) of strike**, and then the hand often **leaves the screen** for 0.3-0.5 s before returning. Spend the motion on the wind-up pose and the out-of-frame follow-through, not the strike.
2. **Spins are fast and linear (~1000-1400°/s), and catches are slow (6-8 frames of ease-out with a 1-frame overshoot).** Always pivot at the finger/ring/pin/grip. The wrist only translates and tilts ±30°.
3. **Inspects alternate motion bursts with long holds.** The karambit holds 2.5 s, the dual blades hold 1-2.7 s, the axe holds 0.9 s plus 1.15 s, and the balisong uses rest beats of 0.3-0.67 s. Each hold has a slow 10-30° roll and almost no positional sway.
4. **Draws:** karambit n/a, balisong 0.73 s, dual blades 0.87 s (normal) and 2.7 s (first draw), tomahawk 0.57 s. Each one ends with a 1-2 frame overshoot into idle.

## 实现记录（按逐帧分析落地）
- 手型：握持轴 + "掌根朝肘部" 自动求手的滚转（`GripDir` / `AnatomicHr`），前臂是独立物体，每帧从掌根连到画面外的肘部（`UpdateForearm`）。
- 挥砍全部改成相对待机姿势写：位移在镜头空间，转动在镜头空间换算回手腕本地角度；超出手腕活动范围（屈伸 ±70° / 侧偏 ±40° / 旋前旋后 ±95°）的部分才交给刀在手里转。
- 蝴蝶刀：轻击三段循环（平切右→左 / 反手上撩并停顿 / 掌心朝上大横扫），重击先甩开再直刺；检视 5.0 秒，几段每半圈约 0.13 秒的翻转 + 0.2–0.3 秒停顿 + 最后 0.67 秒举着看刃。
- 爪子刀：待机食指套环、弯刃从小指侧钩出；检视 4.4 秒：看刃 → 翻腕 → 下沉 → 绕指环顺时针一整圈（手腕只旋后约 30°）→ 7 帧接住 → 拳头竖起刀垂左下约 2 秒 → 一甩逆时针回位（多转 1 帧再回）。
- 双刀：待机两把刀向内成 V/X；轻击左右手交替，另一只手留在原位；重击两手外上蓄力后交叉斩；检视举起两刀、同时绕拳翻一圈、面前交叉。
- 战斧：待机手柄竖在画面右缘；检视 2.8 秒：斧头左倾看 0.9 秒 → 前臂整体转、横放 1.15 秒 → 0.25 秒翻 190° 回手。
- 太刀 / 激光剑：待机竖在画面右侧，不再横挡视线。
- 对比图：docs/ref/knife_compare.png（参考帧仅本地保存，不入库）。

## 第二次复查（2026-12-10，按视频关键帧 + 论坛再过一遍）
论坛 / 开发者文章里玩家和动画师反复提到的点，和我们现在的状态：
- 干脆、没有多余动作（M9、Gut 被夸 "snappy"）→ 轻击预备很短，挥完马上回待机。
- 有辨识度的招牌动作（爪子刀绕指转、蝴蝶刀多段翻）→ 爪子刀指环转 + 回弹、蝴蝶刀三段连翻都保留。
- 稀有检视不能太频繁 → 我们没有随机稀有检视，每次检视都一样完整。
- 预备动作要看得出但不能有输入延迟；重武器预备和收招更慢 → 重击的预备关键帧放在 36% 处，轻击在 22% 处；战斧整体更慢。
- 要有跟随（打完不能像被剪断）、命中顿帧、刀光拖尾、视角摆动 → 都已有（hitStop 0.035/0.06 秒、TrailRenderer、鼠标摆动 + 走路晃动）。
- 第一人称近看时重量和节奏的错误会被放大 → 这次逐帧复查改了：
  - 爪子刀待机：手背正对镜头、刀被挡住 → 改成拳头侧过来，看得到指节，刀弯从小指一侧向右上翘（和参考待机一致）。
  - 战斧待机：手柄竖在画面中间 → 斜着从右下伸上来，斧头在右上、刃朝左。
  - 战斧检视：平放时斧面是侧边一条线 → 绕手柄转过来，斧面朝镜头；第一段"歪头看"不再出画。
  - 蝴蝶刀检视收尾：护腕端面正对镜头（手腕拧过头）→ 改成从手背一侧举刀。
  - 刃口材质原来是镜面（光泽 0.98），对着天空整片发白 → 降到 0.8，刀身光泽上限 0.8；手部护甲压暗。
参考：pcgamer "best hand animations in first-person games"、mocaponline 第一人称动画指南、hotspawn / tradeit 的 CS2 刀动画评价。
## 第 5 轮：实机视频逐帧对照（2026-12-11，docs/ref/melee2）

视频（玩家同意后下载，只下了视频文件）：
- 3c7wzEdzuVw：CS2 全部 20 把刀，抽出 / 检视 / 攻击（4K，6 分 50 秒）
- d2PTSb3PBOQ：CS2 全部刀动画（含稀有检视）
- squ8T4HZc0k：VALORANT 近战新动画合集
- 逐帧图：docs/ref/melee2/frames/cs2_bayonet_attack.png（12 帧/秒）、val_knife_attack.png（10 帧/秒）；1 帧/秒总览在 scan/

看到的规律（只参考节奏和手臂运动，不抄任何美术）：
1. 蓄力几乎没有：CS2 刺刀轻击从待机到起刀只有 1–2 帧（< 0.1 秒），刀尖先略往右上一挑就开始切。
2. 切过画面极快：刀从画面右侧扫到左下只用 2 帧左右（约 0.15 秒），整条手臂伸直，前臂占画面很大一块（VAL 更明显，前臂横穿画面下方）。
3. 随势甩出画面：切完手会继续往左下甩，直接出画面，中间有几帧画面里没有手。
4. 不原路退回：下一帧手是从画面右下方重新抬上来回到待机，不是倒着沿弧线回去。
5. 左右交替：连续轻击是一刀右→左、一刀左→右反手，VAL 还会有一刀斜向上。

对应的修改（Melee.cs ArcKeys）：
| 阶段 | 改之前（占整刀时长） | 改之后 |
|---|---|---|
| 蓄力 | 0 → 0.20 | 0 → 0.17 |
| 切过画面 | 0.32 → 0.56 | 0.225 → 0.445 |
| 随势 | 到 0.68，过冲 18% | 到 0.60，过冲 35%，甩出画面边缘 |
| 收回 | 0.68 → 1 原路退回 | 0.60 → 0.80 沉到画面下方，0.80 → 1 从下方抬回待机 |
| 命中判定 | 0.40 | 0.30（刀身扫过画面中间那一刻） |

手腕逐帧检查（60 帧/秒采样，旋前旋后 ±90°、屈伸 ±70°、侧偏 ±30°，挥砍每帧最多 40°）：全部 9 把刀 bad=0。
第一次把蓄力压到 0.12 时有 6 个挥法超过每帧 40°（最快 53°/帧），所以蓄力定在 0.17。

## 第 6 轮：玩家反馈「手腕 360° 转」「长刀挡视野」「挥刀像往前推」（v1.2.0）

新增参考（玩家同意下载，只下视频）：l7cSgx0x9W8（VAL 蝴蝶刀 7 个动画含慢动作）、kNrYILenWUY（VAL 爪子刀慢动作）、pN9oD08Nmx8（VAL 战术刀）。
24 帧逐帧图：frames/cs2_bayonet_slash24.png、frames/val_slash24.png。

看到的：
- 轻击是「整条手臂伸直、手横着扫过画面下半部」：从右下抬到右侧 → 横着扫到画面中间偏左 → 甩出左下。可见的横扫约 6 帧（24fps，≈0.25 秒）。
- 刀尖方向基本不变：正手横劈刀尖一直朝左（领先）；反手横扫是手背领先、刀尖朝左后拖（VAL 战术刀）。
- 往前送的距离很小；看起来是「扫」而不是「推」。
- 待机和挥砍都没有刀绕拳头整圈翻转（那是检视 / 花刀专属，而且是刀在手指间转，不是手腕转）。
- 长武器（VAL 的大剑类）待机放在画面右边、刀身竖着或往右上斜，不越过准星。

我们原来的问题：
- 弧线中段往前顶 0.1 米 + 真正横扫只有 0.1 秒 + 收尾掉到画面下方 → 看起来像「往前一推就没了」。
- 检视 / 拔刀里用「刀绕拳头翻 360°」，再加上手腕旋前旋后 ±90°，看起来就是手腕整圈转。
- 太刀 / 光剑刀身朝前，透视下刀尖指向画面中心，挡准星。

改动（Melee.cs）：
- ArcKeys 时间轴：蓄力 0 → 0.14，横扫 0.14 → 0.56（5 个关键帧匀速），随势 0.70，沉到画面下方 0.86，1.0 回待机；命中 0.36。
- 三种轻击路径改成横向（横移 0.5 米以上、前送只有 0.02–0.08 米），路径整体抬高到画面里；肩膀分担 30% 的偏航，手腕补剩下的。
- 正手横劈：右 → 左，刀尖朝左；反手横扫：左 → 右，刀尖朝左后拖；上撩：左下 → 右上。
- 去掉所有「刀绕拳头翻转」（Spin 改成空操作），超出手腕范围的部分直接丢掉（只保留爪子刀绕指环转）；手腕范围收紧为屈伸 ±60°、侧偏 ±25°、旋前旋后 ±70°。
- 太刀 / 激光剑：手放到画面右下，刀身往右上竖着，不过准星。
- 手腕逐帧检查：9 把刀 × 5 种动作全部通过（bad=0）。
