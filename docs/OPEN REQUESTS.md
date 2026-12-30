# City Game: open requests

The user plays 7.3 (project number 0.7.3), on GitHub as `v7.3` since 29 December 2026, with the real San Diego and Harbor Mesa as cities of their own.

## How this file works

- **Three files, no others.** `CLAUDE.md` says how to work here, this file what is open, `HISTORY.md` what was done and why. Nobody writes handoff files any more: whoever stops in the middle writes the state into the entry here.
- **Whoever tests** adds what they find under "Found in testing", with the next free number: what one sees, where (city, coordinates), how to repeat it, the cause if known, and when it counts as fixed. Pictures and tests go into a folder `Test report <version>`, not the text.
- **Whoever fixes** keeps the state in the table right, and moves the entry to `HISTORY.md` in a line or two once it is built, tested and in a version the user can play.
- States: **open**, **in work**, **in the source** (built and checked, not in the installed game yet), **asked** (needs an answer from the user).
- Lines in quotes are the user's own words. The user's rule: "THE GOAL IS NOT ZERO ISSUES WITH A SPECIFIC GAME ELEMENT, IT IS JUST TO ADDRESS MY SPECIFIC PROBLEM AND FIX IT WELL."
- Next free number: 327.

## What is open

- **200. Playing together on real computers.** Done on 26 December 2026 with 5.1: this PC and a real MacBook in one home network, two Claudes playing by text, a third game on this PC as the camera. Same on both sides: streets, zones, playground, bus line, taxes, funds, loan, building at the same spot at the same moment, undo, leaving and coming back, the host opening another city (guests followed in about 5 seconds), and the Mac as host with the PC as guest (in after 3 seconds, whole map with the same checksum). Videos: `Final pictures/Playing together 5.1`. Still to try: over the internet, a guest with weak graphics, a long evening with people instead of Claudes.
- **202. Found in the wide test of 5.1, the same in 4.6.1, not chased.** Land bends at the borders of newly bought squares (5.4 m between neighboring points, 3.2 elsewhere; far in the south of Harbor Mesa 28.2 against 8.1; `LandTest --city`). 1 to 4 buildings on odd corners can go when a city is saved and opened again (`Together --part mix`). `Play`: a click on a person did not always open their story when several tests ran at once. `Mega` has three complaints (size of neighborhoods, lots rebuilt, swinging trips to work). `TwinMerge --part cars`: one car stood once, not in the next two runs.
- **203. The export preset names a folder of this PC** (`export_presets.cfg`, the Windows template). It is in the public repository. Harmless, but it shows the Windows user name. Checked on 27 December 2026: nothing else personal is in the source, no address, port or password.
- **205. Rooms on the user's own server.** Shipped in 6. The server runs on a Windows PC of the user behind a VPN that forwards a fixed port. The address is in the user's `Room server` folder and in the secret `ROOMS` on GitHub, not in the source. On 27 December 2026 two games on this PC met in a private room there, over the public address: Harbor Mesa in 17 s, chat, building. It starts with Windows and was back 15 seconds after a restart on 27 December 2026; the VPN program connects only once somebody signs in there, so until then nobody can join. Left: somebody in another home network; whether the server sees the visitors' own addresses through the VPN (its log tells; if not, `--one-address`).
- **209. Friends over the internet.** What was done is in `HISTORY.md` under 6.0.1. Left: what the user's friend saw when it failed, whether it works for them with 6.0.1 and how long they wait after "Let in". If it is still slow, the traffic is the next thing to make smaller (a third of the bytes, and it goes out again after every count). The new `CityRooms.exe` and `Start room server.cmd` in `Room server` are not on the server yet (not urgent, players notice nothing).
- **206. Updates from inside the game.** Shipped in 6. Every release needs a signed `update.txt` (see "A new version" in `CLAUDE.md`). The signing key was made on this PC on 27 December 2026 with the user's yes: "CityGame updates" in the Windows key store of this user, cannot be copied out; its public half is in `UpdateNote.Key`. **Never make a new one while this one is there**; if this PC is lost, a new key means that one version has to be handed out by hand. Never sign a note for a test with it, only for the files of a release (`--name "CityGame test"` makes another). Since 27 December 2026 the user's server has its own read-only key, fetched 6.0 by itself and offers it (asked over the public address: the signed note comes back). The key has an end date; after it updates stop until the user enters a new one, rooms go on. Left: the first real update of a player's game through this server, with the next version.

- **198. Level in 4.6.1.** - Known: it only sees the piece in hand. A piece that ends right before a hill stays level, and the next one may be too close to climb. After a hill it does not come down by itself: PgDn does that. Where two lanes join a highway and get their merge lane, the last 220 m are drawn anew without Level (`City.Refit`), as before.
- **178, 188, 190, 186.** Check the freeway split, diverging diamond, curb queues at Saucy Badger and Loopy Llama, and horizon zoom by hand in 4.6. Keep the Canyon to West Sunset queue as the comparison.
- **182.** Check Liberty Street and Clinton Road in Clearham. One-way to two-way transitions and sharp bends with a side street can still leave gaps.
- **187, 194.** Check closing the map immediately after a jump, heights of 1,700 to 2,600 m and presets 0 and 2. Some cars still load late during fast travel.
- **195. Reopened in 4.6.** The screenshot in `Final pictures/after 4.6/195 elevated merge.png` shows an elevated two-lane entrance under an overpass. The barrier projects into the painted merge area and the lane guides appear to converge abruptly. Reproduce at this angle with a three-lane mainline. Check deck overlap, barrier ends, paint and actual paths against the junction editor. Both incoming lanes should continue before dropping separately where space allows. The TwinMerge rules test checks lane counts only. Also check the four-lane mainline fallback, which currently adds only one lane. Under full load, a car can briefly stop at the final lane drop.
  Fixed for newly built entrances in 4.6.1. Existing saves retain old geometry until rebuilt. Verify the original overpass in the player city. The four-lane fallback still adds one lane.

- **181. Highway 97 toward 63, Harbor Mesa Plus** — Partial in 4.5. Exit demand now backs up on 97 and the unqueued first ramp segment changed from dark red to yellow. Check the 60 vehicles/hour discharge on pieces 2 and 3. Trace the downstream exit and how LineUp shares overflow beyond HighwayNarrow #35336 before changing the physical model. Preserve real downstream jams. See Test report 4.5/verify97.log and RampDemand --city file --hour 17.

- **180. Roundabout spacing and overlap under heavy traffic** — Open. In 4.4, Street flagged 0.56 overlapping pairs at speed 1. A repeat passed overlap but flagged 3.3 s between exits at triple speed. Rows measured 2.6 s on the small circle and also failed on the previous source. Compare street-window.log, final-street.log and baseline-rows.log. Do not tune a test threshold to hide this.
  Follow-up on 25 December, logs only, no code changed. `Street --only roundabout --why 1` passed (`Test report 4.4/followup`): 0.09 pairs at speed 1, 0.10 at speed 3, exits 2.6 s apart. What the logs show:
  - Speed 1: one pair, a Van and a Hatchback standing in the same lane of the circle at (141, 130), 4.8 m apart, from the first look until 1.2 s. final-street.log has nearly the same: a Van and a Sedan, same lane, 5.0 m apart. `Life.Join` asks for 1.3 m between cars, so they closed up in the 40 frames before the first look. One thing to check, not proven: `Life.AddCar` limits the speed of a new car by the car ahead of it, but does not look at a moving car behind it.
  - Speed 3: the one pair is not at the circle. It stands at a plain joint at (-316, 312). `Street` counts cars all over the scene, not only at the circle.
  - The failed run (0.56) named one pair: a Van standing on road 197 and another entering from node 91 at 5.0 m/s. The two later runs did not repeat it. That run had no `--why`, so the cause is unknown.
  - Exit spacing at speed 3 was 2.9, 3.3 and 2.6 s in three runs, with 8 to 17 pairs each, against a limit of 3.2 s. `Rows` gave 2.6 s before and after the 4.4 changes, so nothing points to 4.4 as the cause.
  Next: repeat with `--why 1` and record both cars during those first 40 frames. Done when no pair overlaps on the circle in several runs and the cause is known.

  In 4.4.1 the repeat on 17 pairs measured 3.3 s at triple speed, above the 3.2 s target. Keep #180 open. See Test report 4.4/followup/verified.

- **173. Shallow offramps waiting for the whole junction**: shipped in 4.3 (9f601e1, dd9d3b7; tests `RampGap`, `RampReal`). Cause: `Clear` in `Drive.cs` wanted a gap in every lane of the street. Now a ramp car needs one only in the lane it moves into, and cars on the street see somebody merging from the approach and follow them. Test street: 1 to 2 cars a minute with busy inner lanes before, 20 now; the street brakes at under 5 m/s2 (8 for a while); nobody touches. Four real ramps in Harbor Mesa at 17:00, 11 s each: 3 cars got in with the old rule (`--old 1`), 13 with the new. The equations (`Junctions.Capacity`, gap 5.0 s, 2.0 s to follow) match the cars with traffic on every lane: 17.2, 12.9, 9.7 and 7.3 a minute against 18.6, 12.8, 9.1 and 7.0 at 400 to 1,000 cars an hour in each lane. Harbor Mesa over 15 days stays at 54% content. Left: at one real ramp, (4940, 460), the street still braked at 6.0 m/s2 once; only a few people on foot crossed at the ramps that were watched.

