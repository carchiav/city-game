# City Game: history

What was done, when and why, newest first. What is still open is in `OPEN REQUESTS.md`, how to work here in `CLAUDE.md`. Last changed: 27 December 2026.

**How this file works:** when an entry of `OPEN REQUESTS.md` is in a version the user can play, it moves here: one row in the table of requests, and under its version a line or two with the cause and the change, so that nobody makes the same mistake again. Nothing is deleted here. Older texts in full are in `_engine/backups/notes`.

## Decisions of the user

| When | What |
|---|---|
| 27 December | The release with 227 to 252 is called City Game 7 |
| 27 December | Dev mode is hidden behind a code that the user chose. It stays version 6.1, no other name |
| 27 December | The repository is public again. The room server is only for friends, with a password from 6.1 on; versions 6 and 6.0.1 lose the rooms, but keep getting updates |
| 27 December | Older Harbor Mesas go from the player's saves when version 6 comes ("delete all prev versions of harbor mesa before v6"); copies stay in `_engine/backups`. The smaller Harbor Mesa lies on the release as a test city |
| 27 December | The repository is private; friends get the game and its updates from the user's own server |
| 26 December | Mac files are not downloaded to this PC ("if i cant test here dont download here?"). The Mac game is built and tested on GitHub's Macs |
| 26 December | Playing together: the host counts the traffic and sends it; counting on every computer is a switch in dev mode |
| 26 December | The repository on GitHub is public, and each release has the game file |
| 25 December | Three notes files: `CLAUDE.md`, `OPEN REQUESTS.md`, `HISTORY.md`. No more handoff files |
| 25 December | Longer days: growth and money keep their speed, only the time of day slows down |
| 25 December | Split phasing is for roads with 3 or 4 lanes in each direction |
| 24 December | Versions only on GitHub, `github.ps1 save` needs no separate OK |
| 24 December | Every new version also brings an updated Harbor Mesa and Harbor Mesa Plus, two separate cities |
| 24 December | Buildings are replaced after rezoning only once the old one is 55 days old or abandoned, not placed by hand, there is demand, and the new one is much bigger or wealthier |
| 24 December | No automatic transit lines at all. A subway instead of the monorail |
| 24 December | Far fewer birds |
| from the start | Fix the specific problem well, not zero issues in everything around it. Real San Diego dollars, no real brands |

## Versions

| Version | When | GitHub | What |
|---|---|---|---|
| 7.1 | 27 December 2026 | see OPEN REQUESTS | Parking map, parked cars really leave a rush-hour lane, that lane is the turn lane at a corner, office lots fill in the morning, honest drive time on highways |
| 7 | 27 December 2026 | `v7.0` | Unique buildings, exact building types, wealth in the looks, rush-hour lanes, longer merge lanes, tree brush, trucks and cars side by side, red on the map means cars, green waves, parking next door |
| 6.1.2 | 27 December 2026 | `v6.1.2` | The room server sets how many play in one city (up to eight), chat history, colors that come back, clearer joining |
| 6.1.1 | 27 December 2026 | `v6.1.1` | Watch along with a friend, clear words when versions differ, builder fees in the balance, statistics up to today |
| 6.1 | 27 December 2026 | `v6.1` | New How to play, password for the room server, updates straight from GitHub, a room server that renews itself |
| 6.0.1 | 27 December 2026 | `v6.0.1` | Faster joining, selections of other players, clearer room menus |
| 6 | 27 December 2026 | `v6.0` | Rooms, updates from inside the game, chat, Linux |
| 5.1 | 26 December 2026 | `v5.1` | Mac, tests inside the game, play by text |
| 5.0 | 26 December 2026 | `v5.0` | Playing together, up to three players |
| 4.6.1 | 26 December 2026 | `v4.6.1` | Level for every road, merge lanes on raised decks |
| 4.6 | 26 December 2026 | `v4.6` | Traffic loading, freeway junctions, map joins, camera and time controls |
| 4.5 | 25 December 2026 | `v4.5` | Freeway traffic, demand and zoning, map seams, roads and transit tools |
| 4.4.1 | 25 December 2026 | `v4.4.1` | Available space on curved off-ramps |
| 4.4 | 25 December 2026 | `089793ac` | Lane planning, ramp queues, freeway zoom and colors, neighborhood labels and fire response |
| 4.3 | 25 December 2026 | `dd9d3b75` | City centers, longer days, grass and ramp merges |
| 4.2 | 25 December 2026 | `11a6b9e4` | what the big check of 4.1 found, merge lanes by rules, trumpets |
| 4.1 | 24 December | `2c2f7d26` | ramps at streets, demand in big cities, Harbor Mesa Plus mended |
| 4.0 | 24 December | `844e2891` | endless land, through traffic, kinds of centers, Harbor Mesa Plus |
| 3.8 | 24 December | `1426c3b0` | no automatic lines, one-way track |
| 3 to 3.7 | 24 December | `04712a3d` is version 3 | see below |
| 1 and 2 | until 23 December | tag `v1` | the first finished game |

The old games with their demo cities are in `_engine/backups/version <n> game`.

## New in 7.1 (requests 254 to 259, 27 December): parking you can see

The first build of 7.1 (27 December, never released) wrote format 13. Since the custom city center (28 December) 7.1 writes format 14, which 7.0 cannot open.

- **254.** "why are there still cars in the rush hour lane during rush hour parked. at 7:23 am". In sight a car left only when a trip happened to begin at the building beside it on a road that was not crowded, and the last one before a corner had no room to pull out and shut in all behind it; near the camera they were left until 8:12. Now each has its time to go between 6:09 and 6:54 (2:09 to 2:54 pm for the second one), drivers let the late ones in, and whoever is left 5 minutes after the lane opens fades out (`Life.StepLeaving`). In the test 34 of 34 in sight drove off, none was towed. Nobody parks there any more in the last 45 minutes
- **255.** "if a rush hour lane is the right turn lane will the cars stop parking way before the intersection to allow right turns". It stopped only 11 m before the corner. Now up to 45 m are free wherever somebody can turn right (`RushLane.RightRoom`), and whoever turns right drives there at any hour (`Life.RightOpen`)
- **256.** "some of the simulated trips should be assigned to cars parked in rush hour lane. if i click on one right after it leaves then the probability collapses so to speak onto the car". A car that sets out gets one of the counted trips that begin within a walk of it: of somebody who lives there in the morning, of a visitor in the afternoon (`Life.TripFrom`)
- **257.** "add a parking availability overlay". City maps, Free parking: `Core/ParkMap.cs` (places and free ones at this hour), `ParkView.cs` (ground, numbers), also on the web map. Gray: nobody can park there
- **258.** "why does it say about as long as when empty" on a jammed highway. `LoadOf` left out stop-and-go waves (`City.WaveDrag`) and did not say that the 124 cars waiting stood in the exit lane
- **259.** "can you check that office lots gradually get empty as people leave work and fill in during morning rush". Evenings were right, mornings were not: a lot in sight had 20% of its places taken at 7:54 where the equations said 41%, because as many left by chance as came. Now whoever is missing is sent out from the nearest street out of sight on a trip that ends there, and nobody leaves a lot that should be fuller (`Life/Arrivals.cs`). Test `LotDay`

Found on the way: a lane joined by hand could lead into a rush-hour lane while cars were parked in it.
## New in 7 (requests 163 and 227 to 252, 27 December): unique buildings, streets that change with the hour

It began as 6.1.3 (a pre-release that nobody was offered). The user: "theres so many changes that we should name this release citygame 7". Saves are format 13. **163** (many police posts downtown) is 252.

- **231.** Icons only at the spot that jams: Harbor Mesa 62 to about 10, Plus 95 to 10. Test `JamCount`
- **232, 251.** Bends are no turns (`JustBends`); something long goes around a corner with its axles on the line (`OnAxles`), and cars pass beside it where there is room, else the lanes take turns (`TruckTurns`). Tests `CurveJam`, `TruckTurn`: at a double left 129 get through where 112 did, and nobody touches
- **233, 235, 236.** pictures looked at (`SevenLook`). The congestion bar in the road panel now follows this hour as well
- **234.** (`City.CheckSite`, `OverBend`, `ClearCorners`, test `Corners`): 7 lots in Harbor Mesa and 19 in Plus stood over the sidewalk of a bend, now none; no building was lost
- **237, 239.** A freeway that flows lets cars in as well (`LetMerge`, `Eases`). `MergeJam` from 1.2 to 27 m/s: 8 of 8 get in at every speed (at 9 m/s it was 3), nobody waits longer than 6 s at speed. `Onramps` good in both cities; 3 cars still braked hard, not looked into
- **238.** but never seen at work: no car turned back in the test
- **240.** (`Rush.cs` `ParkFar`, test `ParkFarTest`): where nothing is free within 400 m, every second driver walks up to 650 m, from the streets, lots and garages next door. Drivers who find nothing: 0.33 to 0.17% in Harbor Mesa, 0.39 to 0.20% in Plus; neighborhoods short of places in Plus 41 to 27
- **241.** Measured (`Greens`, `Signals.cs` `Least`)
- **242.** (table `Core/Special.cs`, drawings `Buildings/LotUnique.cs`, tab `Unique`, key O): 28 buildings, one of each in a city, for real money. Cards show pictures from `assets/unique` (made by `UniqueBake`). Test `UniqueTest`
- **243.** (`ZoneCell.Only`, `Lots.CanAsk`, small button `Exact type` at the right end of the zone tray). Saves are format 13 since then. Test `ExactType`
- **246.** what wealth does to homes and small shops of low and medium zones in `Buildings/LotWealth.cs`, 11 odd buildings in `Buildings/LotRare.cs` (one in 42 tries where none of the kind is near, about one in 140 buildings; `City.OddOne`). They come only where something new is built
- **252.** (`Look.PoliceHQ`, `Renew --police 1`): one headquarters takes the place of 52 small stations in Harbor Mesa (51 in Plus), crime goes from 4.2 to 4.4 (4.6 to 4.7). The user's own cities keep their stations until the user says so
- **244, 245, 247.** Tested (`TreeBrushTest`, `Weave --part rules`)
- **248.** (`RushLane.cs`, `Life/RushLanes.cs`, test `FlexLane`), with a step in How to play
- **249.** (`Traffic.cs` `Fare`, test `LiftFare`): driving falls by 1.6 to 1.8 points in both Harbor Mesas, riding rises by 1.0 to 1.2. Words are in
- **250.** (`LaneRules.Shared`, test `ArrowTest`): about 231 false left arrows in Harbor Mesa, now none; turning around no longer shows as a left arrow either

