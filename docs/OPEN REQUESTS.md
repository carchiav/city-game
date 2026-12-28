# City Game: open requests

Version 6.1.2 (more than three players, a chat that scrolls, colors that come back) is on GitHub as v6.1.2 since 27 December 2026, with the game for Windows, Mac and Linux, the room server, and Harbor Mesa as a test city. It is installed on this PC, and the room server took it by itself.

## How this file works

- **Three files, no others.** `CLAUDE.md` says how to work here, this file what is open, `HISTORY.md` what was done and why. Nobody writes handoff files any more: whoever stops in the middle writes the state into the entry here.
- **Whoever tests** adds what they find under "Found in testing", with the next free number: what one sees, where (city, coordinates), how to repeat it, the cause if known, and when it counts as fixed. Pictures and tests go into a folder `Test report <version>`, not the text.
- **Whoever fixes** keeps the state in the table right, and moves the entry to `HISTORY.md` in a line or two once it is built, tested and in a version the user can play.
- States: **open**, **in work**, **in the source** (built and checked, not in the installed game yet), **asked** (needs an answer from the user).
- Lines in quotes are the user's own words. The user's rule: "THE GOAL IS NOT ZERO ISSUES WITH A SPECIFIC GAME ELEMENT, IT IS JUST TO ADDRESS MY SPECIFIC PROBLEM AND FIX IT WELL."
- Next free number: 253.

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

## Found in testing

| # | What | Details |
|---|---|---|
| 158 | Error in the parking step | Shipped in 4.3. An index out of range each time parking is worked out near an oddly shaped row house lot; cars and people then stand still. In the player's Harbor Mesa at (4912, 2712). Cause: a drive was removed but its bays still pointed at it (`LotDrives.cs:78`). `QaBays --bent 1` is ok six times |
| 159 | Small towns tear themselves down | Maple Bay, untouched, goes from 11,715 people to 8,476 in 4 days, then to 13,500; out of work jumps to 12.6%, contentment falls from 55 to 37. Dozens of full apartment houses are replaced by bigger ones at the same time (`QaSwing`). `Sim.cs`, `TryGrow`, may build on any lived-in lot, and what holds growth back only works from 20,000 people. Limit how many homes may go at once. Not known whether 4.1 did the same |
| 160 | Dark slabs and a checkered strip | At the gas plant in Harbor Mesa, (5184, 7340), picture 6. That lot lies 6 m over the road |
| 161 | The view direction becomes invalid | `Playtest --part play` prints "Vector3 cannot be normalized" 4,128 times from `Game.PointAtGround`, right after switching to 3x in a new suburb. Cause not looked for; it may be the test |
| 162 | A queue that is missing at the first look | `Rush --boost 1.5`: at (4940, 3500) 242 cars should stand, and none did |
| 163 | About ten police posts within a few blocks | Downtown Harbor Mesa. It only looks odd |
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

## Traffic on the map and in the streets (227 to 230, 27 December 2026; in the source, not in a version yet)
- **227. Red on the map, empty road** (Highway 8 between Highway 63 and Magnolia Boulevard, Harbor Mesa Plus, 17:00). Two causes: the color counted everybody who wants to use a road, also those a jam further back keeps away (2,374 an hour want it, 1,261 get there); and nobody was put on a freeway when a road up to six pieces further on was full ("jam ahead"), so it had 0 of its 13 cars. Now `City.Busy(e, w)` and `Reaches` (`Rush.cs`) count who gets there, for the map, the traffic view, waves; `Life.Bare` fills such a freeway. Red freeway with hardly a car: 3.4 km before, 0.2 km now (at 8:00 10.1 and 0.2). See also 154 and 169.
- **228. One red lane on the map, all lanes slow in the streets**: the line for an exit was spread over the whole freeway. Now it stands in the lane of the exit, near and far (`Life/ExitLine.cs`, `FarCars.cs`, `Creep1`), and the others drive past. On Highway 97: about 43 cars in the exit lane for the 49 the equations have there; the innermost lane went from 5 to 11 m/s and more. In the lane right beside the line some still stop who want to get into it.
- **229. A full merge lane that stands for ever**: nobody let anybody in below 4 m/s. Now drivers take turns, one each (`Life.LetMerge`, `Drive.cs`). Test `MergeJam`: before 0 of 8 got in within three minutes, now 8 of 8, the longest wait 15 s, the freeway loses 5 to 10 percent.
- **230. Traffic lights: green for whoever needs it, green waves, and routes that know about both** (asked by the user). Looked over with the new test `Lights`. Good already: with little cross traffic a main road gets more of the green and 1.3 to 1.6 times as many cars through an hour as with the same traffic from all sides, in the equations and with driven cars alike (1.33 and 1.33 on a Boulevard, 1.52 and 1.57 on an Avenue). Changed (`Core/GreenWaves.cs`): waves are timed for the speed cars really drive and weigh both directions, the busier one more; in Harbor Mesa cars wait 13 s for green on average instead of 16 (17 without any waves). All lights of a road keep exactly the same round (up to 5 s of difference were let pass, and the wave was gone after a few minutes). And the routes know now how long the red is and whether a wave brings people there: up to 6.1.2 every light cost them nine seconds. The average light still costs about that much (`0.6f * red`). Two directions that take turns (roads with 3 or 4 lanes each way) can have a wave only one way; the other one waits about as long as without waves. Switch for tests: `City.OldWaves`. People crossing: as before (6 runs, 21 cars that come too close against 25).
- To compare with before: `City.OldWish`, `Life.OldLines`, `Life.OldMerge`. Test `MapStreets` (`--city file --edge id,id --hour 17 --out folder`).