- **171. Two offramps into a one-way road**: shipped in 4.3 (f23999b, 187cf05). `TwoRamps` good, also where the receiving road has one lane.
- **172. Patchy grass**: shipped in 4.3 (Work, dd9d3b7). "no hard edges. it should be slightly able to tell that its zoned area but have soft edges": empty zoned plots are slightly greener, with soft edges. The place is in Harbor Mesa Plus, fork at (4740, 10250). Laying out the ground takes 5 to 10% longer (one run).

| # | What | State |
|---|---|---|
| 154 | Red roads on the map, but no cars when the map is closed | shipped in 4.3; one freeway still short of cars, see below |
| 155 | A car stuck at the end of an exit lane, others wait behind it | shipped in 4.3 |
| 156 | "THE FRAME DROPS ARE BRUTAL" | much better in 4.3; rest open, see below |
| 157 | Lanes at East College Street and Old Linden Avenue | shipped in 4.3 |
| 153 | A much longer day, so that rush hour lasts | shipped in 4.3 |
| 149 | Onramps that take only one direction, both Harbor Mesas | shipped in 4.3; one place left in Plus |
| 151 | Split phasing with 3 or 4 lanes in each direction | shipped in 4.3; costs a little, see below |
| 152 | Cars over medians, maybe with old routes | shipped in 4.3 |
| 150 | Hide it better when cars slow down only for a jam in the equations | open |
| 140 | Loading screen that stays until the city is there | shipped in 4.3 |
| 143, 144, 145 | City centers: tooltips, resizing, a ring that can be adjusted | shipped in 4.3 |
| 146, 147 | "Dirty air" and "No transit" only when it matters | shipped in 4.3 |
| 148 | Bus stops on the map when zoomed in | shipped in 4.3 |
| 141, 142 | Better textures, less flat; tree grates | shipped in 4.3 |
| 170 | Modern glass buildings and distinctive architecture exclusive to Main downtown | shipped in 4.3 |
| 158 | Error in the parking step | shipped in 4.3 |
| 159 to 169 | Found in testing | 159 shipped in 4.3; the others see below |

"In work (helper)": done in a copy by a helper of the fixing session, not merged into `Test Game/` yet.

---

## Review plan for the next build

**Keep the city statistical.** Neighborhood demand and route assignment determine trips. `Rush.Pass` moves queues across the whole city. Cars and people on screen illustrate those results. Check the same save at equal simulation times with a fixed camera, the map open, and the camera far away and back. Compare trips, queues, commutes, transit share, jobs, population and cash against repeat runs. A different camera or graphics preset must not change the economy.

Personal continues the current traffic and visual changes. Work owns the Maple Bay fix in a separate copy. Both write and test code. Codex coordinates and independently reviews both agents' changes. Personal and Work handle all code changes, including test fixes. One person integrates each shared file, especially `Sim.cs` and `SaveGame.cs`. Record the build, city, reproduction, before and after results, and any test that timed out or covered no cases. Check the actual results even when the process exits successfully.

Independent checks on 25 December in an isolated source copy before the latest traffic change

- **158** — In six groups of 8,000 irregular row-house lots, the 4.2 parking logic produced 4,569 layouts with invalid driveway references. The new logic produced zero on the same cases. The failing run also exited with code 0.
- **153** — A flat test city using the live clock crossed midnight and advanced through January with one monthly update at each speed. Date, clock and balance matched after save and reload at 3x. Populated cities and older saves need separate checks.

| Order | What to change and verify | Proposed targets |
|---|---|---|
| 1. Timing and stalls (153, 156) | Compare 4.2 and each change in both Harbor Mesas. Run `Drops` alone after warm-up at 1x, 2x and 3x, still and moving, with a window. Use headless runs separately to locate CPU spikes. Repeat museum placement, transit edits and map switching. Profile the traffic snapshot, applying results, spawning and service maps before optimizing. | In Plus aim for 99% of moving frames under 33 ms, under 5% of elapsed time in slower frames at 3x, none above 100 ms during ordinary play or 250 ms during edits. Keep the budget and growth calendar at its original speed. |
| 2. Reliability (158, 159, 161, 168) | Replay parking, zoom at 3x and undo. Compare Maple Bay on days 0, 4, 14 and 30 with a larger control. Stagger redevelopment of occupied homes and check housing, jobs and contentment. Test loading old saves and round-tripping the new format in a private test lane. | No missing driveway references or invalid camera vectors. Aim for under 5% population loss by day 4 in untouched Maple Bay with continued growth possible. Explain any save or undo differences. |
| 3. Road rules (149, 151, 152, 155, 157) | Measure the clock first, then interchanges with existing phases, then split phases. Check both freeway directions on and off, protected turns, pedestrians, manual overrides and effective capacity. Replay the stuck exit and median upgrades. At College and Linden compare route delay and queue discharge below, at and above two-lane capacity. | All 12 and 31 original approaches have safe access, plus a separate exit audit. No illegal median crossings on the same cases. Track travel time and contentment against 54 and about 50. Report any tradeoff rather than hiding it by tuning demand. |
| 4. Traffic on screen (150, 154, 162, 169) | Run `RedMap`, `Rush`, `Flows`, `Idle` and `Stuck`. Count the selected road and direction as well as nearby traffic on first look, after map close and on return. Separate busy moving roads from standing queues. Check the cause of braking at the front of each queue. | Every sampled substantial queue should be visible immediately. A timeout or zero samples leaves the issue open. Verify the slow clock in real play because `StepDay` advances street time differently. |
| 5. Visuals and loading (140–148, 160) | Keep the stylized look. Compare matching day and night views at street, district and skyline distances. Check asphalt wear, grass edges, roofs, shadows, grates on paving, transit symbols, the raised gas plant lot and pop-in. Time the full load until nearby buildings and yards are ready. | Keep Ultra within 1 ms and 5% of the prior frame time, with no repeatable slowdown on Low or Medium. Show a usable scene at reveal without increasing total wait. |

Before release, replay the cases on the combined build, including both renewed demo cities. Keep source checks separate from what has shipped. Use existing issue entries for unfinished work.

## Traffic

### 154. Red roads without cars

State 25 December: shipped in 4.3 (edd3bde). `RedMap` 4 of 4 good in Harbor Mesa with square ramps. In Plus Highway 97 at (4738, 2620) had 149 of 347 cars at first look, and all of them after the map was closed. `Rush --boost 1.5` in Harbor Mesa: one run bad at (4940, 3500), the two others good.
"THE TRAFFIC IS NOT WORKING WELL. GOOGLE MAPS SHOWS DARK RED TRAFFIC BUT I TURN OFF THE VIEW AND THERES LIKE NO CARS"

- Cause: while the map is open, or the camera is far up, no cars are sent out and the old ones drive away. Closing the map did not fill the streets again (`_warm` in `Life.Step`).
- Changed: `_warm` stays on while the map is open, so the streets are filled at once afterwards.
- Test: `RedMap --city file --spots 4` looks at a place 2.6 km away first, opens the map, moves it to a red road and closes it. Done when it finds no red road without cars.

### 155. A car stuck at the end of an exit lane
"THIS CAR IS STUCK" (picture: Adam Kovacs, on a freeway, about 20 cars behind)

- Cause: a car in an exit lane that wants to go straight on stopped 2 m before the end of it, where changing lanes from a standstill is no longer allowed (`Shift` in `Drive.cs`).
- Changed (`Drive.Highway`): it stops 14 m before the end, where it can still move over; after 8 s without a gap it takes the exit and finds another way.

### 157. Lanes at East College Street and Old Linden Avenue
"PLEASE OBSERVE THE LANE CONNECTION ISSUES AT EAST COLLEGE ST AND OLD LINDEN AVE" (picture)

- Place: Harbor Mesa Plus, (11903, 9975): a corner of 88 degrees where a street with 3 lanes each way becomes one with 2. The corner has no lane markings, nothing tells drivers which lane goes on, and three full lanes stand in front of it.
- 372 joints in Plus and 228 in Harbor Mesa join streets with different numbers of lanes; the straight ones are painted already.
- Being changed: lane lines around such a corner (`RoadBlend.Corner`), cars take turns where a lane ends (`Drive.MayGo`), and the equations count only the lanes that go on (`Junctions.Capacity`).
- Test: `FindStreet --city file --a College --b Linden`, and a picture of the corner.

### 153. A much longer day
"I WANT EACH MINUTE TO LAST WAY LONGER. IN GAME. RIGHT NOW RUSH HOUR IS LIKE 30 SECS EVEN ON 1X AND IT SHOULD BE LIKE 10 MINS ON 1X AND 3 MINS ON 3X. [...] USE MY DESIRED RUSH HOUR TO REAL LIFE TIME FACTOR TO SCALE THE WHOLE DAY", "THERE SHOULD BE MORE HAPPENING PER 5 MINS", "RUSH HOUR STARTS, I SPEED UP TIME TO SEE THE JAMS FORM, AND IN 1 SECOND BASICALLY THE RUSH HOUR PERIOD IS OVER"

- Answered: "LONGER DAYS KEEP GROWTH AND MONEY KEEP THEIR SPEED AND ONLY TIME OF DAY SLOWS DOWN".
- The clock and the calendar are two things now. `City.Clock` (sun, traffic, queues, parking, people outside) runs 20 times slower than before: a day takes 200, 110 and 60 minutes at the three speeds. The calendar (`Day`, `Date`, `Beat`: growth, money, aging, news) keeps its pace.
- Drivers must not learn 20 times more slowly from jams: a second set of queues (`RoadEdge.Plan`, hour `City.PlanHour`) runs a whole day in a month, with the same equations, and only that one teaches them. `RoadEdge.Now` is what stands on the street.
- The clock is saved (format 11). Tests set the hour with `City.SetHour`.
- Tell the user: the night is long as well, over an hour at normal speed.