Traffic on the map and in the streets, lights (227 to 230):

- **227. Red on the map, empty road** (Highway 8 between Highway 63 and Magnolia Boulevard, Harbor Mesa Plus, 17:00). Two causes: the color counted everybody who wants to use a road, also those a jam further back keeps away (2,374 an hour want it, 1,261 get there); and nobody was put on a freeway when a road up to six pieces further on was full ("jam ahead"), so it had 0 of its 13 cars. Now `City.Busy(e, w)` and `Reaches` (`Rush.cs`) count who gets there, for the map, the traffic view, waves; `Life.Bare` fills such a freeway. Red freeway with hardly a car: 3.4 km before, 0.2 km now (at 8:00 10.1 and 0.2). See also 154 and 169.
- **228. One red lane on the map, all lanes slow in the streets**: the line for an exit was spread over the whole freeway. Now it stands in the lane of the exit, near and far (`Life/ExitLine.cs`, `FarCars.cs`, `Creep1`), and the others drive past. On Highway 97: about 43 cars in the exit lane for the 49 the equations have there; the innermost lane went from 5 to 11 m/s and more. In the lane right beside the line some still stop who want to get into it.
- **229. A full merge lane that stands for ever**: nobody let anybody in below 4 m/s. Now drivers take turns, one each (`Life.LetMerge`, `Drive.cs`). Test `MergeJam`: before 0 of 8 got in within three minutes, now 8 of 8, the longest wait 15 s, the freeway loses 5 to 10 percent.
- **230. Traffic lights: green for whoever needs it, green waves, and routes that know about both** (asked by the user). Looked over with the new test `Lights`. Good already: with little cross traffic a main road gets more of the green and 1.3 to 1.6 times as many cars through an hour as with the same traffic from all sides, in the equations and with driven cars alike (1.33 and 1.33 on a Boulevard, 1.52 and 1.57 on an Avenue). Changed (`Core/GreenWaves.cs`): waves are timed for the speed cars really drive and weigh both directions, the busier one more; in Harbor Mesa cars wait 13 s for green on average instead of 16 (17 without any waves). All lights of a road keep exactly the same round (up to 5 s of difference were let pass, and the wave was gone after a few minutes). And the routes know now how long the red is and whether a wave brings people there: up to 6.1.2 every light cost them nine seconds. The average light still costs about that much (`0.6f * red`). Two directions that take turns (roads with 3 or 4 lanes each way) can have a wave only one way; the other one waits about as long as without waves. Switch for tests: `City.OldWaves`. People crossing: as before (6 runs, 21 cars that come too close against 25).
- To compare with before: `City.OldWish`, `Life.OldLines`, `Life.OldMerge`. Test `MapStreets` (`--city file --edge id,id --hour 17 --out folder`).

How it works, and the plans:

Plan for 231: show the icon only where the jam is, once for each bottleneck, in the neighborhood that holds the spot (or the nearest). Neighborhoods that are only slowed get a line in their panel (trips take 2.0 times as long, most lost on X). What slow trips cost a neighborhood stays as it is. `Needs.cs`, `HoodView.cs`, `Press.cs`, `HudHelp.cs`, `HudTips.cs`; test `Crush` expects the need in a jammed town. `JamCount --city file` counts icons and what they blame.
How 232 works (`Drive.cs`): a bend with nothing else meeting it is no turn, lanes are kept (`JustBends`); nobody goes around a tight one beside a long truck (`TruckBeside`). 238: `WideTurnBack`, and `AnyWay` for who finds no other arm. `Life.OldBends` is the old way for tests.
Where to look: 233 `MapMode.cs` (`PickStop`, `Halt`, `ShowStop`; a station is hit only within 18 pixels of the platform, which lies 12 m down, and its own symbol is drawn elsewhere, `MapLabels.Halts` skips it). 234 `City.cs` `FreeCorners` leaves service buildings alone, and the check for placing them (near `RoadMesher.BendArc`) counts the asphalt, not the sidewalk. 235 `Life.Pace`, `MonthSeconds`, `City.Speed` (clamped to 3 in `Sim.cs`, `Sync.cs`, `Life.cs`, `Game.cs`), buttons in `Hud.cs`, tips, help, player guide. 236 `Hud.cs`, "Vehicles this hour"; `Junctions.Hourly`, `Junctions.Most`, `HudTips.cs`.

What the user asked for, in their words:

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
- Both Harbor Mesas of the user were renewed from their autosaves of 6.1.3 (backup: `_engine/backups/version 6.1.3 cities`); all lines and every small police station stayed. The city on the release has the headquarters. The room server offered 7.0 by itself at 18:22, about 20 minutes after the release; whether its own program renewed itself too was not checked.

## New in 6.1.2 (requests 221 to 226, 27 December): more than three players, a chat that scrolls

The user's server is set to four players ("set the max players to 4 for the server"): the program writes a 4 into `players.txt` when that file is missing (`RoomServer.Start`). `RoomServer.Usual` stays 3, for cities without a server and for games that hear no number.

- **221. Labels on top of each other:** "No water" lay on the name of a friend's selection. Labels over the city now step aside (`Overlay.Apart`): warnings of buildings, what others selected, their cameras and pointers. Test: `Players --part picks`.
- **222. Play together asks "Who can join?"** Only at home, Friends with a code, Everybody on the server ("clearer choice"). The way without the server password is three short steps: open the port, open the city, send the address ("it basically just has to say your computer works as the host and you have to open a port"). Pictures: `Players --part menu`.
- **223. After a lost connection it is clear what Join again does** ("it seems like it just lets you keep playing the city"): it did knock at the host again, but nothing on the screen said so. The window now says that you are out and see only a copy, and stays open with every step ("Waiting for Alex to let you in", or why it failed). While out (`Session.Adrift`) the clock of the copy stands still, no tool opens, and "Not connected" is at the top of the screen. Test: `Players --part again --guests 1`.
- **224. The eye of a player is in the same bubble as the name**, in that player's color; while watching, the bubble has a border and the eye is blue (`Hud.Bubble`). Test: `Players --part picks` (real clicks, three players).
- **225. The number of players in one city is set on the server** ("a variable set on the server"): first line of `players.txt` beside `password.txt`, 2 to 8, counts within seconds, also for open rooms. Without the server three, as before. Games up to 6.1.1 stay at three. On the way two faults of playing together were found and fixed: when two players built far apart at the same moment, everybody who only looked on had wrong plots for some minutes (649 squares in the test); and a guest sent taxes, lines and the pause of others back as if they were their own, which could undo a newer change. Tests: `RoomTest --part limit`, `Together --part watch --guests 3`, `Together --part build --guests 7`, `Players --part many`. Not tried: more than three real computers, and the upload of a host with many guests.
- **226. The chat can be scrolled**: Enter, a click on Chat or the mouse wheel over the messages shows everything said since the city was opened to others (the last 300). Whoever reads further up stays there while others write, with "2 new messages below". Messages of somebody who left are white (the user is fine with that); whoever comes back under the same name gets the old color again, and so do the old messages ("if they rejoin they get the same color"; `Session.SeatFor`). Somebody who leaves a full city can come straight back: the host tells the server at once. Test: `Players --part many`. Not tried: coming back while the host still counts the old line as connected; the name gets a "2" then and loses it when the old line is gone before the host clicks Let in.
- Harbor Mesa Plus was renewed from the user's own autosave of 6.1.1, because they had played on in it. `Renew` took out one bus line (28 Courthouse, 109 riders a day; its limit is 110). The room server fetched the zips in under three minutes and renewed itself at 14:00:13, nobody touched it; it allows four players. Played over the real server afterwards: host, guest with the password in after 11 s, a stranger refused.

## New in 6.1.1 (requests 219 and 220, 27 December): watching a friend, versions that differ

The user wanted a version to try the update from GitHub and the server that renews itself, with some real changes in it. The server program is the same as in 6.1 but for its number.

- **218. The user's room server renewed itself** from 6.1.0 to 6.1.1, under its own account and with nobody touching it: published 11:43, first download 11:51:30, all four zips there and the new program running at 11:57:24, two seconds without an answer at most. Checked from outside after it: a private room with and without the password. Not seen yet for real: that the change waits while a room is open.
- **219. Improvements of our own choice.** Watch a friend: `Session.Watch` steers the camera (`Rig.Follow`) after what the other one sends, `CameraRig.Touched` counts the player's own moves and ends it, and two who would watch each other are refused (`Circle`). The window calls when somebody knocks or writes (`Session.Call`). One-time fees of builders beside the monthly balance (the account climbed faster than the bar said). The graph in Statistics gets one more point for today (it ended at the last month, the numbers below it did not). A window with what is new and a search for updates (`Hud.OpenVersion`, texts in `Updates.News`, shown once after an update: `Settings.Seen`).
- **Found on the way:** day and night and moving at the screen edge were saved with the settings but never read again.
- **220. Different versions** ("please ensure those edge cases are covered"). An older game on a newer server, a newer game on an older server, a server that offers an older version than the game, host and guest of different versions in both directions: each side reads who has to update (`Session.Differ`, `Session.Differs` in the lists), and the host now hears that somebody was turned away. Games before 6.1.1 keep their own words. The update from 6.1 straight from GitHub: tried with a copy that reached no room server (22 s), then by the user on this PC ("It worked"). Tests: `RoomTest --part versions`, `Players --part watch`.

## New in 6.1 (requests 210 and 212 to 217, 27 December): server password, updates from GitHub, How to play

- **210. Dev mode buttons did nothing for guests.** Traffic now and both road buttons changed only the guest's own city, and the host's numbers came back over them. Now they ask the host (`City.Ask`, `Wish.Wear`), and the wear goes to everybody at once.
- **212. Password for the room server.** First line of `password.txt` beside the program. The server sends a random word, the game answers with a proof, so the password never travels. The greeting is `CityRooms2`; with the old one (`CityRooms1`) only NEWEST and GET still work, so 6 and 6.0.1 can update but not open rooms.
- **213. The way without the password.** `HudHosting.cs`: a guide with this computer's own address, router and port.
- **214. Updates straight from GitHub** without a key (`Releases.cs`), the room server is the second way.
- **215. The room server renews itself** from `City-Game-<n>-Server.zip` on the release: only with a signed note, only after the new program ran `--fit` here, and only when no room is open.
- **216. How to play** is new (`HudHelp.cs`): steps that tick themselves off, what the open city needs now, buttons that open the tool.
- **217. Dev mode out of sight.** No menu, key or new city offers it until its code is typed at the end of Settings. The source has only three digits of a fingerprint. It is short on purpose: with a full one anybody could try out codes at home, and this source is public. The source being public also means that somebody who builds the game can get around it.
- Tested: 33 tests in the finished Windows game, the same suite on GitHub's Mac and Linux, both Harbor Mesas renewed and opened again.
## New in 6.0.1 (requests 207, 208, 209 and 211, 27 December): joining, selections