## Wanted for 6.1.3 (231 to 239, 27 December 2026)

**This release is called City Game 7 (the user's wish). Version 7.0 is set in the source since 27 December, 5 pm; the steps left are those under "A new version" in `CLAUDE.md`.**

**Where 6.1.3 stands (27 December, 3 pm; handed to another chat).** A first build of 6.1.3 (commit 6b2f9b59) is on GitHub as a pre-release: not signed, offered to nobody. It is held back until 231 to 239 are in; then everything is built again and that pre-release and its tag are replaced. What it fixed is 227 to 230 above. The table of states:

| # | State |
|---|---|
| 231 | in the source. Icons only at the spot that jams: Harbor Mesa 62 to about 10, Plus 95 to 10. Test `JamCount` |
| 232, 251 | in the source. Bends are no turns (`JustBends`); something long goes around a corner with its axles on the line (`OnAxles`), and cars pass beside it where there is room, else the lanes take turns (`TruckTurns`). Tests `CurveJam`, `TruckTurn`: at a double left 129 get through where 112 did, and nobody touches |
| 233, 235, 236 | in the source, pictures looked at (`SevenLook`). The congestion bar in the road panel now follows this hour as well |
| 234 | in the source (`City.CheckSite`, `OverBend`, `ClearCorners`, test `Corners`): 7 lots in Harbor Mesa and 19 in Plus stood over the sidewalk of a bend, now none; no building was lost |
| 237, 239 | in the source. A freeway that flows lets cars in as well (`LetMerge`, `Eases`). `MergeJam` from 1.2 to 27 m/s: 8 of 8 get in at every speed (at 9 m/s it was 3), nobody waits longer than 6 s at speed. `Onramps` good in both cities; 3 cars still braked hard, not looked into |
| 238 | in the source, but never seen at work: no car turned back in the test |
| 240 | in the source (`Rush.cs` `ParkFar`, test `ParkFarTest`): where nothing is free within 400 m, every second driver walks up to 650 m, from the streets, lots and garages next door. Drivers who find nothing: 0.33 to 0.17% in Harbor Mesa, 0.39 to 0.20% in Plus; neighborhoods short of places in Plus 41 to 27 |
| 241 | in the source and measured (`Greens`, `Signals.cs` `Least`) |
| 242 | in the source (table `Core/Special.cs`, drawings `Buildings/LotUnique.cs`, tab `Unique`, key O): 28 buildings, one of each in a city, for real money. Cards show pictures from `assets/unique` (made by `UniqueBake`). Test `UniqueTest` |
| 243 | in the source (`ZoneCell.Only`, `Lots.CanAsk`, small button `Exact type` at the right end of the zone tray). Saves are format 13 since then. Test `ExactType` |
| 246 | in the source: what wealth does to homes and small shops of low and medium zones in `Buildings/LotWealth.cs`, 11 odd buildings in `Buildings/LotRare.cs` (one in 42 tries where none of the kind is near, about one in 140 buildings; `City.OddOne`). They come only where something new is built |
| 252 | in the source (`Look.PoliceHQ`, `Renew --police 1`): one headquarters takes the place of 52 small stations in Harbor Mesa (51 in Plus), crime goes from 4.2 to 4.4 (4.6 to 4.7). The user's own cities keep their stations until the user says so |
| 244, 245, 247 | in the source and tested (`TreeBrushTest`, `Weave --part rules`) |
| 248 | in the source (`RushLane.cs`, `Life/RushLanes.cs`, test `FlexLane`), with a step in How to play |
| 249 | in the source (`Traffic.cs` `Fare`, test `LiftFare`): driving falls by 1.6 to 1.8 points in both Harbor Mesas, riding rises by 1.0 to 1.2. Words are in |
| 250 | in the source (`LaneRules.Shared`, test `ArrowTest`): about 231 false left arrows in Harbor Mesa, now none; turning around no longer shows as a left arrow either |

Plan for 231: show the icon only where the jam is, once for each bottleneck, in the neighborhood that holds the spot (or the nearest). Neighborhoods that are only slowed get a line in their panel (trips take 2.0 times as long, most lost on X). What slow trips cost a neighborhood stays as it is. `Needs.cs`, `HoodView.cs`, `Press.cs`, `HudHelp.cs`, `HudTips.cs`; test `Crush` expects the need in a jammed town. `JamCount --city file` counts icons and what they blame.

How 232 works (`Drive.cs`): a bend with nothing else meeting it is no turn, lanes are kept (`JustBends`); nobody goes around a tight one beside a long truck (`TruckBeside`). 238: `WideTurnBack`, and `AnyWay` for who finds no other arm. `Life.OldBends` is the old way for tests.

Where to look: 233 `MapMode.cs` (`PickStop`, `Halt`, `ShowStop`; a station is hit only within 18 pixels of the platform, which lies 12 m down, and its own symbol is drawn elsewhere, `MapLabels.Halts` skips it). 234 `City.cs` `FreeCorners` leaves service buildings alone, and the check for placing them (near `RoadMesher.BendArc`) counts the asphalt, not the sidewalk. 235 `Life.Pace`, `MonthSeconds`, `City.Speed` (clamped to 3 in `Sim.cs`, `Sync.cs`, `Life.cs`, `Game.cs`), buttons in `Hud.cs`, tips, help, player guide. 236 `Hud.cs`, "Vehicles this hour"; `Junctions.Hourly`, `Junctions.Most`, `HudTips.cs`.

- **231. "Jammed streets" shows dozens of times** ("does this really count as jammed streets?"). Harbor Mesa: 62 icons, caused by 12 roads; only 5 of the 62 neighborhoods hold the bad spot. One 61 m piece of Orchard Avenue (11284) lights up 28. Plus: 95 icons, 5 at the spot. The warning looks at trips from a neighborhood, not at its streets. Counted 27 December.
- **232. Large cars and lane changes in tight curves and before short pieces.** Harbor Mesa, Mission Street 10814 bends into Lincoln Boulevard 11446 (35 m) before the light at (5085,7200), near 662 Mission Street: a truck stands across the curve, the lanes in front of it are empty. Test `CurveJam`.
- **233. Numbers for subway stations** in the Transit view of the web map, as for other stops.
- **234. The lot at 533 College Drive** (Old Mill gas power plant) sticks out over the sidewalk and into the curve.
- **235. A 4x speed**, about twice as fast as 3x. Look at Harbor Mesa Plus: does the computer keep up?
- **236. The road panel says how much a road can take.** The user's thought: vehicles this hour over what flows freely (1,250/2,000), but more than the limit never gets through, so a jam would only look full. Promised: that pair, the color (green, yellow, red, maroon) from how much slower cars are than on an empty road, and a line like "2.5x as long as when empty, 40 cars waiting".
- **237. Onramps**: "pretty good but iron it out please if you find any issue". Watch them in both Harbor Mesas at rush hour: cars that touch, stand too long, are not let in.
- **238. No U-turn from the second lane.** Seen by the user: Paul Doyle turns around at a light from lane two, across the car beside them. Only from the lane beside the median (or the turn lane, where there is one).
- **239. Nobody stays stuck at the end of a merge lane.** "there should never be these cars stuck here because in real life they always merge before the end and if not the[y] force in". The picture shows four cars in a row in the last metres of a lane that ends beside a three-lane freeway, with the lane next to them half empty. They should merge before the end, and force their way in where nobody lets them.
- **240. Parking and the like across borders.** "ensure that neighborhoods can use parking etc of adjacent hoods to an extent". What the code does already: `FindParking` (`Rush.cs`) goes by walking distance (170, 300, 400 m) and knows no borders, schools, clinics, parks and stops go by distance too. To check: does "Nowhere to park" show while places next door are empty?
- **241. Harbor Boulevard at the one-way offramp of upper Highland Street**: "the cars turning from Harbor left onto the onramp have an extremely short light cycle. please rectify the root cause".
- **242. A tab with unique buildings.** "can you come up with a unique buildings tab that has a ton of unique ploppable buildings (not like the ploppable buildings in dev mode). some should be apts, some commercial buildings, etc." Open.
- **243. Advanced zoning: choose the exact building type.** "add an advanced mode to zoning where you can specify exactly the building type you want to see when you zone an area. for example i could zone just cottage courts etc. the advanced mode should be sort of out of the way in the zoning tab". Open.
- **244. A tree brush.** "add a tree brush", "make sure these trees dont clash with existing buildings". No tree in a building, on a road, track or driveway, also not when something is built there later. Open.
- **245. Longer merge lanes by hand.** "also allow an add option to road building to extend merging lanes so that i can, say, make an offramp have continuous lane until another offramp". Open.
- **246. Wealth shows in the buildings, and rare ones.** "also for existing low and medium zones ensure that area wealth effects the look of the buildings along with a few "rare" buildings like a collapsed building, unique infill development, etc. think of more". Open.
- **247. Street tooltip.** "also add text to the street tooltip that mentions the "jaywalking" but say it more like peds can cross anywhere". In the source: the card of every road type where the simulation lets people cross in the middle of a block says so. Also "add to road tooltip that it can be made to four lanes with no parking": the card of the Road says so too.
- **248. A lane that is parking outside rush hour, like in LA.** "also add an option alongside "extra lane" that is add an extra dual use lane that turns to parking outside of rush hour like in la. take care in implementing this as to not cause simulation issues. so for example for a commercial district or office area these parking spots would not add much to the parking capacity because people come and need to park at rush hour, but in a residential area this would be great becasue people park overnight". Open.
- **The release is City Game 7, not 6.1.3** (the user, 27 December 2026: "theres so many changes that we should name this release citygame 7"). 231 to 248 all belong in it. Version number 7.0 goes into project.godot, export_presets.cfg, Read me and Updates.News; the pre-release v6.1.3 on GitHub is not finished any more.
  - 248, more from the user: "these dual use lanes owuld of course add extra road capacity during rush hour and decrease like 10-3 and 7pm-7am etc". So: open for traffic 7 to 10 and 15 to 19, parking 10 to 15 and 19 to 7.
- **249. Without a car, a lift should put people off more.** "without a car, a lift should be more dissuaded than just 15 mins as it might also cost money if its an uber or taxi or rideshare" (told to the other chat, 27 December 2026). `Traffic.cs`, `Pick()`: 900 seconds now. Idea: a fare on top, more with the distance and felt most by low wealth; a parent driving to school is no taxi; no real brands in the texts. Compare LineTest, Balance and the lines of both Harbor Mesas before and after. Open.
- **250. Lane arrows show a left turn where cars only go straight.** "some t junctions and in other cases the lane marking shows left turn when all it does is go straight etc". Picture: `_engine/work/6.1.3 helpers/left arrow at a T junction without a left road.webp` (signals, side road only on the right, the inner lane has a left arrow). Check every kind of junction, also a missing arrow for a turn that exists; arrow, lane choice in `Drive.cs` and the equations have to agree. Guess of the other chat: the road shader paints its standard arrows without knowing the arms, `LaneRules.Arrows` only answers for lanes joined by hand, `Lanes.Pocket` never asks for a road on the left. Do not take away a turn lane the user built. Open.
  - 245: the user asked again for it ("the merge lane extension thing still needs to be built"): it is in the source (Extras, "Lane to next ramp"), not yet in a version they can play.
- **251. Large vehicles hold up others at junctions and sharp turns** (goes on from 232, which only covers bends). "we need to fix large vehicles interfering with other cars at junctions and sharp turns. a truck turning left alongside a normal car turning left in adjacent lane blocks the truck from turning". `Drive.cs`: `MayGo` (side by side into lanes side by side whatever the length) and `Cuts` (compares the lines of the middles, only 1.2 m more for anything long). Wanted: truck and car both get through on the same green, without touching and without one standing there for the whole light. Test two left-turn lanes, two right-turn lanes and a sharp angle, with a semi, a box truck and a bus, and count whether as many cars get through as before. Open.
- **252. One larger police building instead of a dozen posts in a dense center** (this is 163, the user now wants it fixed). "harbor mesa there are like a dozen post offices right in the center fo the city. if the demand is ther eplease make a larger asset that can handle more post". They are police posts (picture: `_engine/work/6.1.3 helpers/many police stations in the center of Harbor Mesa.webp`); there are no post offices, so the name misleads: find a clearer one. Idea of the other chat: a police headquarters for about 30,000 people (`Economy.cs` `Serves`: a post 5,500, a station 9,000; `Load` does not share people with the posts next door), `Demo.cs` `Care()` builds that in a dense center and no further post beside one, and the renewed Harbor Mesas get one in place of the posts downtown with crime no higher than before. Never take buildings out of a city the user has played on without asking them. Look whether fire houses, health centers and schools pile up too. Open.