### 149. Onramps that take only one direction

State 25 December: shipped in 4.3 (fd87690). `Renew` rebuilds the ramp ends the way the user wants: half ramp, then a one-way road that meets the street at a right angle (`Square.Ramps`). Harbor Mesa 12 of 12; Plus all but one place, Center Boulevard at (12110, 15500) and (12490, 15500), where a city park is in the way. The smooth way ramps snap to a street stays, the user likes it.
"ON HARBOR MESA AND PLUS, SOME OF THE INTERCHANGES THE ONRAMP TO THE FREEWAY FROM THE LOCAL STREET ONLY ALLOWS TRAFFIC FROM ONE DIRECTION. AND CARS ON THE OTHER DIRECTION ON THE LOCAL STREET HAVE TO CROSS UNSIGNALIZED OR JUST CAN'T CROSS AT ALL ACROSS THE MEDIAN"

It is nearly all of them (`QaOnramp --city`, picture 2 in `Test report 4.2`):

| | approaches | cannot get on in one direction | must turn left without a signal |
|---|---|---|---|
| Harbor Mesa, 6 interchanges | 12 | 11 | 1 |
| Harbor Mesa Plus, 16 interchanges | 31 | 24 | 7 |

- Cause: they have only the four outer ramps, and where these meet the street the control is `RightOnly` (right in, right out, median closed). The others have no control at all, so cars cross a wide open area.
- The game forces `RightOnly` by itself: `RoadNetwork.cs`, about line 708, for a straight two-way road whose other arms are all ramps, and `RoadExtras.cs:41` refuses signals there. So players fall into the same trap.
- `Demo.cs:42` (`Diamond`) lays the ramps nearly parallel into the street, 190 m from the freeway. `Renew.cs` runs `Gentle` and `RuleLanes`.
- `Ways` says GOOD here because it only asks whether some street reaches each side. Offramps have the same trouble (nobody can turn left off the freeway) and `QaOnramp` does not look at them.
- Plan: (a) a ramp that meets a street at more than about 35 degrees counts as an ordinary arm, with signals on roads and larger, and the player may choose; shallow ones stay right-only. (b) Rebuild the interchanges of both cities as diamonds: ramps end square to the street about 110 m from the freeway, signals, a left-turn lane, an opening in the median. Do it in a tool that `Renew` calls.
- Add the rule to `Test report 4.1/CITY_BUILDING_RULES.md`.
- Done when `QaOnramp` finds nothing in both cities, off and on, and contentment is no worse (`QaMood`: 54 in Harbor Mesa, about 50 in Plus). 1,547 to 6,525 cars a day come from each side, so signals will cost some time.

### 151. Split phasing

State 25 December: shipped in 4.3 (c72e7ee). 30 days in Harbor Mesa: contentment 54.0 to 53.4, trips 33.0 to 34.3 minutes, people 203,178 to 199,510. "Shared green" in the junction menu brings the old way back; nobody has clicked it yet, and the lane tool was not checked.
"INTERSECTIONS WITH A ROAD THAT HAS 3 OR 4 LANES SHOULD BE SPLIT PHASING BY DEFAULT. AKA ONLY ONE DIRECTION GOES AND THEY GET PROTECTED LEFT, RIGHT, AND STRAIGHT"

- Answered: "SPLIT PHASING MEANS 3/4 LANES IN EACH DIRECTION" (Boulevard and the roads with extra lanes).
- Today a round has two halves, one for each axis, each with a left arrow before it if needed (`SignalPhase` in `Signals.cs`: `Group`, `State`, `Arrow`, `UntilGreen`, `Plan`; kept as `Cycle`, `Green`, `Left0`, `Left1`, `Offset`).
- It has to be the same everywhere: the lights the shader draws, the cars, people crossing, buttons, green waves, the arrows in the lane tool, and above all the capacity in `Junctions.cs`, or picture and equations drift apart.
- "By default" means the player can still choose the old way at a junction.
- Each side gets only its own share of the green, so busy junctions can handle less. Measure `QaMood`, `Flows` and `Rush` before and after, in both Harbor Mesas. If contentment drops much, tell the user with numbers instead of quietly changing the rule.

### 152. Cars over medians

State 25 December: shipped in 4.3 (187cf05). Cars whose way was closed look for a new one: 17 such cars in Harbor Mesa, none follows the old way. Maple Bay: 2 of 132 routes still not allowed.
"SOMETIMES CARS STILL CROSS MEDIANS, MAYBE BECAUSE THEIR PATHING ISN'T UPDATED?" The guess fits what was seen:

- 1 of 805 and 5 of 712 vehicles (`Medians`; the version in `Test report 4.2/tests` is newer and has `--up 1`). The worst turn back right across a closed median at a plain joint: Harbor Boulevard at (4496, 459), up to 2.9 m in. `Drivers.TurnBack` forbids that today, so these are probably old routes, saved with the city or made before the road changed. `Life.cs:52` only drops cars whose road is gone. Not proven: check routes against today's rules when a city opens and when a road changes.
- When a street gets a median while cars are on it (`Medians --up 1`), 8 of 629 drove up to 1.3 m inside it, because they slide over to the new lanes only slowly.

### 150. Jams that look made up

State 25 December: open. `QaBrake` in Harbor Mesa: 199 stops, 4% harder than 9 m/s2; the hardest are for a car in the junction, for the destination and for people on foot.
4.4 update. Ramp followers now look across short segments for stopped traffic. Peak braking in ExitFollow fell from 215 to 6.3 m/s². In the saved city, Flow exceeded the severe braking threshold in one run (0.26%) and passed in isolation (0.01%). See final-flow.log and flow-alone.log in Test report 4.4.
"SOMETIMES I ZOOM AND CATCH CARS SLOWING DOWN FOR NO REASON, AND ONLY SLOWING DOWN BECAUSE THE SIM SAYS THERE SHOULD BE A TRAFFIC JAM THERE. THIS IS GENERALLY GOOD BUT CAN WE WORK ON MASKING THIS?"

- The jams stay. What is missing is a reason one can see. `Life.OnRoad` and `Life.Scan` decide how many cars should stand at the end of a road. The exact spot that slows the first car was not found; `Idle` and `Stuck` name cars that stand for no reason.
- Ideas: the first car of a queue only ever stops for something visible (a red light, a full junction, a bus at its stop, somebody parking, a delivery van, road works, a crash); braking runs backward from car to car; queues are built up out of sight and before the picture appears, not in view.
- With the longer day (153) a queue has minutes instead of seconds to build. Look again after that.

---

## Speed

### 156. Frame drops

State 25 December: `Drops` in Plus at 3x: 5% of time lost (4.2: 32%), worst frame 226 ms (603), median 8.3 ms. Left: all lines are rebuilt every 20 days (`Transit.cs:82`, 178 ms), and opening a services map costs 45 to 50 ms.
"THE FRAME DROPS ARE BRUTAL"

- Test: `Drops --city file --speed 1|2|3 --secs 35`: slow frames, with the step that caused each. Harbor Mesa Plus with 538,000 people, without a window:

| | time lost in frames over 33 ms | frames over 100 ms | worst |
|---|---|---|---|
| 4.2, normal speed | 14% | 12 | 251 ms |
| 4.2, fastest | 32% | 36 | 603 ms |
| source now, fastest | 10% | 6 | 266 ms |

- Changed so far: the job market and demand work on whole rows of numbers and on all cores (`Core/Fast.cs`), maps and neighborhood needs on all cores, results of the traffic arrive in pieces.
- Left: starting a round of traffic (`TakeSnap`, up to 250 ms), telling everyone about new traffic, sending out many cars at once, cover maps of the services (80 ms).
- Standstills measured in 4.2 while building: Harbor Mesa up to 1.8 s (drawing a bus line 1.6 s), Plus up to 3.3 s (placing a museum) and 2.6 s (a streetcar line).

---

## Screens and icons

### 140. Loading screen

State 25 December: shipped in 4.3 (2283445). `QaOpen` 0 bad; Harbor Mesa opens in about 11 s, Plus in 15 to 24 s with nothing missing after it.
The user: the game "just shapes the land and then you end up looking at assets loading in for around 15 secs". Show the loading screen longer. Measured on this PC (`QaLoad --city`):

| | loading screen | then buildings appear for | yards and driveways for |
|---|---|---|---|
| Harbor Mesa | 10 s | 8 s at 2 to 28 frames a second | 17 s |
| Harbor Mesa Plus | 20 s | 15 s | 35 s |
| Maple Bay, new land | 2 to 4 s | 1 s | 1 s |

- `Game.Open`, line 96, takes the screen away as soon as the scene exists. Keep it until `Blds.Waiting`, `Crew.Waiting` and at least the yards near the camera (`Yards.Waiting`) are done, with the city paused.
- Nobody needs smooth frames behind it, so give the work more time per frame: `BuildingView.cs:65` allows 22 ms, `YardView.cs:24` 6 ms. That should make the whole wait shorter, not only better hidden.
- Say what is happening ("Putting up the buildings") with a bar that moves, and a longest time, so it can never hang.

### 143. City centers: tooltips