- **The wait after "Let in" (211).** "LAG BETWEEN WHEN FRIEND IS LET INTO GAME AND WHEN THEY ARE ACTUALLY LET IN ON THEIR END". Harbor Mesa Plus through the user's server, both games on this PC, one run each: 67 s in 6, 35 s now. The city was one message of 70 MB, packed on one thread, and nothing was read before all of it was there. Now pieces of a megabyte (`Parcel.cs`, `Msg.Piece`), packed side by side, like bytes beside each other (57 MB, nothing lost), read while the rest is coming. The traffic tables a guest never uses are sent as zeros (`SaveGame.Lean`). Both sides see how far it is. New traffic counts wait until the guest is in. About a third of the bytes is the traffic.
- **What the others have selected (208).** "i will see building or road highlighted the player color when they select it". `Picks.cs`: buildings, roads, tracks, empty plots, neighborhoods; outline, label and glow; sent with the camera. People and cars are left out, every computer draws its own.
- **"from the open internet the multiplayer doesnt work" (209).** Server and port were fine: two games of version 6 met through them in 14 s. The room was private, so not in the public list, and the menu offered the home address (192.168...) beside it. The menus now say what works where, and a home address that nobody answers explains itself. A second copy of the server program says that one is running already and stops; before it ended in an "Unhandled exception" every 10 seconds.
- **Vehicles a day and this hour (207).** "how is there 1300 cars this hour but only 1800 in a day". The day showed trips as the routes count them, the hour all traffic, 7.2 times as much. Both go through `Junctions.Daily` and `Junctions.Hourly` now. Only the panels changed.
- `play.sh` never started the game on a Mac since version 6 (the change for Linux left the path of the program empty), so the step "by text" failed there; two real games in one city are tested by `Players` as well, and those were good. Mended in the source and in `docs/`, the game itself is not touched.
- Seen in testing, not new: who lives where differs in the last digit between host and guest for some buildings and is put right within seconds (the same with the old way of sending). Two windows at once on the invisible desktop of `quiet.ps1`: one of them stood still.

## New in 6 (requests 204, 205 and 206, 27 December): rooms, updates, Linux

- **Rooms (205).** "a room joining type system where my server hosts rooms that can be set to priv or public and any exe copy of the game can see and join rooms", "the server computer is a different machine". A small program of its own (`server/`) joins two outgoing connections, so nobody opens a port at home. A host picks a public or private room and gets a code; the code stays the same when the server or the line breaks off. The city runs on the host's PC as before.
- **Updates (206).** "could my server always pull the latest exe from the github repository and offer it as a built in update in the game". The server fetches the newest release with a key of its own; the title screen shows a button. The game takes only files named in a note that was signed on the user's PC.
- **Linux.** "can you build mac, windows, and linux versions and call it version 6". Built and tested on GitHub like the Mac (`mac.yml`, job `linux`), a single program with 64 bits for Intel and AMD.
- **Bugs that only a whole update showed.** Every part had passed its test, but the real thing never swapped the game on Windows: the engine writes paths with `/`, which `move` takes for an option. The helper also gave up when a file was held for a moment. Now the path is turned around, the helper tries for half a minute, and `RoomTest` uses paths as the engine writes them. `update6` in the notes of that day: an exported game that calls itself 5.9 updates itself to the new one; on GitHub `try-update.sh` does the same on Linux and Mac. **Do this for every version that touches `Updates.cs`.**
- A server's ordinary address is tried before IPv6, or a half-broken IPv6 line makes everybody wait.
- **204. Second round of playing together (27 December 2026).** Shipped in 6.
  - **Plots.** A guest counted more plots as built on than the host. Cause: `ZoneGrid.Rebuild` cut whole streets anew but only looked at the buildings near the edit, so the others lost their ground; this happened in a city played alone too. A building without a street now belongs to the street its plots were cut along (`City.ByPlots`).
  - **Squares that stayed different with two guests.** The host kept one list for everybody of what was still wrong after a repair (`Sync.Answer`), so a guest with the right square wiped the mark of the one with the wrong one, who then never got the exact plots. One list for each guest now (`_still`). Shows in `Together --part mix --seed 2`.
  - **Traffic counts** of a guest are taken as they were sent (`AsSent`), no rounding. **Undo** is refused where another player has placed something since, and takes away homes that grew along a street that goes.
  - **Other players' complaints** ("too steep" and so on) are no longer shown, only what they build.
  - **Chat**: `UI/HudChat.cs`, Enter or the Chat button beside the names; bottom left, at most 40% of the screen high, goes away after 15 seconds. Long messages come in pieces instead of being cut.
  - **Cameras** of others move evenly (20 positions a second, drawn from one to the next). **Cones** fade the farther out a player looks: full up to 350 m, gone from 1,800 m (`SessionView.Clear`).
  - **Slow connections**: big messages go out in 64 KB pieces, so a slow upload does not look like a dead line. A guest who leaves no longer makes the host log network errors.
  - **Low graphics**: built-in graphics chips start on Low (`Game.Weak`; Apple M, Arc and the bigger Radeon chips on Medium). On Low a chip that needs more than 1/30 s for a picture gets fewer pixels, step by step, down to 62% of the usual, and gets them back (`GraphicsSettings.Watch`). Measured on this PC's RTX 5070 Ti in Harbor Mesa Plus: Low 0.8 ms a picture on the chip, 2 GB of video memory; Ultra 8 to 9 ms. Pretending a chip 70 times slower: 36 ms at the lowest step. **Never tried on a real weak chip.**
  - Seen by the Mac, not done: a name can slide under the top bar when that player is far up.

## New in 5.1 (requests 199 and 201, 26 December): Mac and Windows

The user: "run a holistic and complete test looking for general issues in the game and also in the multiplayer mode. build it for mac and put it on github. build in a test suite that claude on mac can access in the executable", "ensure cross platform mac/windows", "allow the executable to allow claude to control the game efficiently so it doesnt have to control the screen".

- **Mac.** `.github/workflows/mac.yml` builds one app for Apple and Intel processors on GitHub's Mac, signs it without an Apple account (macOS warns at the first start), runs the tests there and puts the zip on the release. Different on a Mac: Cmd in place of Ctrl, characters allowed in file names (one fixed set now, so names work on both), and Godot ignores `XDG_*` there, so a test gets its own folder through `HOME`.
- **Tests inside the game** (`tests/Suite.cs`): `--suite`, `--list`, `--test`. Each runs as its own process in its own folder.
- **Play by text** (`tests/Hand.cs`, `tests/HandWords.cs`): also without a window. Uses the player's tools, so prices and refusals are the same. About 0.1 s for an answer.
- **Talk in a shared city** (`Session.Say`), so far only from the text control; everybody sees it as a message.
- **Fixed: plots that stayed different (201).** When three players built at the same spots at once, some empty plots stayed cut differently on the guests' screens (30 to 59 squares in Harbor Mesa). Cause: plots depend on the order in which streets were cut, and the repair cut them again by the same rules. Now a square that is still wrong after one repair gets the exact plots of its streets from the host (`Shard.Plots`, `ZoneGrid.Write/Take`). Eight random runs end the same everywhere.
- **Fixed: clicks after a slow frame.** A click counted where the pointer was when the game got to it, not where it was made (`Game._clicked`, test `ClickSpot`).
- GitHub's Macs have a weak virtual graphics card: three games with windows at once stand still for seconds there. The same games without windows pass. `continue-on-error` in a workflow shows failed steps as green; the last step says how it went.

## New in 5.0 (26 December): playing together

The user: "one computer with the savegame being the host. max 3 players. everyone can see where eachothers camera is at, their translucent cone of view, and where their cursor is, and the actions they take. [...] all players should see the blue pre-build stuff and then see it get built. no sound for the other players".

- How it works is in `CLAUDE.md` under Playing together. Not lockstep, because the simulation uses several threads and rounding that need not come out the same on two computers.
- Checked with three games at once on this PC, connected over the network code: joining, previews, roads, zones, undo, buying land, leaving, closing. In Harbor Mesa (200,000 people) and Plus (549,000) people, money, roads, buildings and trips were the same at the end. Getting into the city took 13 and 22 seconds. A guest's computer does hardly any of the city's work (0.5 ms a frame against 2).
- Found on the way: plots that nearly lie on each other were taken for one (now matched by their middle); neighborhood centers and clinic numbers were worked out by each computer and differed.
- A guest cannot save, load, turn dev mode on or draw a new map. Buying land opens the city again for everybody.

## Local patch 4.6.1 (26 December)

#198 and #195. LevelRoad, climb, Joins, ToolTest, Ramps and TwinMerge passed. FlattenAt no longer flattens the highway a second time when adding lanes. All six raised deck checks measured 0.00 m apart and 111 cars cleared the test merge without contact. Windows launch check passed. No save changes.

  - Wish: Level also for streets, avenues and one-way roads. It holds its height on flat and mild land, climbs in good time where a hill would leave it in a deep trench, and is level again after that, without a new start. PgUp and PgDn still work for cuts and bridges.
  - Now: Level is there for every road but ramps, paths and tracks. Land up to 4 m over the road is cut through. From 9 m on the road climbs all the way up, in between part of the way, so nothing jumps while drawing. It climbs as gently as there is room for (47 to 85% of the steepest grade), with soft curves. Once up it stays at that height. The next piece carries on from the height and grade of the last one.
  - Joins: a road at the end or on the way keeps its height. A level road goes up or down to it only as early as it needs to. Until now it was one slope from the start.
  - PgDn goes 18 m below the ground with Level on, and hills may then be cut that much deeper. PgUp raises as before. Two side by side are equally high.
  - If it can't get over a hill (more than 7 m of cut left that nobody asked for) it is red and says so: start further back, go around, or PgDn.
  - Code: `src/Core/LevelRoads.cs`, called by `RoadPlanner.Plan`; `RoadTool.cs` (`Heights`, `Second`), text in `Hud.cs`. Also put right: undo of a piece drawn after PgUp gave the next one the wrong height, and a highway that swings into a street ignored Level.
  - Found by reading the code: `RoadPlanner.FitProfile` held only a `Ramp` at the height of the highway beside it. A two-lane entrance (`HighwayNarrow`) kept a slope of its own. Where the two decks are more than 1.2 m apart in height, `RoadMesher.Beside` no longer sees them as neighbors, so the barrier is not opened and stands in the shoulder of the other road. `TwinMerge` built only on flat land, where this cannot happen. That fits the screenshot, but it is not proven to be its cause.
  - Changed: `src/Core/RoadPlanner.cs` (`Slips`, `Beside`, `FitProfile`): a two-lane entrance that ends beside a one-way highway stays level with it while they touch. Lane links, the junction editor and the equations were not touched.
  - New check in `tests/TwinMerge.cs`: `--part deck` (raised and on a slope, onto two, three and four lanes: heights, walls on the other road, walls near paint, lane widths). `--part look --deck 1 --out folder` takes pictures there, with a new one of the nose.