State 25 December: shipped in 4.3 (dd9d3b7). The tip on City center says in short paragraphs what happens inside, in the ring and outside, and for which zones. The zoning colors show while the tool is used. No small picture in the tip. The tip's text was checked, but no picture of it on screen yet (tests can't open it).
"better tooltips on the city center feature. like which zoning types it applies to and how the secondary ring works". The rules as they are in the code:

| Zone | inside the circle | in the ring (1 to 1.6 times the radius) | outside |
|---|---|---|---|
| High-rise mix, High-rise homes, High-rise offices | yes, tallest in the middle | cannot be zoned | cannot be zoned once any center exists |
| Apartments | follow the skyline | one size taller in the inner half of the ring | normal |
| Middle density, Main street | bigger ones have a garage below | the same | parking beside the building |
| Houses, Local shops, industry | no effect | no effect | no effect |

Main downtown up to about 48 floors in the middle, satellite hub half, suburban center a third. At the edge of the circle, heights meet the Apartments around it. The text sits in `Hud.cs:167` (buttons), `Hud.cs:407` (help) and `Tools.cs:74, 100` (hint and label). A small picture in the tip would help.

### 144. City centers: resizing

State 25 December: shipped in 4.3 (dd9d3b7, test `CenterTest`). Works as defined below: circle x 0.6 in Harbor Mesa leaves 93 towers and 1,069 empty plots outside; after 20 days all 93 stand and none changed size, no new high-rise outside; the plots wake up when the circle grows again. The label beside the pointer says so during the drag. Towers outside can still change who lives or works there. Centers still can't be moved.
"define and refine the behavior when a city center is resized". What happens in 4.2 (`QaCenter --part small|big|move|gone|kind|drag`, Harbor Mesa):

- Smaller (radius x 0.6): 1,069 empty high-rise plots lose their zoning. 93 towers now stand outside, up to 42 floors, and stay as they are.
- Bigger again: the zoning does not come back, except with Ctrl+Z.
- Another kind (downtown to suburban): 94 buildings stay far taller than their place now allows.
- Garages appear and vanish at once under about 400 buildings. Nobody loses their home. It takes 15 ms.
- A center cannot be moved, only removed and set again.

To define: towers left outside stay and keep their people, but don't grow and are not replaced by new high-rises; plots outside keep their zoning asleep and wake up when the circle covers them again; while dragging, a label says what will change ("93 towers would be outside"). The same words in the tooltip.

### 145. City centers: the ring

State 25 December: shipped in 4.3 (dd9d3b7). Hold Ctrl and drag from a center or its ring: from none at all to three times the circle, for each center by itself, saved (format 12; older saves get 1.6).
"can you also allow the secondary ring to be adjusted too? maybe with a ctrl+drag type of thing?" In 4.2 it is one constant, `City.Ring = 1.6f` (`Levels.cs:167`), used by `NearCenter`, `Dig`, `Sim.cs:355` and `Tools.cs:99`. Each center gets its own, 1.6 for old saves (format 11); Ctrl and drag changes the ring, a plain drag the circle, and the hint says so. The ring keeps its share when the circle changes.

### 146. "Dirty air"
"dirty air should only show if its really bad". In 4.2 it shows from about 54 of 100 (`Needs.cs:67`, `ShowNeed` 0.36), in 14 neighborhoods of Harbor Mesa and 34 of Plus. With `(f.Air - 0.60f) / 0.3f` it would show from about 71: 2 and 1 (`QaIcons`).

### 147. "No transit"
"no transit should only show if there is not enough parking in the hood OR not enough parking at the destinations those people want to go to".

- `FactsOf(h).Lack` is the share of drivers who find no place. For the destinations, take the average of it weighted by `City.Flow(h, b)`.
- It shows in 21 neighborhoods of Harbor Mesa and 34 of Plus. With the new rule at 10%: 0 and 3. At 5%: 0 and 5.
- The same need also limits how tall people build ("nothing but cars gets people here", `Needs.cs:77`). Change the need itself, so icon, text and limit agree, and look whether cities then grow very differently.

### 148. Bus stops on the map
"on the google maps view to show bus stops when you zoom in enough on transit overlay mode"

- In 4.2 a stop is a ring of a few pixels with a small name (`MapLabels.cs:78, 202`). Give it a proper bus symbol in the color of its line when zoomed in, larger the closer one gets, and streetcar stops their own.
- Found beside it: subway lines break off up close, because taller buildings cover them. They should be drawn on top.

---

## Looks

### 170. Main downtown architecture

"in the main city centers there should be more modern glass-type and unique architecture buildings. the other two lesser centers dont get these."

Give Main downtown a more varied skyline with modern glass facades and distinct silhouettes among the existing buildings. Reserve the new designs for the main circle of `CenterKind.Downtown`. The secondary ring, Satellite hub, Suburban center and ordinary lots keep the existing selection. `NearCenter` alone includes the ring and all three kinds. Preserve the statistical growth rules, capacity and existing saves.

Work handles design and implementation after 159 in an isolated copy. Coordinate shared center code and materials with Personal first. Codex reviews matched views of the three center types, edge and overlapping lots, change of center kind, save and reload, and cost at each graphics preset. Check both the skyline and close-ups, and prove the new variants are absent from the two lesser centers.

### 141. Textures and realism
"make visual upgrades to textures and realism. I like the cartoony look right now but sometimes it can look flat or overly flat colors". So keep the style and add depth, don't turn it photo-real. What looked flat (pictures 3 to 5 in `Test report 4.2`):

- The grass strips and medians: one even yellow-green with hard edges (`road.gdshaderinc:291`). Dry patches, soil at the edge, some leaves.
- White flat roofs and pale factory yards: large and nearly one color. Stains, seams, puddle marks, tire tracks.
- Asphalt: the same gray everywhere. Patches, tar lines, darker lanes where tires run, worn roads that look worn.
- Lawns: too even and too alike from lot to lot.
- From far up, the city turns into one gray-green; more difference between districts would help.
- Shadows in the street are strongly blue.

There are good textures in `assets/textures` already, so no downloads are needed. Low and Medium must stay light. Take pictures before and after from the same places (`Postcards`), measure frame times (`Above`, `Big`). A first pair (medians, asphalt, shadows) was shown to the user on 25 December.

### 142. Tree grates
"if trees are placed right on the sidewalk there should be a little grate at the root like in real life". Street trees come from `City.Along` in `Greenery.cs:72-90`: on streets without a grass strip they stand 0.55 m behind the curb, on the pavement. Trees on paved lots come from `Tree(...)` in `LotOffice.cs`, `LotCity.cs`, `LotCivic.cs`. No grate for trees in grass, and only near the camera.

---

- **253. Left over from version 7.** Turning around only beside the median (238) is in, but nobody was ever seen doing it. In `Onramps` 3 cars braked hard, not looked into. `LaneTest --part cars`: about 13 of 80 cars at a big junction with lanes joined by hand give up on their lane and drive straight on (the same in 6.1.2). `ToolTest`: undo of a circle leaves 3 more zone squares. Harbor Mesa Plus has six freeway ends that lead nowhere, around (14272, 6500), (15312, 6500) and (12300, 16384), with 0 buildings on them. The user's own cities still have their many small police stations: `Renew --police 1` would put one headquarters there; ask first.

## Left over from 7.3 (305 to 310, 29 December)

- **306. Left over from the San Diego of 7.3.** Roads that lie in each other: 952, in 7.2 908; the deepest new ones are ramps at freeways 7.2 did not have. `Ways`: 104 complaints, 7.2 had 95, with 137 interchanges instead of 122. Vista Sorrento Parkway (up to 0.8 m) and Kearny Avenue under ground. No power because no street is near: Old Point Loma Lighthouse, Cabrillo Monument. Squashed circles at 19964,57498 and 28656,69966. The ballpark stands 32 m and One America Plaza 80 m off. State: **open**.
- **307. A car that turns left stands on the Kettner tracks for one red light**, seldom, only when the streets have just got their first cars (`TrackGap --city San Diego --at 24985,57723`: it says how each car got there). State: **open**.
- **308. `TrackGap --in 1`: six cars are called hit** by a train that runs along inside their street, 2.1 m beside them; the same before the changes of 302. Whether the test or the street is wrong is not known. State: **open**.
- **309. `OutLane --lights 1`: 10 of 17 cars get through in the time**, the test wants more; the same before the changes of 302. State: **open**.
- **310. The test `Outside` says "nobody out in the small hours"**, with and without the repair of 303. State: **open**.

## Left over from City Game 8 (what is in 8 stands in `HISTORY.md`)

- **313. More natural disasters.** Earthquakes and wildfires are in 8. Coastal storm, tsunami, flood and mudslides are **not built**; the tornado was dropped. Frame to build on: `Core/Disasters.cs` (damage from 0 to 1, roads that are out, ruins, a letter with three choices, rebuilding). Rules: equations only, one that comes by itself destroys at most 2% of the buildings, the ground never changes, one at a time. Known: the first moment of a wildfire took 14 ms once. State: **open**, to be offered to the user.
- **317. More to decide in a grown city, later.** Visitors drawn by landmarks, chapters for 50,000 to 1 million people, plans drawn now and built later, a slider through the years, rent that matters, short evenings with a broken city, who spent what in a shared city. It has to be understood at a glance: the user found the first ideas "overly complicated". What was dropped for good stands in `HISTORY.md`. Money stops mattering in very big cities (San Diego keeps $2.45 billion a year). State: **open**.
- **314. Ideas for huge cities and for other places**, not built, to look at when speed or a new real city comes up:
  - *Ideas for huge cities (helper, by reading only, sizes are estimates).* For 8, given to `engine`: undo that writes down only what changed (`City.Begin` copies all 76,000 roads for each step, up to 60 steps); a list of changed places beside `RoadsVersion`, road colors first; traffic notes that outlive an edit (`Traffic.cs` 202 counts all ten waves anew after one); ground textures made and sent in batches (`TerrainView.CreateTextures`, about 6 GB of the 28 GB peak at opening); open the place at the camera first and skip repairs on a city this version saved. Later: saving without a stop (measure `SaveGame.Pack` first), zone cells in arrays instead of 9 million objects, land and maps only for owned tiles, far roads and trees by distance.
  - *Bringing in any place or made net.* One text file `.citymap`, one thing a line: head (origin, size, source, license), lines (type or lanes, one-way, name, points with a level each), junctions, areas (zones, water, parks), points, land. Read, cleaned and checked as a whole before anything is laid, with a list the player can click through: put right, changed a lot, cannot work. Moves into the game from `tests/RealCity*`: fitting, freeways, ramps, `Ends`, `Sharp`, `Heights`, `Lay`; from the converter the general rules in `Streets.cs`. Too much for 8: downloads inside the game, OpenStreetMap files directly, buildings and transit from the file, junctions as areas. Starts once `nets` has the new line.
- **320. Small things from the test of the city** (29 December). State: **open**. Look first whether they are still so.
  - (i) Small: icons look the same within a group (power plants, schools, parks); the demand bars don't say which is which; "Not enough money" names no total in text play; the buy-out of a building in the way is a surprise ($1.4M park, $5.7M); undoing a street keeps the fees of the builders; the game does not pause in Settings and How to play.
  - (j) Trains are hard to draw in a dense city (two of three spots refused), and trains of two lines on one track do not wait for each other (from 319).
  - (k) `LmDieguito` and `LmCostaCanyon`: one drive each is blocked by asphalt (`DriveTest`).
  - (l) Signs over the streets found no place in Escondido, Third Avenue and El Cajon (`RealSigns`).
- **323. What the road tests of 8 left over** (29 December; none of them urgent, all of them small). State: **open**.
  - (a) An exit on the left of a freeway that keeps all its lanes (5 into 1 and 5) begins in the middle of the freeway, not at its left edge: `RoadsQa --part splits`, 2 of 122.
  - (b) At "3 part into 2 and 1" one car in 38 leaves its exit lane at the last moment (`PartTest --part cars --only 3_part_into_2_and_1`).
  - (c) Tearing down the wide road before a split leaves the two halves 4 to 8 m beside their place. It only matters to somebody who builds on from there.
  - (d) Widening a freeway: a piece of 110 to 180 m at the end of a merge lane keeps the old width until it is clicked too.
  - (e) Drawing a wider road over an old one only says that there is a road already; it could offer to widen it. Any road drawn onto a freeway is called "Road change" by undo.
  - (f) In 7.3 too: 17 lamps stand on a highway (`Ramps --merge 200`), a car drove into a standing streetcar in a junction of an avenue in 1 of 3 runs (`Loops --road Avenue`), Monroe Avenue in Harbor Mesa is red with 50 of 187 cars to see (`RedMap --edge 10225`), 24 lots there reach up to 1.6 m into a road.
  - (g) Harbor Mesa Plus: an interchange near (14578,6516) and 624 m of road near (3645,16026) are not joined to the city (`Ways`). Mend them when it is renewed.
- **324. San Diego is built anew for 8.** Decided by the user on 29 December ("Rebuild", told to the session that coordinates the tests): the whole county, with real freeway lanes, two-lane ramps, smooth splits, and the new landmarks and signs. State: **open**, waits for the helpers `engine`, `nets` and `landmarks`.
  - Order: `RealCity --whole 1 --days 16` with `whole16.roads` and `whole15.uses`, then `--humble 1`, then the sea, then `Buried --again 1`; through `_engine/work/8/big.ps1`.
  - Must be in it: McParlane & Associates on Viewridge Avenue (`PutMark`); Santa Fe Depot, Central Library and the Shell on their real spots, with power (`BareTest`).
  - Compare with the map of 7.3: `Ways`, `Ground`, `Faults`, `BareTest`, and the crossings at Kettner and West Broadway (`TrackGap`).
  - One San Diego run at a time, with 20 GB of memory free. Look at the disk first (9.2 GB free on 29 December, 20:10). Keep the map of 7.3 until the new one has passed.
  - Tell the coordinating session when the build starts and when it is through. Publishing and installing 8 is not decided: ask the user.
- **Where 8 stands** (30 December, after midnight): everything is merged and tested in `Test Game`, the number is set to 8, history written, source on GitHub as 00be7a99, changes since then (the queues, two tests) not yet. Still to do: save again, export anew, a new trial on GitHub for Linux, then the release (`CLAUDE.md`, "A new version"; the user: "pushed as version 8 with the exe and everything as a release", no further question needed). Texts ready in `_engine/work/8`: `Read me.txt`, `release notes.md`, `put.ps1`; both Harbor Mesas in `_engine/work/8/ready`. Waiting for the user: how much old stuff in the folder may go (2.4, 5 or 10 GB); nothing is deleted without an answer.
- **San Diego 8 is built** (by the session that builds the city, 30 December, 00:35): the city is done, `_engine/work/8/sandiego/SanDiego8.city` (B3BF7C26...). All 23 places stand and have power. Ground over intersections 207 m2 (first build 2,319, old city 236). People 1,267,213 (old 1,279,912), jobs 859,779 (old 738,812). Without power: 3 of 362,431 buildings, no homes. Five signs found no street: Escondido, Third Avenue, El Cajon, La Mesa Village, Vista. The fault (a number that was none in the queues) is found and mended, see `HISTORY.md`; still to do: one long run with a window. Pictures: `_engine/work/8/pics for user`.
- The copies of the helpers are in `_engine/work/8/<name>`. Their `assets` folder is a link to the one of `Test Game`: **remove that link with `cmd /c rmdir` before anybody deletes such a copy**, or the real pictures go with it.

## San Diego (260 to 280, 28 December)

The user, passed on by the other Claude session: "implement a 1:1 recreation of San Diego county? Both as a complete city and as a base terrain map. Pull terrain, road, and zoning data, from relevant web sources. Buildings don't have to be the exact model, just utilize the city center feature as best as you can. Implement a fourth city center that is a "custom city center" that can have a unique hand-drawn shape and a custom max height in meters and a custom curve for height drop off, then use this city center to help you build San Diego. Landmarks like the hotel Del, midway, etc etc should be modeled as custom buildings and added to the base game. If the game's allowed map size is not large enough, increase it." On the release: "Yes release 7.1 bundled with harbor mesa normal and San diego". So nothing is published before San Diego is in it. Questions go through the other session.