## New in 4.6 (26 December)

The Windows build rendered the test town. Both 4.6 demos reopened. The refresh dropped low-use 7 Crosstown from Harbor Mesa and unfinished Bus 1 from Plus. Plus reopened with 548,512 residents, 48 fewer than before the reload. The 4.5 originals are unchanged.

Free play adds +1 hour beside the speed controls. DevHour checked the clock and toolbar. The 4.5 executable and demo saves are backed up in `_engine/backups/version 4.5 game/`.

| Request | Change and evidence |
| --- | --- |
| 191 | Knots of cars on a freeway when zooming in — "you zoomed into a hwy and the cars were in clumps", "thats bad". Shipped in 4.6. Cause, the same in 4.5: the equations keep waiting cars at the end of each piece of road. On a slow freeway every piece is about a third full (118 of 128 such pieces in Harbor Mesa Plus at 17 h), and each drew its share bumper to bumper at its end, with empty road behind. Now `City.Creep` says where a freeway simply goes on just as slowly: there the same number of cars is spread over the whole piece and all of them drive slowly, driving cars and distant ones alike. A full piece crawls at walking speed, so a jam is one even line from its first piece to its last; only a piece that loses a lane keeps its standing queue. On a slow piece a new car takes the widest gap in its lane. Unevenness 2.8 before, 0.4 to 1.0 now (1 is chance). Test `Clumps`; `City.OldKnots` is the old way. |
| 192 | Traffic drawn out to 1.5 miles — "i can still see where the traffic rendering starts around 1 mile ahead of my camera". Shipped in 4.6. `FarCars` ran out of cars before the newest roads got any. Now roads get theirs in rings of 250 m from the player outwards, up to 70,000 cars on Ultra. Test `TrafficEdge`. |
| 193 | Distant cars looked like hollow boxes — Shipped in 4.6. They were drawn inside out. Now a closed shape of 20 triangles with dark windows (`far_car.gdshader`, `FarCars.Shape`). |
| 194 | Moving fast across the city: roads without their cars — Shipped in 4.6. Cars missing before and now at 17 h: flying 35% to 3 to 9%, there and back 28% to 2 to 14%, zooming 52% to 0 to 6%, jumping 26% to 0 to 1% (the higher numbers with other tests running). Two long freeway jams that 4.5 left at 42 to 157 of 207 and 363 cars now fill up. Measured alone at the end: 0 to 1% missing. After a jump the jam on Highway 97 stands complete in the first picture, 0.3 s later. A city that opened showed bare roads for about two seconds: now the loading screen stays until the cars are out, 2.5 s at most (`Opening.cs`, `Life.AllThere`). Tests `FastPan`, `RedMap`, `Clumps --open 1`. |
| 195 | Two lanes that merge onto a freeway — "think of a way to get a double lane to merge onto the highway, maybe with a super gradual merge back in". Shipped in 4.6. A two-lane one-way highway that joins another gets both lanes as lanes of their own; they end one after the other, 350 m each, shorter where there is no room (`Core/TwinLane.cs`). New ones get it by themselves, for others there is the Merging mode of the junction tool. Freeways with four lanes only get the usual merge lane. Test `TwinMerge`. Left: at full load a car now and then stops briefly where the last lane ends. Harbor Mesa has five places with a two-lane road and a ramp at one junction; they are not changed. |
| 196 | Lane lines follow the junction tool on freeways, trumpets too; right turns get an arrow — Shipped in 4.6. (a) Lanes joined by hand on a freeway now show in the lines, with undo, saving and routes (`FreewayLanes`). (b) With split phases, the road whose right turn meets nobody gets a green right arrow, and its crosswalk is closed then (`Core/RightArrows.cs`). `RightSafe` went through a whole round at 321 junctions with 588 such arms in Harbor Mesa Plus: no way that has green crosses one of them; cars use the arrow and touch nobody. The lamp lights in the picture. |
| 197 | Routes between two neighborhoods — "ensure that pathing between two different neighborhoods doesn not fall ona single path and takes different roads depending on load". Checked 25 December 2026: they do spread out, but drivers were often wrong about which way was quick (see below); fixed in 4.6. Test town with three roads of different length: 100% take the short one with little traffic, 37, 32 and 32% at full load, and no road in use is more than 1.1 times as slow as the quickest. Harbor Mesa and Harbor Mesa Plus, the 14 pairs with the most cars each: none piles onto one road while a quicker way is free; the busiest road between two neighborhoods carries 24 and 40% of their cars on average, drivers lose 0 and 2% against the quickest way in their own rush hour. One pair stood out: Sagewood to Lockhart Woods, 42% slower than the quickest way. Cause, for the whole city: in every count of the routes 45% of the drivers thought again, so they left a full road together for the one beside it and came back the next time. East Primrose Way (a 121 m street, its light lets through about 355 cars an hour) took 20 to 260 s from count to count with 245 to 446 cars. Now 20% think again (`Rethink`, `City.Mixing` in `Traffic.cs`), and 45% right after roads were built or torn down (`Rethought`), so new ways fill up at once. Against the quickest way in their own rush hour drivers now lose about 1% in both cities (4 to 8% before), Sagewood to Lockhart Woods 2 to 4%; road times that jump by more than 30 s: 130 to 240 instead of 600 to 700 of 74,596 in Harbor Mesa Plus. Averaging the turns at junctions instead was tried and changed nothing. Test `Paths` (`--part town`, `--part city\|times\|swing\|pair --city file`; `--mix 0.45` is the old way). |
| 190 | Cars inch along in the curb lane (Saucy Badger, 736 West Franklin; Loopy Llama Tacos, 615 North Garden) — Shipped in 4.6. Causes, found with `CurbCreep`: whoever left a parking place or driveway crept all the way to its spot in the lane with open road ahead; a driver in the lane let one car after another in; and cars let others in although people on foot blocked the rest of the way. Now a car speeds up once it points along the road (`Life.Off`), nobody lets others in for more than a few seconds (`Polite`, `Car.Let`). `Life.OldPullOut` is the old way. The queue between 716 Canyon Boulevard and 657 West Sunset Way was the reference and keeps its rules. Left: a look by hand at both places. |
| 189 | Green map despite a backed-up off-ramp near the Alder gas power plant, 621 Lower Birch Way — Shipped in 4.6. Cause: whoever waits for a ramp stands in the exit lane alone, but the map spread that line over all lanes of the freeway, so 138 m of queue were drawn as 48 m. Now `MapRoads.PushTraffic` hands over the exit lane by itself: drawn at its real length, close up only the outer lane is red. The equations did not change. Test: `RampMap`. In `ExitGap.city` the short ramp there is dark red at 17 h and green around 8 h, when nobody waits on it. |
| 178 | Off-ramp entry wait, reopened in 4.5 — Shipped in 4.6. Cause: a car waited at the line before a split until its ramp had room for all of it, although the part of the split that only its own path uses was empty. Now it drives on as far as it is in nobody's way (`Drive.cs`: `OwnExit`, `ExitRoom`, `LastShared`; `Life.OldExitWay` is the old way). `ExitGap`: the gap goes from 48 to 71 m down to 1.5 m, the first car follows after 2.6 s instead of 7.5 to 8.9, the lanes beside keep moving, nobody touches. The same holds for the second example, several lanes waiting at a Y (part `split`). Left: a look by hand at both places. |
| 188 | One-way roads at the end of a local road, as at a diverging diamond — Shipped in 4.6. The road starts or ends in its own half (`RoadTool.OwnHalf`), curb and walkway go around the blunt corner (`Leg.Blunt`, `RoadNetwork.Nose`). `DiamondJoin` parts `joins` and `cars` are good, `Shelf --probe ddi --drive 1` too. `DiamondJoin --part angles` is good too: of its 32 complaints two pairs were real, slits of up to 3 cm in the asphalt of a curved strand, now closed (finer steps in `RoadMesher.Node`). In the others the check was wrong: the asphalt lay on the road side of the curb, or people were on the walkway of the street itself. Left: a look at the place in the player's city. |
| 187 | Traffic ready behind the map before it is closed — Shipped in 4.6. `Life.Step` fills the streets behind the map below 1,400 m (`PrimeOn`). `MapReady` parts first, pan and toggle are good in Harbor Mesa Plus. Not covered: closing the map right after a jump, and from 1,700 to 2,600 m up. Not run: `--preset 0` and `2`. |
| 182 | Gaps in the traffic bands at local intersections (Clearham) — Shipped in 4.6. `MapRoads.Across` draws roads that run on once more over the junction. `MapJoins` and `MapTest --only town` are good. Left as it was: a one-way road that goes on as a two-way one, bends of more than 37 degrees with a side street. No picture of Liberty Street and Clinton Road itself was taken. |
| 186 | Zooming in at a shallow angle shoots the view across the map — Shipped in 4.6. `CameraRig.Anchor` aims at the pointer up to 2 view distances away and never past 3. `ZoomTest` good. Left: try it by hand near the horizon. |
| 185 | Old Birch Drive: a wide road that goes on as a narrow one at an angle — Shipped in 4.6. The joint stays a taper with whole lanes, curbs and walkways (`RoadNode.Soft`, `RoadBlend`), and people on foot follow the walkway that is drawn (`SetWalkCorners`). `Narrows` good, also at Old Birch Drive in Harbor Mesa Plus. |

## New in 4.5 (25 December)

Windows export passed the town check. The previous game and demo saves are in `_engine/backups/version 4.4.1 game`. New Harbor Mesa and Plus copies changed zoning on 1,126 and 515 empty plots respectively. Both reopened with buildings, roads, rail, parks, services, money and taxes intact. Plus used the 7:50 PM autosave. Original saves remain available.