- **289. Left over from 7.1** (what is done of 260 to 288 is in `HISTORY.md`, in full). Roads: Ocean Bluff Avenue at Vista Sorrento Parkway, Hancock Street and 10th Avenue stand 20 m beside the map; one branch of the 805 swings out 9 m at the 5; El Camino Real at the 56 is slower in the morning; 140 of 1,938 real traffic lights are no signals; 54 junctions with a little ground over the asphalt. Midway and convention center are dark at night. No inland lakes on the real land. The buttons of the side goals and the tutorial were tested by calls, never with a real mouse. `LotDay --speed 2 --from 7.6 --to 8.1` in Harbor Mesa: 40 to 44% full where the equations say 31 to 48% (office lots fill too slowly before eight). San Diego was opened in the finished game on this PC only: 16.8 GB of memory, 105 s until downtown was on the screen, 46 frames a second out of sight. State: **open**, nobody asked for these yet
- **297. Real and generated road nets without the trouble at joints and curves.** "Can you also think of a way to optimize the game engine to accept these sort of predetermined or computer-generated road networks without all the node connection issues and curves and stuff" (29 December, by the user). State: **asked**, a plan, nothing built. Found (`JointCount --city file`): a piece of road (`RoadEdge.C`, `Curve2`) is one straight line or one arc, so a road that winds is a chain of pieces with a node at every change. San Diego: 76,103 pieces and 65,835 nodes; 30,664 nodes (47 %) are no junction but a joint of one road, at 5,388 of them the road turns at once by more than 3 degrees; of 25,242 pieces under 60 m 19,875 end at a joint. Harbor Mesa: 54 % joints, 34 with a kink. The builder (`RealFit`, `RealMid`, `RealRamps`) spends most of its work on fitting real lines into few arcs. **The plan, in this order:** (1) a road between two junctions is one piece with a line of any number of straights and arcs that run into each other smoothly (367 lines of the source ask a curve only by distance and stay as they are, about 115 in some 38 files look inside it: `ZoneGrid`, `RoadTool`, `Traffic`, `RoadPlanner`, `SaveGame`, `Sync` and others); old cities open as they are, joints go away only in demo cities; needs a new save format; (2) a junction is an area and not a point: several nodes close together (roads with separate directions, ends of ramps, flat angles) make one junction, with its lanes and one set of lights; (3) the way in from the tests to the game: one file with lines, lanes, levels and names for any city, checked and repaired as a whole before anything is built, with a list of what cannot work. Judge each step by `RealCity --odd`, `Faults`, `Ways` and `Drops` on San Diego before and after.
- **264. San Diego as a city.** The user approved the corrected outline on 28 December ("Zone Miramar too. Same outline, but the air base gets buildings instead of open land"): `Final pictures/Version 7.1/San Diego outline.png`. In stages from downtown outward, measured at each: Harbor Mesa Plus (576,000 people) needs 2.6 GB and 9 to 10 s for a traffic count, this area has about 1.4 million people, 7,800 km of streets and 312,000 buildings in the map data. Road data: `_engine/work/san diego/osm.bin.gz`. The user on the streets (28 December): "TELL IT TO ENSURE THAT ROAD SEGMENTS ALL CONNECT PROPERLY AND AVOID SHORT ROAD SEGMENTS UNLESS THATS REAL LIFE". How: `geo.exe <folder> roads name x0 z0 x1 z1` cleans the street net (`tool/Streets.cs`), `RealCity --roads file --file city` (tests) builds it in one go, `Faults` and `Ways` judge it. More wishes (28 December): "BLANK OUT THE CORONADO NORTH ISLAND MILITARY BASE" (the land stays, nothing on it: `Streets.Empty`; zones have to keep out too; Miramar still gets buildings); "MAKE SURE ALL ROADS HAVE THE CORRECT NAMES" (`Streets.CheckNames`: 3,926 right, 5 different, 30 without one in the data; none are invented); an overhead picture of Encinitas in the web map and the normal view; a few preview pictures every 15 to 20 minutes (`Final pictures/San Diego preview`) and word at every milestone. Miramar: "MIRAMAR SHOULD SHOW BUT ROADS DISCONNECT AT THE BORDERS SO CARS ARENT FREELY DRIVIN GIN": real streets and buildings inside, no street of the base joins a street of the city (checks for cut-off streets must not "repair" that); public roads past it or over its land stay joined. First find out what the game does with homes and jobs nobody can reach. How it is built: `geo.exe <folder> roads|uses|transit name x0 z0 x1 z1`, then `RealCity --roads --uses --transit --tiles x,z,nx,nz --file` (tests/RealCity.cs, RealFill.cs, RealFit.cs, RealTransit.cs), without `--tiles` and with `--whole 1` the whole outline. Files with the real map keep only the difference to `assets/land/san-diego.land` since 28 December, so **that file must never change again**. State: the whole outline stands with all of the following in it (build of 28 December, 22:00: 368,500 buildings, 1,407,000 people on day 4 and 1,311,000 on day 16, 747,000 jobs, 464 neighborhoods; 7 to 8 minutes, about 10 GB of memory, file 180 MB, opening it with a window up to 28 GB; `scratchpad\sd\whole7\new.city`). **How to build it**: `geo.exe "<repo>\_engine\work\san diego" roads|uses <name> -20480 -53248 28672 20480` (77 s for both; the last ones are `whole5.roads` and `whole5.uses`), then `cg.ps1 run -Project <copy> -Scene res://tests/RealCity.tscn -Headless -TimeoutSec 1700 -GameArgs '--roads',<file>,'--uses',<file>,'--transit','<...>\all.transit','--whole','1','--days','16','--file',<out.city>`. One area: `area.ps1 -name -tiles 'x,z,nx,nz' ...` beside the tool (downtown is `0,0,2,2`). Checks of the whole outline: 44,275 streets, 41,520 names right, 45 different, 1,727 without one in the data; `Faults`: 853 roads in each other, 1,168 short, 17 buildings on a road, 691 bare asphalt; `Ways`: 103 (47 freeway meets street on the level, 37 interchanges with missing ways, 12 freeways that cross on the level, 4 that end in nothing, 3 that turn into a street). In it: real lot widths (`RealLots.cs`), each real tower (`tool/Skyline.cs`, `RealTowers.cs`: 153 of 156), big buildings away from streets (`tool/Sites.cs`, `RealSites.cs`), landmarks, beaches, lawns, bridges over water (`RealMarks.cs`, `RealWater.cs`, `tool/Ground.cs`, `assets/land/san-diego-ground.land`), ramps and freeway circles (`RealRamps.cs`, `RealMid.cs`), assumed houses where the map has streets but no outlines (`tool/UsesAssumed.cs`, zone plus 100 in the file), large houses, halls, grounds and wealth (`tool/UsesLand.cs`, `UsesWealth.cs`; wealth is an estimate for about 65 neighborhoods), curves in fewer pieces (`RealFit.cs`, `Streets.Bulbs|Crossed|Knit|Flat`), services by need (`tool/Public.cs`, `RealCare.cs`; `--books city` says what a city lacks and costs). Causes found: plot areas were worked out wrongly far from the corner of the map (`Poly.SignedArea`), so only 9 office towers stood in the whole city (now 109; the same downtown at its place in the big map: 10 with the fault, 111 without). Open: neighborhoods without outlines get hardly any flats; bare brown ground in empty blocks (Balboa Park and campuses have lawns and high bridges wide spans since 28 December, 22:00: `Ground.cs`, `RoadView.SpanAt`); six landmarks without a street; two hotel towers on the bay; the budget leaves $2.7 billion a year, far too easy; freeway interchanges with missing ways (5 and 78, 5 and 56, 5 and 76, coast; 163 and 5 downtown); about 165 gas plants for the whole city; 177 streets more than 5 m off the map somewhere, 23 m at worst. Left out on purpose: `UsesBare.cs` of the helper "ucsd", which did the same as the assumed houses
- **278. Unfinished helper work on San Diego.** Five helpers stopped on 28 December, their last step never answered (probably a permission prompt); copies in `%TEMP%\claude\s\646452069850\scratchpad\help\<name>`: `game` against `base`, `tool` against `toolbase` (`take.ps1 -from <name>` takes one in). (a) `islands`, Miramar as closed ground: the only one with work of its own. New `src/Core/Bases.cs` (`City.Enclose`, `MarkClosed`, `Building.Base`, `RoadEdge.Closed`) and changes in 13 files of `Core`, `Multi/Sync.cs` and `UI/Hud.cs`: a base has real streets and buildings, its homes and jobs are not the city's, it has its own power and water, nothing there grows or burns, its cars stay inside. Not known whether it builds, no test, and `RealFill`/`RealCity` do not use it yet (cut the streets at the fence, `Enclose` its buildings). Its base is from 20:15, so `Sim.cs`, `Traffic.cs`, `Hoods.cs`, `SaveGame.cs` have to be merged by hand. **Decided by the user on 28 December: "They should stay out. Just visual."** Its people and jobs stay out of every number of the city; it is scenery: real streets and buildings, runways as open ground, nothing joined to the city's streets, no cars needed inside. So less than what the copy does is enough (b) `mid`, streets that meet at a narrow angle: all it had done is in the project; missing is the squared junction (bend the smaller street so that it arrives closer to a right angle) and its check. (c) `bay`, freeway interchanges with missing ways and the airport (no runway): nothing changed, only `Faults` and `Ways` run before the work. (d) `elevated`, the Blue Line to UTC on its bridges, and (e) `stations`, platforms at their real spots, station buildings that stand on roads: nothing changed. The last two both belong in `tests/RealTransit.cs`: one after the other
  - **Handover, 28 December, 23:16.** All five helpers are stopped, no program runs. Their copies are in `help\<name>` of the scratchpad of this session, source from about 20:00 (only `mid` is newer). Nothing of theirs is in the project beyond what was merged before 20:30, and nothing of it has run in the game:
  - **Taken in on 28 December, 23:50.** Miramar: `Bases.cs` merged, `Streets.cs` cuts the streets of the base off (relation 253814), `RealFill.Closed` makes its buildings closed ground, the big traffic count leaves them out; `IslandTest --case save` on a city without a base says that nothing of the city changes. Raised trolley stations: `RaisedStops.cs`, `RealViaduct.cs` merged; at UTC six stations, all with stairs. Fast roads with crossings and under 50 mph (East Harbor Drive) are streets now. Still open: `stations` (platforms beside the track), `Stubs()` and the 52, 54, 94, 78, airport and runway
    - `islands` (Miramar): `game\src\Core\Bases.cs`, `game\tests\IslandTest.cs` new; `Building.Base` and small edits in `Building.cs`, `Sim.cs`, `Hud.cs`. It was in the middle of a test; no result, no report. Decided: "They should stay out. Just visual."
    - `bay` (freeways): no code. Found in the map data: line 40 of `Streets.cs` makes every trunk road with `expressway=yes` or 55 mph a freeway, so Friars Road, Silver Strand Boulevard, the 76, East Harbor Drive and Fairmount Avenue are freeways although they have signals; `Stubs()` probably eats freeways back from the outline (52, 54, 94, 78 end 11 to 40 km before the edge). A "Friars Road" viaduct over the 805 and the 15 that the map does not have was in the build of 19:52: check the new one. No airport building or runway exists in the game. Neither fix is written.
    - `mid`: its work is merged; a check for squared junctions (`tool\Square.cs`, two lines in `tool\Streets.cs`) was just begun, untested, no report.
    - `elevated` (trolley bridges, Blue Line to UTC): `game\src\Rail\RaisedStops.cs`, `game\tests\RealViaduct.cs` new, small edits in `Game.cs` and `RealTransit.cs`; builds, never run. First: `el.ps1 -name elevutc -tiles '-1,-4,2,2' -fill -days 1`.
    - `stations`: `game\src\Core\TrackStops.cs` new, edits in `Game.cs`, `Lines.cs`, `Sync.cs`, `Transit.cs`, `Rails.cs`, `Life.cs`; does not build (4 errors: `StopRenderer.cs` lacks `Pad`, `PadIn`, `PadOut`, `PadDeck`). Idea: a building only where one fits within 20 m, else a platform 3.85 to 5.95 m from the middle of the tracks; the platforms drawn now begin at 3.1 m, inside the train.
    - `base` folders have no `project.godot`, so tests in them hang until their time limit.
- **Data, nothing downloaded yet.** Elevation: USGS, public domain, asks for a credit. Roads: OpenStreetMap (ODbL: credit in the game, a changed copy of the data stays under ODbL) or the US Census (free, credit, but no lanes and no one-way). Land use: SANDAG 2025, 125,585 areas (SanGIS terms: redistribution discouraged but not prohibited, changed data must be called changed)
- **The area** (the user, 28 December): not the whole county. The city of San Diego south of the 56 out to its own limits, all of National City ("Actually include national city but nothing south. No chula vista"), Coronado, Poway; north of the 56 only what lies within 5 miles of the coast, narrowing from Carlsbad to 1 mile at Oceanside. Out: Otay Mesa, San Ysidro, Chula Vista. Around it real land without a city, with the highways leading on. An outline picture goes to the user before any streets are built
- **The data**: the user said yes to the downloads (28 December, at most 1.8 GB). Raw files in `_engine/work/san diego/raw`, the reader in `tool` beside it. OpenStreetMap is used with a credit in the game, and the changed road data stays free to use. SANDAG and SanGIS (the user, through the other session, 29 December: "Credit"): the finished city goes into 7.1 and names them as sources, as changed data that is no product of theirs; their raw files and the `.uses` files made from them go neither into Git nor into a release. The credit is in How to play, "Where San Diego is from", and in `assets/land/README.txt`
- **266. Outside areas, for every city.** "For the outside connections at that south side can you model the typical work/home numbers for that area? [...] Do the same for the north border up to oc and La and also the eastern side", and "revamp the outside connections feature to support this because I would like to do this for other cities asw". Named areas behind the border: workers who come in, jobs open to people from the city, extra time, the exits that lead there, traffic passing through between two areas. The player can make and change them. Automatic as today by default; saved cities must not jump. Commuting numbers need their own OK before a download. How: `src/Core/Beyond.cs`, `src/UI/HudOutside.cs` (Money or People and work, "Outside the city"), test `BeyondTest`. Each area has a name, jobs, workers, minutes; each road off the map leads to the area with the nearest stored spot. Without areas everything is as before. San Diego has four (`RealFill.Around`): South Bay and Tijuana 118,000 come in and 30,000 go, East County 94,000 and 30,000, North County and Riverside 124,000 and 54,000, Orange County and Los Angeles 14,000 and 18,000, shrunk by the people the city has against 1.5 million. Sources: LODES 2023 by socialexplorer.com, SANDAG 2016 to 2020, EDD, Caltrans 2013; the shares inside the outline are estimates, Tijuana, Camp Pendleton and North County are weak. State: the equations, saving, sharing and the window are built, the test is good. Open: seconds from each neighborhood to each area (`TrafficResult.HoodOut` is empty, so the nearest road counts), cars of those who come in, traffic passing only between different areas, pictures of the window
- **270. From a play report** (another AI, passed on 28 December): the waterfront park says only "in the water" or "its back has to face the water", not how close and which way round; "150 with a job" beside "108 jobs" needs a word of explanation; a grid preview once took seconds. State: the first two are in the source (the park says how far the shore is and which way round, "Residents with a job" is explained), built, not looked at in the game. The slow grid preview was not looked into
- **272. Transit in San Diego.** "Try to match Transit as well, mainly the trolley and the coaster and major bus lines. Spend extra time on areas around transit station like UCSD, Westfield mall, etc" (28 December). Tracks, stops and bus routes from OpenStreetMap (`tool/Transit.cs`, `all.transit`), laid by `tests/RealTransit.cs`. A train line can stop at a platform beside the track without a station building (`StopInst`, `City.TrackStops`). State: 109 km of track, Blue 25 stops, Green 20, Orange 11, Silver 9, Coaster 8, 19 bus lines, all run. Lines end at the last station inside the outline. Open: 6 crossings at a wrong height, heights that do not fit at 178 points, the Blue Line to UTC on its bridges, 14 of 16 station buildings more than 30 m off, platforms of 56 m that reach into streets, minutes between vehicles are from memory
- **282. Mission Valley and brush.** "ADD A TREE AND BUSH BRUSH IF ONE DOES NOT EXIST. LOOK UP A FEW PHOTOS OF MISSION VALLEY AND YOU WILL SEE THAT THERE ARE SHRUBS AND THE CREEK/RIVER ITSELF IS HEAVILY FORESTED" (28 December). The brush exists (Trees: ten kinds, size, density, height). San Diego: `Uses.cs` marks wood 202, river forest 206 and scrub 207; `RealFill.Wild` plants them, and scrub on steep land the map says nothing about. The ground shader paints chaparral on canyon sides of the real San Diego instead of bare earth (`real` in `env_ground_dry.gdshaderinc`). State: river seen in pictures and good; the slopes with the new shader not looked at yet
- **285. Three times less work for the processor.** "ok now work on making the game 3x as efficient computation wise. there are definitely things to be cleaned up with the engine. cpu is the main issue right now" and "i mean i stillwant those features" (28 December): **no feature goes for it.** Measured with `Drops --city whole9/humble.city --speed 1 --secs 40` (whole San Diego, 1.24 million people). In 7.1: (a) a traffic count sends only 2 of its 10 waves anew and keeps the others (`BigCount.cs`, `WaveNote`, `City.AllWaves` for the old way, `City.WavesCounted`), on half the processors, and rests twice as long as it took (`City.NoRest` for tests); shares of walking, riding and driving agree with the old way within 0.1 points, for 110 instead of 550 seconds of processor time; (b) services, builders and the aging of buildings in parts, one a frame; (c) trips over a road are looked through every 6 seconds and not for each car (`Life.Choice`); (d) road colors a few roads a frame (`Game.PaintSome`); (e) yards only within sight of the camera (`YardView.Line`); (f) changed ground at most two tiles a frame, far away one every half second (`TerrainView.UploadDirty`); (g) level crossings and schools are looked up by place. `City.Lapse("name")` times the rest of a method for `Drops`. **29 December, 1:25, whole San Diego at speed 1 with helpers running beside it: median frame 57 to 8.1 ms, 1 in 100 over 371 to 55 ms, worst 2,231 to 171 ms, 15.0 to 4.0 processors busy.** What did it: distant blocks no longer look through all their buildings in every frame (`BuildingView.Block.Lone`), the shuffle of neighborhoods goes one round a frame (`MoreShapes`), cars for an exit come from the same sample of trips as all others (`Life.ForLine`). Left: a frame of 40 to 80 ms now and then (freeways after a count, `HoodCensus`, `snap near stops`). **San Diego's junctions, 29 December, 1:55:** in the converted city a ramp could only join a street with right turns, so real traffic lights at freeway exits were missing and nobody turned left there; streets meeting at less than 32 degrees counted as a merge, without signals. Now `RealCity.Ends` ends such ramps in a one-way street and `Sharp` bends the lesser street a little; `Lamps` counts the real lights that are no signals (Encinitas: 10 of 84 before, 0 now). `Streets.Islands` in the converter leaves out a branch around a small island, found at 101 and Leucadia. Seen by the way in `Street --why 1`, in older versions too, from run to run: one pair of cars stands 4 m apart where a road goes over into the next (node without control). **Heights, 29 December, 2:15:** where the map does not say which of two roads is above, the build guessed, sometimes against the next crossing of the same two, and both rose up to 25 m (India and State Street at I-5); now it looks along both roads, then at how they cross close by, and a ramp goes with its freeway (downtown: 28 pieces too steep before, 2 now). `Over` lets a bridge go on until the road below is behind it (Harbor Drive lay 5.4 m under a bank). **For later:** a guest who joins the real San Diego gets a few squares of plots and heights that differ (8 of 70,000 in the downtown area after one opening and saving, 384 before it; Harbor Mesa 0); the comparing in play repairs them
- **287. Models with missing faces, weak landmarks, UCSD, footpaths.** "a ton of models all over the map have missing faces and details. additionally, a lot of the landmarks you added are half-assed. fix those and also work on making ucsd more recognizable and accurate. add footpaths" and "use subagents for the models and ucsd/landmarks" (28 December). Which landmarks: "basically all of them" (29 December), so every one is gone through. Done in the source on 29 December: all landmarks drawn anew (`LotLandmarkA.cs` to `D`), 17 building files with sides closed and details added, UCSD with 198 of its 226 halls, Library Walk, footpaths and groves (`LotCampus.cs`, `RealCampus.cs`). **Found in the pictures:** the Star of India lay on a bank of sand, as every street built beside a ship filled the sea under it (`HoldLots`, in every city); fixed, and the real sea bed put back in the finished city (`RealCity --sea 1`). **The finished city** is `San Diego 29 December.city` in `San Diego test` (`whole12`, then `--humble 1`, `--sea 1` and `Buried --again 1`): 1,267,628 people, it holds; ground over the edge of a road by more than half a meter at 11 of 76,339 pieces, at most 0.8 m; 94 junctions with five and more arms. Weak spots left: the back of `UcPortal` is plain, some big roofs are bare, the Midway and the glass of the convention center are dark at night, two dead ends run into Library Walk, brick schools and fire stations stand on the campus, small apartment houses in Balboa Park, several stations are only a platform because a road is in the way. The gaps in the Botanical Building are its slats. `Menus` complains twice about "Landmarks 2/23". Test: `Holes` (open faces of every building). Cause of many: hedges wound the wrong way round (`LotParts.cs`), sides left open where another lot was expected (`OpenSides.cs` closes them)
  - **What counts for 285 is that it runs smoothly** (the user, 29 December: "im okay with it using 15 cores if its smooth"). Many busy processors are fine on this PC; long and uneven frames are not. So measure by the median frame, 1 in 100 and the worst frame first, and move work off the main thread rather than leave it out. The traffic count may use more processors again if frames stay even. Low and Medium still have to stay light for weaker PCs
  - **State of 285, 29 December, 3:15** (whole San Diego, Ultra, speed 1, downtown, nothing else running, 40 s): median frame 57 to 9.6 ms, 1 in 100 over 371 to 45 ms, worst 2,231 to 155 ms, processors busy 15 to about 4 (1.3 to 1.9 between traffic counts). Medium: median 6.9, 1 in 100 over 23 ms, once 943 ms (the first traffic result after opening, `Hoods.WarmUp`). New since the morning: what the city changes by itself is shown a few times a second (`City.Calmly`, `Growing`), a car for a road is looked for over several frames (`Life.Choice`), a detour around a median instead of a new route across the county (`City.Mended`; about 3 in 100 cars looked at find none and are not drawn), stops for the traffic count on its own thread, power and water networks only when roads change. **Left:** the copy of the city for the count (108 ms, every 30 s), the first fire (130 ms, once), `UpdateHoods` 62, `UpdateNoise` 54, `Enroll` 49, `UpdateLand` 48, `Supplies` 48, `Incidents` 42 ms, each about every 30 s. Low: median 6.9 ms, once 935 ms (the first traffic result). **Flying** (`--move 1`, Ultra) 30.7 to 14.0 ms in the median, frames over 33 ms from 474 in 40 s to 20 in 20 s: the ground told the renderer about every tile again for each metre the camera moved (`TerrainView.Select`), and a tile of yards was laid out in one go (`YardView.Go`, now in pieces). In `FastPan` on Harbor Mesa 12 to 17% of the cars are missing in the middle of a fast flight (11 to 14% before), 5 to 8% just after it (3 to 5% before), changing from run to run. **Also fixed:** on a street shorter than a few metres a car that looked for a parking place stopped all traffic with an error (`Life.FindBay`); San Diego has such streets
  - *Kept from the temp folders*: cities that existed nowhere else in `_engine/backups/Cities from temp folders, 29 December`, unmerged source of helpers in `_engine/work/held 28 December` (274 is `push`, its base `push base`) and `held 29 December`