| Request | Change and evidence |
| --- | --- |
| 181 | Exit demand above lane capacity queues back onto the approach. RampDemand passed the controls and the Highway 97 test. The cause of the downstream 60 vehicles/hour restriction is still open. |
| 182 | Joined traffic bands at road seams and removed false queue slivers. MapJoins passed on the rendered map. It did not cover local intersections, which kept their gaps: reopened, see `OPEN REQUESTS.md`. |
| 183 | High and Ultra preload traffic ahead of the camera. In the close moving view, sudden appearances fell from three to zero. Density was 110% of the statistical target in both runs. |
| 184 | Builders retry when a candidate lot cannot fit a building. Empty plots explain local demand, land value and other constraints. GrandIndustry and ZoneSilent passed. On Grand Road the latest sample had land value 100 against a local light manufacturing threshold near 46. |

ExitLine found no queue cutting in the tested jam. LargeDemand passed both cities after removing an experimental land-value reduction. The release also updates mid-density buildings, ground shading, road grading, stop selection and zoning feedback. The test logs are under `Test report 4.5/` locally.

## New in 4.4.1 (25 December)

**#178. Off-ramp entry.** Drivers count space through connected ramp segments and bends, allowing room for cars already entering. In the 50 m test with three bends, two of seven followers used to wait outside. All seven now enter before the queue moves, with zero seconds held at the junction and no contact. All 33 ExitFollow cases passed, along with RampGap, TwoRamps and Weave. The statistical traffic model and save format are unchanged.