- **273. Convention Center** "like the real one with the round building elements": built (`LotLandmark.cs`), looked at from the street, the bay and above. Open: its card picture (`UniqueBake`)
- **274. No long stops in a vast city.** A helper's work, **not merged on purpose**: `_engine/work/held 28 December/push` against `push base` beside it. Whole San Diego at speed 3: worst frame 4,466 to 407 ms, frames over 300 ms 34 of 398 to 6 of 742, median 82 to 64 ms, opening about 110 s before and after. New: `RoadPush.cs` (road colors in rounds), `Core/Slowly.cs` (steps of the simulation in slices and on other threads over 12,000 buildings). Before merging: days run about a third slower there (let `Tick` start the next job while time is left), Harbor Mesa Plus measured slower (median 19.7 to 28 to 31 ms, on a busy PC: run `Drops` alone, old and new), building or bulldozing while a slice runs and saving in the middle of one are untested. Still slow after it: ground upload, road views, `Rush` over all roads in every frame, 240 to 330 MB of garbage a second, plots at opening (26 s)
- **275. Faster traffic count for vast cities.** From 25,000 pieces of road (`City.BigFrom`) `Core/BigCount.cs` counts instead of `Traffic.cs`: about 25 to 45 s for the whole of San Diego where the old one was not done after 95 s; numbers within 0.3% in all, single roads 0.8 to 2% on average. Smaller cities get the same numbers bit for bit. Test: `CountTime --city --runs --save --with --big n`. Open: `UpdateHoods` may be why a full San Diego takes minutes to open; a big city gets too few neighborhoods (`Reshape` splits one a round); 39% jobless and 84-minute commutes in that measurement, cause unknown; not measured with transit
- **265. Lots at normal speed.** (Largely solved with 267: the limit on cars counted those on freeways, so on Ultra nobody was ever sent.) `LotDay --speed 2 --from 7.6 --to 8.1` complains: the lots began too full (44% where the equations said 31%) and stayed level. To be looked at before the release
## Found in testing

| # | What | Details |
|---|---|---|
| 158 | Error in the parking step | Shipped in 4.3. An index out of range each time parking is worked out near an oddly shaped row house lot; cars and people then stand still. In the player's Harbor Mesa at (4912, 2712). Cause: a drive was removed but its bays still pointed at it (`LotDrives.cs:78`). `QaBays --bent 1` is ok six times |
| 159 | Small towns tear themselves down | Maple Bay, untouched, goes from 11,715 people to 8,476 in 4 days, then to 13,500; out of work jumps to 12.6%, contentment falls from 55 to 37. Dozens of full apartment houses are replaced by bigger ones at the same time (`QaSwing`). `Sim.cs`, `TryGrow`, may build on any lived-in lot, and what holds growth back only works from 20,000 people. Limit how many homes may go at once. Not known whether 4.1 did the same |
| 160 | Dark slabs and a checkered strip | At the gas plant in Harbor Mesa, (5184, 7340), picture 6. That lot lies 6 m over the road |
| 161 | The view direction becomes invalid | `Playtest --part play` prints "Vector3 cannot be normalized" 4,128 times from `Game.PointAtGround`, right after switching to 3x in a new suburb. Cause not looked for; it may be the test |
| 162 | A queue that is missing at the first look | `Rush --boost 1.5`: at (4940, 3500) 242 cars should stand, and none did |
| 164 | Highways, ramps and streets close together | Still make junctions that lie in each other: 55 places in 9 random towns, most at ramps (`QaBuild`) |
| 165 | Streetcars wait over a minute | At red lights and behind queues, up to 93 s (`Trams`) |
| 166 | Demolishing | Near junctions 5 to 9% of the asphalt cannot be pointed at (another point of the road works); two tracks on top of each other cannot be told apart with the mouse; the leveled ground of a stadium or station stays |
| 167 | "How to play" names two wrong places | The crosswalk is under Roads, Junctions (the text says Extras), through traffic is in the Money window (the text says Land). Noted for 4.1, not checked since |
| 168 | Undo and saving change a few things | 23 small differences after undo, 15 after saving, in random towns (`QaBuild`) |
| 169 | Dark red roads with hardly any cars waiting | Up to 32 of 36,000 directions in Plus: ramps and roads before signals where the equations say full but the queue is short (`RedMap`). Look again after 153 |

**Not tested yet, or not finished:** `QaLines`, `QaBrake`, `Stuck`, `Idle`, `Mega` past the first stage, buying land while playing, going broke, low graphics, small windows, a town played by hand from the start to 20,000 people.

## Older wishes, never quite closed

| # | What | State |
|---|---|---|
| 4 | Queues at jammed junctions should match the numbers better | much better since 3.6; look again after 153 |
| 6, 9, 23, 24 | Freeform roads; zone box on a tilted grid; cars sinking into lots; jaywalking only on Streets | built, never checked on their own |
| 18 | Run faster, with before and after numbers | goes on in 156 |
| 117 to 121 | Bare patch of asphalt where two roads part at a narrow angle; very short pieces of road in the demo cities | a few left, see below |

## Known faults, left alone

From the notes of 24 and 25 December 2026. Most old ones were not checked again.

| Where | What |
|---|---|
| Parking | `LineTest`: "nowhere to park at work makes riders" says BAD. The rule works, but weaker than in 3.8 |
| Parking | A few cars brush a parked one, big trucks often do in narrow alleys (`Kerb`) |
| Driving | About 1 in 200 trucks turns around on the highway beside Lincoln Drive; hard braking where a ramp ends at an avenue with lights |
| Driving | Two cars now and then brush each other where ramps join the diverging diamond |
| Streetcars | One jumps about 1 m once in a while in the loop on a boulevard |
| People | They cross two avenues in the middle of a block when both ends have only two arms (`Checks --only walk`); nobody waits on train platforms; adults only outside |
| Roads | Harbor Mesa has about 22 very short pieces and 27 places where two roads touch, Plus about 70 and 83 (`Faults`); where two streets part at a narrow angle the asphalt is one bare patch |
| Roads | In very steep hills some ground pokes through a highway beside a ramp; street lamps in some driveways |
| Roads | Harbor Mesa: 19 roads have a little ground over the asphalt (`Ground`); about 12 lots lie more than 1 m on a road, 4 of them parks or services, one unexplained at (4445,2829) |
| Land | A faint crease where bought land begins, on the maps Lakes and SanDiegoCoast |
| Harbor Mesa Plus | 35 minutes to work, mood about 50; one street net at (3950,15400) only reaches the rest by freeway |
| Subway | Raised blocks hide parts of the line downtown; a "No water" label can cover a station's name; a small open ring where tunnel meets platform hall |
| Undo | Undoing a road across town and a roundabout leaves 1 or 2 plots different (`ToolTest`) |
| Traffic | A road shows cars a day and cars this hour on two different scales; only explained in the tips. Some ramps in Harbor Mesa stay overloaded, for example (4918,7535) and (4770,234) |
| Speed | 0.85 s at the very first road click, up to 0.78 s while demolishing several towers in a row |