The Windows executable passed its town check. The Street stress test still flagged 3.3 s between roundabout exits at triple speed (#180). Logs are in the local `Test report 4.4/followup/verified` folder.

## New in 4.4 (25 December)

Windows export installed and checked with the built-in town demo. The private repository contains the source and tests. See the local `Test report 4.4` folder for logs and pictures. The previous game and demo cities are backed up under `_engine/backups/version 4.3 game`.

| Request | Change and evidence |
| --- | --- |
| 174 | Crews can transfer to an adjacent fire when the first one ends. FireNext passed for a neighbor on the same street, around a corner and no remaining fire. Tour passed. |
| 175 | Wide views show up to 14 light names and retain full labels for hover or selection. LabelTest passed across three heights and twelve edge views. |
| 176 | Freeway yellow starts around 0.70 in the displayed map. Street and ramp colors matched in 18,198 directions at both 11 and 17 hours. Traffic equations unchanged. |
| 177 | High and Ultra prefill freeway traffic during approach. Six Ultra zooms in Harbor Mesa Plus had moving cars on the first measured frame. Some zoom frames still exceeded 80 ms. |
| 179 | Drivers plan turns ahead, allow gaps and reroute where possible. Final peak sample had 49 turns with no wrong-lane turns and 54 lane changes with none in the last six metres. A driver without a legal alternative can still turn from a wrong lane. |

Off-ramp lookahead now includes stopped vehicles beyond a short ramp segment. The original wait-for-empty report remains open under #178.

Roundabout spacing and overlap remain open under #180. The logs were compared again after the release; no cause was proven and no code changed for it.

## New in 4.3 (25 December)

Windows build from dd9d3b7 with version 0.4.3. The exported game rendered a generated town and exited cleanly. Save format 12. The old executable and original saves are in `_engine/backups/version 4.2 game`.

Includes the longer day, traffic, ramp and frame pacing changes, city centers, glass towers, grass, lighting, loading, parking and redevelopment work. The remaining issues in 149, 154 and 156 still need attention. No extended playtest yet.

## New in 4.2 (requests 131 to 139, 25 December)
- **The freeze** (an error in every frame, autosave stopped): cars in a junction remember their roads by number, and a road that went away left the number behind. Checked by demolishing in both demo cities.
- **Junctions too close together** left no room for a car between them, so traffic stood in front of an empty road. The road tool now checks the room, also where a highway crosses a street; 291 such places in 16 random towns became 13 with streets only.
- **A wide road made narrow** cut its houses off from power. They keep their street now.
- **Gaps in zoned streets** at corners, tight bends and circles fill up. No building without a street in Harbor Mesa.
- **Ramps** leave and join gently, or the tool says why not; no car takes a ramp from beside the median. Merge lanes follow rules (`MergeLane.Want`), a new "Narrow highway" has two lanes, trumpets go 3, 2, 1.
- **Braking**: no car loses all its speed at once any more.
- **Bridges**: overpasses can start at a raised end, room under bridges is kept, piers stay out of lanes and off rails.
- **Forks and hairpins** under 15 degrees are refused; steep roads beside junctions are gone (101 places to 9).
- **Saving**: "New city" no longer suggests the name of a saved one, a failed save says so, one broken file no longer stops the list.
- **Ground**: lots on slopes no longer show ground through them (1,596 to 8 in Harbor Mesa), the edge of the map no longer shows as a line.
- **Contentment**: the trip people accept grows with the city (14 minutes up to 20,000 people, 19 at 180,000); shortages of power and water hurt by how much is missing. Harbor Mesa opens at 54 and stays there.
- The full reports: `Test report 4.1/REPORT.md` and `REPORT_2.md`, each with a table of what became of it. The short check of 4.2: `Test report 4.2/`.
- Checked and fine in 4.2: wild clicking for 45 s in Harbor Mesa and 40 s in Maple Bay; people on balconies and in parks; neighborhoods in big cities; hourly queues against routes; lines in Harbor Mesa all run; buying land keeps the city intact.

## New in 4.1 (requests 126 to 130, 24 December)
- **Ramps at a street** (Monroe Boulevard): the street was level at the ramp and steep right after it, so the ground of one lay over the other. Ramps now follow the street until they part, sidewalks end in a point, and old cities are put right when they open (`LevelRamps`).
- **Demand in big cities**: a fifth to a third of all jobs stood empty and homes still chased every one of them. Homes now follow jobs people hold; empty floors fill before new ones are built; builders find free plots in a big city; businesses without staff close; long trips to work slow growth, none at 38 minutes. Towns under 20,000 people are as before.
- **Fewer notices** from 50,000 people: only fires that spread to a third building, public buildings that burn, and a summary now and then of what was lost. No single crashes. The city says so once when it gets there.
- **A street that crosses a freeway on the level** gets signals; before, nobody had to stop.
- **Harbor Mesa Plus**: the trumpet at (10890,2080) has its loop; 12 places where a street crossed a freeway on the level are gone (3 bridges, the others end before it); dead stubs near freeways removed; more power. 21 interchanges, all driven through (`Ways`) and looked at. About 439,000 people.
- **Harbor Mesa**: about 1,900 businesses without staff made room for homes. 179,000 people (137,000 before), 27 minutes to work, mood 68.
- Compared with 4.0 in the same run and no worse: `Mega`, `Checks`, `Ground`. `Visit --part ramps`, `Rows`, `Flow` and `Trams` complain exactly as they did in 4.0. `LotDrive` says 8 of 12 cars drive in to a place (not compared; no driving code changed). `Dusk` needs `--out`. Timed out before the end on the big city: `Exits` and `Buses` with Plus.

## New in 4.0 (requests 101 to 125, 24 December)
- **Endless land** (`Core/Land.cs`, `W.Tiles`): pieces a quarter of the first map, bought under Land. A road or track that left the map there ends at the old edge; the game says so before paying. Saves are version 9: older versions of the game can't open them. Land can't be sold back.
- **Through traffic** (`ThroughShare`, 5% at first): cars that only cross the city. **Traffic waves** on full highways.
- **Kinds of centers**: main downtown, satellite hub (about 1/2 as high), suburban center (about 1/3). More centers no longer make each other lower. Only high-rise zones follow the circle.
- **Trips view** (`TripsView.cs`): one neighborhood at a time, bundled.
- **Crosswalks in the middle of a block** (`RoadEdge.Cross`, `Life/Buttons.cs`): they never split the road, not close to intersections, with a light: 30 s of green for cars, at most about 33 s of waiting.
- **Congestion warning** also when trips take much longer than on empty roads (test `Crush`).
- **Birds** (`Life/Birds.cs`): 65 at most on Ultra; the user found 230 far too many (`Most`).
- **Walking distance to stops** is shown while drawing lines and placing stations (`CircleOf`): bus 400 m, streetcar 600 m, subway 1,000 m, train 1,500 m along streets; the circle is that divided by 1.25.
- **Ramps that end in a street**: one street that bends there has a round corner (`Turns`, `Around` in RoadMesher.cs) without a median in the bend, and a ramp only gives way to cars whose way it meets (`Junctions.Meet`). Before, trucks stood at such an exit for ever.
- **Half as many trucks leave the map** (`Traffic.cs`, `exits ? 0.5f`).
- **Steep banks** beside roads and lots are laid back (`Core/Slopes.cs`, `Soften`). **Gaps between lots** become lawn or part of the lot beside them (`YardView.cs`).
- **Buildings across ramps**: a lot can no longer reach across a road or a ramp (`Between` in ZoneGrid.cs, `RoadThrough` in Slopes.cs). Those that stood there go when a city is opened.
- A road can't be widened into another one any more ("... is in the way").
- **Test windows** show the picture and a caption (`TestBanner.cs`); before, they were blue.
- **Ten-minute play session** (`Playtest --part play`), found and fixed: crash when a car came in very close behind another (`MakeCar`), the exit at Mission Street, slopes, gaps, clipping roads, ramps to nowhere. `Playtest --part again --rounds 60,77` goes back to a round.
- **Cities**: `tests/Mend.cs` repaired Harbor Mesa (interchange 7 had no streets, short pieces between intersections, buildings on ramps). **Harbor Mesa Plus** (`Demo --plus`, then `Mend`, then `Demo --plus --grow 1`): about 435,000 people on four times the land, a second downtown, three hubs, three suburban centers.
- Run on the released source: LineTest, SimTest, Jams, Joins, Cross, Rides, Crush, PassTest, Stubs, Node1, Exits (Plus), Renew. A few hours earlier, before the last small changes: MoveTest, HoodTest small, LandTest, UndoKeys, LineLook, Street, Rows, Medians, Lorries, Faults, Long centers. The user asked to wrap up, so not rerun: Balance, Placed, Raze, Ground, Knots, Ramps, Flow, Trams, Loops, Rounds, Menus, Tour, Visit, Kerb, LotDrive, Checks, BirdTest after the cut.

## New in 3.8 (requests 93 to 100, 24 December)
- **No automatic lines.** Nothing runs until the player draws a line. `City.TakeOverAutomatic` turns the lines that ran by themselves in cities before save version 7 into the player's own.
- **Streetcars.** A ring of track is solved as one round (`BuildLine`, `Ring`); turning back in the street costs 900 s in the search, so it only happens where there is no block, one-way track or roundabout to turn around on. `RoadEdge.Rails(way)` says which way track runs (`RoadOpt.TramFwd`, `TramBack`). Vehicles stay when a route shifts (`DropOldLines`), and lines keep to their streets (`_keep`).
- **One-way strokes** (`RoadTool`: `Directed`, `Stroke`, `Finish`): one-way roads and one-way rails follow the drag and are built when the button is let go. Escape cancels. A free change counts for undo now (`UndoStep.Any`).
- **Cars see a streetcar that waits half inside a junction** (`StandsAcross` in Drive.cs).
- **Buses** (`RunLines`, `MyLine.Load`): enough vehicles that the fullest stop is about 70% full; when the depots run out, the emptiest lines give some up. Buses of one line keep apart (`HoldBack`).
- **Neighborhood names**: `HoodNames.cs`.
- **Freeway exits downtown look quiet at rush hour**: measured with `Exits`. Evening exits 41%, on-ramps 77%; morning exits 74%. Without transit the ramps only get 5% more. No through traffic existed.
- Known: a streetcar jumps 0.9 m once in a while in the loop on a boulevard (also in 3.7). `Trams` needs over 170 s and shows small roughness, as in 3.7.

## New in 3.7 (requests 88 to 92, 24 December)
- **Skyline around a center** (`Levels.cs`): `FloorsAt` gives the floors wanted at a spot: a straight line from the peak to `Rim`, the average height of the Apartments standing around the edge of the circle, times noise by block and by lot. `GrowTall` picks the building type and size that comes closest. Nothing in a tower zone is lower than `Rim`; what was built lower earlier is replaced in time. Outside the circles nothing changed.
- **Demo city** "Harbor Mesa" (`tests/Demo.cs`, headless): roads, services, lines, zones and growth in code. `--stop roads` draws only the plan, `--push` sets how hard it grows. `Fill` lays streets on all land still empty.
- The finished demo city went through `Demo --touch file` (more power, bus lines, wider roads, signals, small parks) and `--quick 1` (settle, measure, save). At rush hour 14 of 1,749 junctions are over 1, the worst 2.46 at (5120, 7200). Strips beside the freeway and some lots are still open land.
- Fixed on the way: street names like "3th", a crash with very narrow courtyard buildings.
- `Street` says "cars follow each other out of the circle" BAD now and then, in 3.6 as in 3.7: it rests on 2 to 11 pairs of cars. `Rows` is the steadier check.
- `tests/Postcards.cs`: pictures of any saved city, `--both 1` with and without menus, seventh part of a shot = a view (map, maptraffic, maptransit, junctions, Traffic, Transit ...).
- Tests save into `_engine/lanes/<lane>/City Game/saves`, never into the player's folder.

## New in 3.6 (requests 80 to 87, 24 December)
- **Queues and routes agree** (`Rush.Pass`, `Junctions.Bustle`). Until 3.5 a trip never ended in the hourly queues: cars that had arrived drove on through the next junctions, so roads held 2 to 5 times what the routes put there (27 times at night), and route choice never saw those jams. Now arrivals leave, the hour changes everywhere at once (`RoadEdge.Meant`), and only what a jam holds back travels from junction to junction. `Bustle` (3) is the number of vehicles for each counted trip, my estimate, chosen so that rush hour is about as busy as before. Test `Flows`. City of 140,000: 3,800 cars waiting at 17:00, none by 22:00.
- **Design of a junction** (`Design --city file --spot n --why 1`): stop signs, lights, turn lanes, lanes joined by hand, roundabout, with the camera 3 km away.
- **Interchanges** in `tests/Shelf.cs` (`--probe clover|trumpet|ddi`, `--drive 1` sends cars through).
- **Ramps**: `City.RampOf` and `Bulldoze(List)` take a whole ramp; `Curve2.Loop` makes loops; `RoadBlend.cs` draws the change from freeway to street. Tests `Stubs`, `Knots`.
- **Drivers** (`Drive.cs`: `TopSpeed`, `Drift`, `Pedal`) and **jam memory** (`Life.cs`: `_stood`, `_recall`). Test `Rush --boost 1.5 --hour 17`. People at lights step out only in the first part of the green, so turning cars get through.
- **Subway**: `Life/Platforms.cs` (stairs, passage, waiting, getting on and off), `TunnelView.cs`, `DataView.Under`, key N, shaders `ped_well`, `ped_below`. Test `Rides`.
- A cut right at the end of a road made `BuildRoundabout` crash; fixed.
- **Layouts** may be as steep as the streets they were copied from (`Planner.Steep`): levelled junctions leave short steep bits, and copies of them were refused.
- **Fire engines** lose time to the queues on their way at that moment (`City.Held`), at most 15 s a road, no longer to the average rush hour.
- Tests on 3.6: nothing fails that did not fail in 3.5 (`Checks --only walk` 2, `Loops --road Boulevard`, `Trams`, `LaneTest --part rules` with Maple Bay). Left alone: now and then two cars brush each other where ramps join the diverging diamond (`Shelf --probe ddi --drive 1`). Not run: `Balance` after the change of `Bustle` to 3 was run once and is close to 3.5; `Long`, `Memory`, `BrandsTest`, `FarTest`, `Outside`, `Rise`, `Dusk` were not rerun.

## New in 3.5 (requests 76 to 79, 24 December)
- **News** (`Core/Press.cs`, `UI/HudNews.cs`): the simulation calls `Print(...)` with what happened; the page shows at most five stories that matter now, with one lead story and a picture.
- **Layouts** (`Core/Layout.cs`, `Tools/LayoutTool.cs`, key L, Roads > Layouts): drag a box to copy streets, signs, zones, services and placed buildings; turn, stamp, keep on a shelf (`user://layouts.txt`, for all cities). Five ready-made ones in `src/Core/layouts.txt`, drawn and written by `Shelf --write 1`. Rails and stations are not copied. Town layouts follow the land (`Spot.Iron`) and stand on filled ground over a dip up to 9 m (`FitExact`); anything with a highway keeps to one even slope. If a layout does not fit where it was pulled to a road end, it lies loose under the mouse.
- **Two roads side by side** (`RoadTool.Pair`, `Beside`): the second road runs the other way when they are one-way. `[` and `]` change the space.
- **Buildings** (`AssetTool`, key G) can be placed with normal money: 60% of what they would sell for (my choice). They start 35% full and fill up like others, are never abandoned or replaced. Hold and pull along a street for a row; one undo takes the whole row back.
- **Lines** (`LineTool`): orange rings for the 24 biggest groups without a stop, a circle for the reach of each stop, people and jobs in reach.
- A planned road shows faintly through hills and houses (`RoadTool.Through`).
- Tests: `Paper`, `Shelf`, `Placed`, `Visit --part design|town|speed`.

### Play session, 24 December (78): new towns on three maps, two copies of Maple Bay, Summerfield, the city of 140,000
Fixed:
1. Buildings placed beside a bridge got no power, water or people, without a word. The tool now says "The street is a bridge here".
2. Copied streets became bridges over every dip, so nothing could stand along them (11 of 32 streets on a hilly map, now 1).
3. Pulling a row of houses from a corner got stuck on the cross street.
4. Every house in a row looked the same.
5. Right after placing something, the spot turned red and said that a building was in the way.
6. "Money is unlimited" was written in red when the city lost money.
7. The label of a bus line ran two sentences together.
Tests on 3.5: nothing fails that did not fail in 3.4 (`Checks --only walk` 2, `Flow` braking, `Stuck` 1 car over a median, `Loops --road Boulevard`).
Seen, left alone: a new line says it needs a depot with power until the depot is finished.

## New in 3.4 (requests 72 to 75, 24 December)
- **Ramps begin on the outer lane.** Their curves used to start at the junction point in the middle of the highway, so they came out at an angle, with a gap in the wall. Now `MergeLane.Tie` gives the start, `City.Refit` bends a ramp anew when its merge lane or its highway's width changes, and `RefitAll` does it for old cities when they open (a ramp with no room keeps its shape). `RoadMesher.Corner` carries wall, ledge and edge line around the join.
- **Trucks standing before exits.** `MayGo` wanted room for half a truck on the next piece, but pieces beside a ramp can have only 6 m left. At a joint without a junction whoever finds the next piece empty now drives on, and `RoomIn` counts the pieces after a short one. `Idle`, Maple Bay: 3 stood up to 84 s, now none.
- Tests: `Visit --part ramps` compares preview and built ramp, also freehand and after undo; `Ramps --wide 1` changes every highway; `Flow` says who stands on a highway and why.
- Seen, not fixed (3.3 does it too): about 1 in 200 trucks turns around on the highway beside Lincoln Drive (route 168/1 to 168/0; `Drive` forbids it, so it must come from `Traffic.cs`); hard braking where a ramp ends at an avenue with lights.

- **Traffic far away (74).** `Life/FarCars.cs` with `shaders/far_car*.gdshader*`: boxes the graphics card moves along each lane, their number from the equations (`Life.OnRoad`: moving, waiting, share that waits at the light). They begin where the real cars end (`Life.Real`), and take over everywhere when the camera is very high. In a big city the circle of real cars shrinks to what the car limit can fill (`_fits`), so streets no longer look empty. Real cars beyond 1100 m are plain boxes (`veh_dot`). Only on High and Ultra. They don't stop at lights or turn; one can see that only from close by, where real cars are.
- Frame times, 140,000 people, Ultra, night, no frame limit, 3.3 then 3.4: street 14.1 / 14.7 ms, town 22.2 / 26.3, high 11.8 / 12.3, higher 10.4 / 11.6, top 8.5 / 9.8, side 13.0 / 15.6 (`Above`).

### Play session, 24 December (75): about 10 minutes in Summerfield, Maple Bay and a city of 140,000
Fixed:
1. Esc right after clicking a button in the top bar only closed the button's hint, not the window. `Game._Input` now takes Esc first when a window is open.
2. Esc on the web map opened the menu. Now it closes the map.
3. Several firms with the same name and sign side by side (three "Box Turtle Freight"). New buildings pick another name if one like it stands within 350 m (`City.SameNameNear`). Buildings already standing keep theirs.
4. Two cars stood for a minute leaving a gap for somebody who did not come. After 20 s they close up.
5. The Money and People windows covered part of the Dev panel. They now open beside it.
6. News said "Nothing yet." in a city with years of history. It now says that nothing is new since the city was opened (old news is not saved).
Seen, left alone: the numbers above the statistics graph are last month's, those below are today's; now and then a car stands up to about a minute while parking in a very busy street.

- **Ramps** (`PathMaker.Slip`, `RoadTool.Path`) and **merge lanes** (`MergeLane.cs`, `RoadOpt.TurnA/TurnB` on a highway piece): `RoadEdge.Merge`, `MergeOpen`, `Extra`. `Ramps --merge 200` and `--city file` check lane width beside walls.
- **City centers** have a ring (`City.Ring` 1.6, `NearCenter`, `Dig`). New looks `ApartmentMid`, `MixedTall`, `OfficeBlock`, `OfficeHigh` and seven city services, all drawn in `LotCity.cs`; `CivicDef.City` names the ordinary service each stands for.
- **Parking**: `City.OwnBays` holds the shares, `Building.Garage` and `BuildingSpec.Park` (0 lot, 1 garage below, 2 few places) what is drawn; garage mouths in `LotDrives.Mouth`. Kerbs fill later than before, so public lots matter only in denser places.
- **Bottom bar**: `Hud.RoadTabs`, `ZoneShelf`, `CivicShelf`, `Shelf`. A new service needs a place in `CivicShelf`; `Menus` fails if one is missing.
- Failing before and after alike: `Trams` (a streetcar stands about 125 s), `Kerb`, `Medians` (3 of 405 at Maple Bay), `Checks --only walk`, `LaneTest --part rules` on a new save.
- `Tour` needs `-TimeoutSec 420`.

## New in 3.2 (requests 55 and 56, 24 December)
- **Gridlock while watching.** Cars kept coming in from out of view however full the area was, went into full roads, circled for parking, and one waiting to park could hold a lane for two minutes. Now `Survey`, `Crowded` and `IntoJam` (Life.cs) keep crowded areas from filling up, `PullIn` (Curb.cs) gives up after 45 s, or 10 s with a line behind, and `Shift` (Drive.cs) no longer leaves cars across two lanes. `Watch`, Maple Bay: 2.8 to 3.6 m/s, 0.6 to 1.1 times the cars that belong there; before 1 to 2 m/s and three times too many. About 40% of the equations' cars get through a junction on screen; that gap is older and was not looked at.
- **Lane connections** (`LaneLinks.cs`, `RoadTool.ByHand`): see `CLAUDE.md`. Signals still plan their arrows from the automatic lanes (`Signals.Plan`).
- **Roads no longer sink**: every new sign or lane at a junction levelled it again and lowered the road a bit, until the ground showed through. Only junctions whose roads changed are levelled now (`_reshaped`).
- When every space is taken, a car may still brush a parked one on its way into the yard (`Kerb`, "no place free", 3 cars in a test with everything full).
- `LotDrive` needs `-TimeoutSec 240`; 8 of 12 in, 10 of 12 out, the same in 3.1.

## New in 3.1 (requests 48 to 54, 24 December)
- **Neighborhoods** (`HoodShapes.cs`): `HoodSpan` 700 m (was 1400), `HoodWish` 120 + 6 x root of people and jobs, 200 to 3500. A city from before settles into small ones at the first reshaping.
- **Trucks**: loads a day for each job cut to a third (`Traffic.cs`, `Goods`). `Life.Scan` no longer draws a truck as two vehicles (the equations count it double). Fewer semis among them.
- **Vanishing vehicles** in Summerfield were trucks whose trip ended at a corner: a town without a way out sends its loads to shops, and the last stretch to the shop was missing (`ends`, `door` in `Traffic.cs`). A trip that ends in the middle of town now fades out instead of dropping out.
- **Parking** up to `City.ParkWalk` (400 m) from the door, nearest first; the walk back is part of the search time (`Rush.cs`, `Curb.cs`).
- **City centers** shape all high-rise zones (`City.HighRise`): "High-rise mix" (was "Downtown"), homes and offices. Towers are never smaller than stage 5. Plots zoned outside a circle before this stay until the circles change.
- **Medians**: arriving cars take the outer lane (`Arrives`), nose and tail stay off the median (`OffMedian`, end of `StepCar`), a lane change carries on across a joint (`Enter`). Whoever pulls in no longer waits for someone standing behind (`Hold`).

## New in version 3
- **Stuck cars.** Cause: after every road change, parked cars still counted as standing in the lane. Also two cars for one driveway, an alley far behind on very wide lots, and turning across a creeping car. A car that blocks others gives up its turn, drives on, or fades out (`InWayOf`, `Forced`).
- U-turns at junctions (rare, costly), no driving over medians, half-crosswalk rule (`Meets`, `_onCross`, `_crossers` in Life.cs), also in the middle of a block.
- Cars don't appear on top of somebody who is crossing (`Fits` in Life.cs). Who has waited long for people drives in behind the line, but no longer skips red lights or oncoming cars.
- Streetcars turn on a real loop on avenues and boulevards; on narrower roads they change track (`TramTurns.cs`, `Trams.cs`).
- Subway instead of monorail (`Rail/TunnelView.cs`). Cities with a monorail open as subway (`SaveGame.cs`, `tests/old_monorail.city`). Prices are estimates.
- People on balconies, decks, patios, roof terraces and in parks by time of day (`Outside.cs`, `LotPeople.cs`).
- Walls at onramps meet in a V, parking lines run on between segments, lots no longer lie on curved roads, a removed road takes the buildings facing it, roofs don't flicker, sun and shadows move smoothly, construction is twice as quick, scroll bars have their own space.

## Questions the user asked, and the answers
- **What if roads aren't repaired?** They get up to 35% slower, have up to six times the crashes (each blocks a lane for hours), homes beside them are less wanted, people grow less content, and the repair bill keeps growing.
- **What if traffic backs up?** Queues reach back and block the junction before. Trips to work get longer, so jobs and shops drift out of reach, demand falls, fire engines arrive late, and past a point nobody builds tall there.
- **Do fires show?** Yes: flames and smoke on the building, engines that drive there, and it burns down and spreads if no station can reach it.
- **Is it a "statistics-based" simulation, and what is the approach called?** Suggested name: *flow-based city simulation*. One paragraph to give them: "The city is a set of neighborhoods that redraw their own borders as it grows. Each has so many people, jobs and skills. Equations match workers to jobs by travel time, spread shoppers, pupils and freight over the roads and lines, and let queues build up hour by hour. Travel time, land value, services and safety decide who wants to live or build where, and that changes the traffic again. No resident is simulated one by one; the people and cars you see are drawn from those flows, so they always agree with the numbers." It is statistical in that it works with averages and shares, but it is driven by equations, not by random draws from statistics.

## Every request that is done

"Built" means it is in the game but was never checked on its own.

| # | Request | State |
|---|---|---|
| 1 | Local git versions, save version 1 first | done; replaced by GitHub only, see 76 |
| 2 | Traffic management: junctions with a "how full" number, queues that back up into the junction before | done |
| 3 | Real cars up close, equations only far away | done |
| 5 | Many Cities: Skylines 2 style features without simulating each person | done, list grows below |
| 6 | Freeform road drawing | built |
| 7 | Cottage courts in middle density | done |
| 8 | Time of day and rush hour; a month is one day; people age a month; no waves of deaths | done |
| 9 | Zone box follows a tilted street grid | built |
| 10 | Ctrl+Z for roads | done |
| 11 | Carry a grid on from its rounded corner | done |
| 12 | No bare gaps in bends, between houses, or behind a lot on a curve | done |
| 13 | Speeds: a day in 10 minutes at 1x, 3 minutes at 3x, cars to match | done |
| 14 | Trains, streetcars, transit lanes (the monorail of version 2 is now a subway, see 38) | done |
| 15 | Buildings level up with the wealth around them | done |
| 16 | Headlights no longer flicker | done |
| 17 | Realistic parking, parking lots and a garage | done |
| 19 | Many more business buildings, names and logos by wealth | done |
| 20 | Fires show on buildings and need a fire station | done |
| 21 | Snapping like Cities: Skylines 2, easy ramps | built, ramp test missing |
| 22 | High-rise zones | done |
| 23 | Cars no longer sink into parking lots | built |
| 24 | Jaywalking only on Streets | built |
| 25 | Roundabouts: no overlapping, no getting stuck | done |
| 26 | Cars no longer vanish in sight | done |
| 27 | Houses have parking, middle density a little, apartments none; angled parking streets | done |
| 28 | Cars don't stack when traffic backs up | done |
| 29 | City centers with a radius; Downtown only inside; edge as high as Apartments; homes and work mixed | done |
| 30 | Roundabouts drop onto existing junctions | done |
| 31 | Big city test, opening old saves, installing, saving version 2 | done with version 3 |
| 32 | A car stands still with its right signal on (parking conflict) | done |
| 33 | A streetcar needs a full loop to turn back on a single road | done: a loop on avenues and boulevards, points on narrower roads |
| 34 | No driving through a median | done |
| 35 | Parking lines run on between road segments | done |
| 36 | Demolishing a road takes the buildings that face it along | done |
| 37 | Roofs no longer flicker at dawn and dusk | done |
| 38 | Trains, subway, streetcar and bus; no monorail | done: tunnels under everything, cities with a monorail open as subway |
| 39 | Lots no longer cover the road on curves | done |
| 40 | Jams that never end: the car that causes it takes another way, or fades out | done |
| 41 | U-turns at junctions, rare | done |
| 42 | Construction twice as fast and smoother; sun and shadows move smoothly | done |
| 43 | The scroll bar no longer covers the person panel | done, in every scrolling window |
| 44 | Cars wait only for people on their own half of a crosswalk | done, also in the middle of a block |
| 45 | Walls no longer cross the lanes where a highway ramp joins | done |
| 46 | A car stands still with a free lane in front of it | done: cars that had already parked still blocked the lane after a road was changed |
| 47 | People on decks, balconies and in parks at the right times of day | done |
| 48 | Neighborhoods are way too big | done: at most about 700 m across, and fewer people and jobs in each |
| 49 | Way too many trucks | done: a third of the deliveries, and a truck no longer counts as two vehicles on screen |
| 50 | Vehicles disappear at a junction (Summerfield, Grand Avenue and Forest Boulevard) | done: they were trucks whose trip ended at the junction; now they drive on to a shop. The lanes were not the cause |
| 51 | How far can people park from where they are going? A few blocks | done: up to 400 m, the nearest free place first, and the walk back counts |
| 52 | City center rules also for high-rise offices and high-rise homes | done: only inside the circle, tallest in the middle |
| 53 | Rename "Downtown" | done: "High-rise mix" (it is shops, offices, hotels and homes) |
| 54 | Cars still drive over medians | done: they turn in from the outer lane, long trucks keep nose and tail off it, no sideways jump where two road pieces meet |
| 55 | Traffic goes to gridlock while zoomed in for a minute, and again after coming back | done: no new cars into a crowded area, no trips into full roads, no endless circling for parking, nobody holds a lane for minutes to park |
| 56 | Custom lane connections at intersections, like TM:PE | done: Roads, Junctions, Lane connections; cars and equations both follow them |
| 57 | Highway ramps are finicky; dedicated merge lanes after a ramp | done: ramps bend gently into the highway; merge lane from the ramp tool ([ and ] for its length) or Roads, Junctions, Merge lane |
| 58 | Lane changes brake abruptly, jerky traffic | done: at a busy ramp hard braking fell from 2.4% to 0.4% of the time, standing from 15% to 3% |
| 59 | Play 10 minutes in a medium city and look for bugs | done (Maple Bay copy, about 7 minutes): a chosen card lost its light on a second click, the Parking tab did not open; both fixed |
| 60 | Trees and buildings stick through raised highways | done; grown buildings that pierce a raised road are gone when an old city opens |
| 61 | Are buildings replaced after rezoning? | answered: only once the old one is 55 days old or abandoned, not placed by hand, there is demand, and the new one is much bigger or wealthier. The user chose to keep it this way (24 December) |
| 62 | Smooth heights from the peak of a city center down to apartments | done: four new building types (13 to 42 floors) |
| 63 | Why is nobody taking the subway, visually | done: riders were counted but not shown; now they walk to the stairs and come up |
| 64 | ` hides and shows the bubbles over neighborhoods | done |
| 65 | Dev view of intersections, green under 0.75, yellow to 1, red over 1 | done: F9, Intersections |
| 66 | Several options for services, such as urban schools | done: seven city versions (Services, City lots); prices are estimates |
| 67 | Make the bottom bar easier to use | done: six groups with headings; Roads has tabs; Parking is a tab of Roads, landmarks are under Parks |
| 68 | Secondary zone around city centers without high-rises | done: a dashed ring, 1.6 times the circle; taller Apartments and garages below |
| 69 | Parking by density | done: high 25% of residents in a garage; middle 40% in a garage in the center and ring, else 20% on the lot; low 80% on the lot. Offices with a garage: 10% of jobs (my choice) |
| 70 | Bare strip across an avenue now and then | done: the ground showed through sunk roads; old cities are mended when they open |
| 71 | Outer lane pinched by the wall at a ramp | done |
| 72 | Built ramps snap oddly and aren't smooth, although the blue preview looks good | done in 3.4: ramps begin on the outer lane instead of in the middle of the highway, wall, ledge and white line run on without a break; ramps in old cities are bent anew when the city opens |
| 73 | (from the second picture) Cars bunched up on the highway before an exit | done in 3.4: the piece of highway or ramp ahead can be very short; trucks thought they would not fit and stopped in their lane, up to 84 s |
| 74 | Ultra and High: draw more, and make traffic look real from very high up, with small lights at night | done in 3.4: cars far away are worked out from the traffic on each road (up to 16,000 on High, 50,000 on Ultra), white lamps in front and red ones behind at night; detailed buildings, trees, cars and people reach further out |
| 75 | Play for another 10 minutes, make small fixes, document them | done in 3.4 |
| 76 | No local git versions, only GitHub | done: `github.ps1` is the only way to save; the hidden folder that git needs to talk to GitHub stays, without history |
| 77 | News window: look newsy, only what matters now, not a long list | done in 3.5: a newspaper page, at most five stories |
| 78 | Play another 10 minutes, find issues | done in 3.5 |
| 79 | Make designing the city really good and put it up front: roads, transit, houses, buildings, with unlimited or normal money | done in 3.5: copy and stamp layouts, two roads at once, rows of buildings (with normal money too), transit shows whom a line reaches. More ideas can follow once the user has tried it |
| 80 | Ready-made highway interchanges: compact trumpet, four-way cloverleaf, diverging diamond | in 3.6: Roads, Layouts |
| 81 | The last piece of an onramp is very short, hard to delete, and leaves small bits | in 3.6: demolishing takes the whole ramp and its merge lane (Shift: one piece), no bits stay behind |
| 82 | People go all the way down the subway stairs; an underground view with stations, people and trains loading; click people there | in 3.6: key N, or "Look below" at a station |
| 83 | Better junction between freeway and street; look at the handmade cloverleaf and mend the snapping | in 3.6: road, lines and walls change over gradually; ramps can turn in real loops, and old loops are bent anew when a city opens |
| 84 | Drivers more human: different speeds, small flaws | in 3.6 |
| 85 | Roads can still be overwhelmed, at least at rush hour; the jam is there before you look and still there when you come back | in 3.6 |
| 86 | The design of an intersection counts for its traffic even when nobody looks | in 3.6: checked with five designs of one crossing, camera 3 km away (`Design`); queues and routes now use the same numbers |
| 87 | What is jam behavior based on (example) | answered |
| 88 | Close the game, install 3.6 | done 24 December, 4:55 pm |
| 89 | A demo city file that looks very realistic: freeway, downtown, large suburbs, transit that works, traffic that flows; land near the freeway and open areas filled in | done: "Harbor Mesa" is with the saves, made by `tests/Demo.cs` |
| 90 | Good screenshots of it, each with and without the menus, also the web map and traffic | `tests/Postcards.cs --both 1`; `Final pictures/Demo city` |
| 91 | City center heights fall to apartment height at the edge: a straight line with some noise, not a smooth cone | in 3.7: `City.FloorsAt` |
| 92 | The lowest height in tower zones is that of the apartments at the edge of the primary zone; without any, the lowest apartments there are | in 3.7: `City.Rim`, `LeastFlats` (a 4 floor walk-up) |
| 93 | Why freeway exits downtown don't look busy at rush hour | answered, measured with `Exits` |
| 94 | No automatic lines at all | in 3.8 |
| 95 | Streetcar loops work; one-way track, a block or a roundabout replaces the loop in the street | in 3.8: test `OneWay`, `Rounds` |
| 96 | Direction of one-way rails and roads by click, drag and let go, like CS2 | in 3.8 |
| 97 | Much more varied neighborhood names | in 3.8 |
| 98 | Buses work well and don't overcrowd | in 3.8 |
| 99 | Harbor Mesa is updated with every version | standing rule, see CLAUDE.md; test `Renew` |
| 100 | What a map with 4x the area costs | answered |
| 101 | Endless map: buy tiles (a quarter of the first map) by dragging, land is only made when bought, warning when an outside connection is cut | in 4.0 |
| 102 | Trips from edge to edge as an adjustable percentage | in 4.0 |
| 103 | Phantom traffic waves | in 4.0 |
| 104 | City centers: main downtown, satellite hub (half as tall), suburban center (a third); more centers no longer lower each other | in 4.0 |
| 105 | Harbor Mesa Plus: the map in the corner of a square 4x as big, with several centers | in 4.0 |
| 106 | Play the new game for 10 minutes and fix what turns up | in 4.0 |
| 107 | Trips between neighborhoods: one neighborhood at a time, bundled by direction, and something it helps with | in 4.0 |
| 108 | Harbor Mesa Plus is its own city, the old Harbor Mesa stays; all neighborhoods laid out, other street patterns, a second downtown and smaller centers | in 4.0 |
| 109 | Check that jams build up and matter: too many homes on one road, too many people through one way out | in 4.0: test `Crush`; the traffic icon now also comes when trips take much longer than on empty roads |
| 110 | Crosswalks in the middle of a block, on roads and wider; never split the road, not close to intersections | in 4.0 |
| 111 | A light at those crosswalks; people wait so that traffic keeps moving, but not too long | in 4.0: 30 s of green for cars, at most about 33 s of waiting |
| 112 | Explain the scripted recession | answered |
| 113 | Birds | in 4.0 |
| 114 | Test windows only showed blue | fixed (`TestBanner.cs`) |
| 115 | How far people walk to a stop, and see it while drawing lines | in 4.0 |
| 116 | Which zones follow a satellite or suburban center | answered: high-rise mix, high-rise homes, high-rise offices |
| 117 | Exit at Mission Street (picture p16): trucks stood for ever, odd corner, cars through the median | in 4.0 |
| 118 | Rounds 60, 77, 83, 89: roads that clip or look odd | mostly in 4.0; where two roads part at a narrow angle there is still one bare patch of asphalt |
| 119 | Round 67: gaps between lots | in 4.0 |
| 120 | Round 74: steep ground beside roads and lots | in 4.0 |
| 121 | Very short pieces between intersections in Harbor Mesa and Plus, on roads and larger | most removed; about 10 left in Harbor Mesa where a cut would take away a needed link |
| 122 | Freeway interchanges in Harbor Mesa that reach no local streets | in 4.0; also 6 more in Plus |
| 123 | Buildings standing on ramps (pictures) | in 4.0: cannot happen any more, old ones go when a city opens |
| 124 | Far fewer birds | in 4.0: 65 at most instead of 230 |
| 125 | Notes and git access ready for another agent | done; now in `CLAUDE.md`, "Versions" |
| 126 | A test brief for an agent that only has the exe, with the city it tests in saved | done on 24 December; the brief is no longer there |
| 127 | Ramps at Monroe Boulevard: ground over the ramp ends, broken sidewalks (picture) | in 4.1, in every city, also when an old one is opened |
| 128 | Demand that holds up in a very big city | in 4.1: homes follow jobs that people really hold, empty floors fill first, long trips to work slow growth |
| 129 | No notice for each and every fire once a city is big | in 4.1, from 50,000 people |
| 130 | Harbor Mesa Plus: unfinished trumpet, freeway crossing a boulevard on the level, and more | in 4.1: every interchange checked by driving it (`Ways`) and in pictures |
| 131 | Fix what the big check of 4.1 found | in 4.2; state of each point in `Test report 4.1/REPORT.md` and `REPORT_2.md` |
| 133 | Play the game like a normal person for 20 minutes and fix the errors seen; code may speed it up, but no row of tests | in 4.2: a new town and a copy of Harbor Mesa |
| 134 | Trumpets: not three lanes into one; better merge lanes | in 4.2: 3, 2, 1 with the new "Narrow highway"; one lane from an onramp to a near exit |
| 135 | Zoned buildings without gaps on jagged, curved and angled roads | in 4.2 |
| 136 | Ramps never from the lane beside the median | in 4.2 |
| 137 | Odd brown lines in empty plots (picture) | in 4.2: grass follows the ground exactly |
| 138 | Rules for an agent that builds a city | `Test report 4.1/CITY_BUILDING_RULES.md` |
| 132 | Put the notes in order | done 25 December, and once more the same day with three files: `CLAUDE.md`, `OPEN REQUESTS.md`, `HISTORY.md` |
| 139 | Another round of testing, with fresh notes for the agent that fixes what it finds | done 25 December: tests and pictures in `Test report 4.2/`, the points are in `OPEN REQUESTS.md` |
