# The room server

A small program for a computer that is always on. It does three things for City Game:

1. It lists public rooms and lets people into private ones by their code.
2. It passes on what the host and the guests send each other. Everybody connects outward to this server, so players change nothing on their routers.
3. It fetches the newest version of the game from GitHub and offers it on the title screen. From 6.1 on it also brings its own program up to date.

The city itself runs on the host's computer. The server stores no cities, no chat and no list of players, and it tells no player the address of another.

## What it needs

- One open port: **27540 TCP**, passed on by the router to this computer and allowed in its firewall.
- A name or address that players can reach. A name is better: it can stay the same when the home address changes. Everybody who has the game can find this address in it.
- About 1.5 GB on the disk for the files of the newest version (Windows, Mac and Linux) and the ones before while it changes. Little memory, hardly any processor time.
- Upload: a big city sends each guest up to about 1 MB a second, and all of it passes through here.
- Nothing to install: the program is one file. `City-Game-<version>-Server.zip` on the release has it with the start files.

## The password

Write it into the first line of `password.txt` beside the program. Capital letters do not matter. Players type it once and the game remembers it. Without that file everybody with the game can use the rooms. After a change, start the server again.

The password never travels over the line: the server sends a random word, and the game answers with a proof that it knows the password. 12 wrong tries a minute from one address are the most. Take a password that is hard to guess and used nowhere else: whoever listens on the line could try guesses at home. Games before 6.1 know no password, so they can't use the rooms of a server from 6.1 on. They still get the new version there. Never put the password on GitHub or into the game.

## How many players in one city

Write the number into the first line of `players.txt` beside the program: 2 to 8, the host counted. The program makes that file with a 4 in it when it is missing. A new number counts within seconds, for open rooms too, and the server needs no new start. A lower one sends nobody away; it only lets nobody else in.

Every guest needs another line from the host through this server: with 8 players in a big city that can be 7 MB a second, up from the host and both in and out here. Games of version 6.1.1 and older stay at three players, whatever the number. Without this server, at home or over a port of the host, it is always three.

## Starting it

    CityRooms --repo OWNER/NAME --files FOLDER

| Option | Meaning |
|---|---|
| `--port 27540` | another port; players then type `address:port` |
| `--files folder` | where the files of the newest version lie; a folder for nothing else |
| `--repo owner/name` | where the releases are. Without it: rooms only, no updates |
| `--every 10` | minutes between two looks for a new version |
| `--password file` | another file than `password.txt` beside the program |
| `--one-address` | behind a VPN that makes all visitors look like one |
| `--try address:port` | from any computer: does the server answer there, which version does it offer, does it want a password? |

It says what it does, line by line: rooms that open and close (no names), new versions, trouble with GitHub.

Let it start with the computer, under a user account without special rights:

- **Windows**: put your port into `Start room server.cmd`, then double-click `Start with Windows.cmd` once and say yes when Windows asks. It sets up a task called "City rooms" (starts with Windows, without a window, before anybody signs in, under the account "Local Service") and opens the port in the firewall for this program only. What the server says is then in `log\log.txt`. Double-click it again after changing the port, the repository or the password, or to take it out. Before you replace `CityRooms.exe` by hand, end the task "City rooms" in Task Scheduler.
- **Linux**: a systemd service with `Restart=always`, `DynamicUser=yes`, `StateDirectory=cityrooms` and `--files /var/lib/cityrooms`.
- **macOS**: a LaunchDaemon with `KeepAlive`. macOS asks once whether the program may take connections.

## Windows behind a VPN that forwards a port

The router needs no change then: the VPN takes visitors in at its own address and passes them on.

1. Reserve a port with the VPN provider, **TCP**. Players use this port from outside. Let it lead to the same number on this computer (often: leave "local port" empty). Any number is fine; it only has to stay the same from now on, because it is built into the game.
2. If the provider offers a fixed name for your connection, use it. An address in numbers belongs to the VPN server and changes with it.
3. Put the port into `Start room server.cmd` (right-click, Edit) and start it.
4. If it says `room server on port ...`, close that window and double-click `Start with Windows.cmd`. It also opens the port in Windows Firewall, in public networks too: Windows usually counts a VPN as one. By hand it would be, in PowerShell as administrator, with your port and folder:

       New-NetFirewallRule -DisplayName "City rooms" -Direction Inbound -Action Allow -Protocol TCP -LocalPort 12345 -Program "C:\City rooms\CityRooms.exe" -Profile Any

5. From another computer: `CityRooms --try name:12345`. It says IT WORKS, NOTHING ANSWERS or SOMETHING ELSE answers.

Good to know:

- While the VPN is down nobody gets in. Set it to connect at start and by itself after a break. That includes a restart of the computer: a VPN program with a window usually starts only when somebody signs in. The room server needs no new start, and rooms come back with the same code.
- All data goes through the VPN twice, in and out, so its speed counts for upload **and** download.
- Behind some VPNs all visitors seem to come from one address. The log says so when it turns somebody away for that reason; then add `--one-address` to the line in the start file.

## The program renews itself

On Windows, every 10 minutes the server looks for a new release. If the release has a newer room server, it fetches it, checks it against the signed note, and lets it show that it runs on this computer. Then it waits until no room is open and nobody downloads, changes places with it, and the start file starts the new one. The start files, the port and the password stay as they are. This needs the start files from 6.1 on, and the rights that `Start with Windows.cmd` sets, so double-click that once more when you come from an older version. If a new program does not run here, the old one stays and the log says why. On Linux and macOS, replace the program by hand.

## The key for GitHub, only for a private repository

The releases of a public repository can be read without a key, so there is nothing to do. For a private one the server needs a key that may read it. The owner of the repository makes it: GitHub, Settings, Developer settings, Fine-grained tokens. Only this one repository, only **Contents: Read-only**, with an end date.

It goes into the environment variable `CITY_GITHUB_KEY` of the service. On Windows: "Edit the system environment variables", Environment Variables, New under **System variables** (not the ones of a user), then restart the computer; every program on that computer can read it there, which is why it may only read this one repository. On Linux: a file only root can read, with `EnvironmentFile=`. If the variable is not there, the program asks the GitHub program (`gh`) in case that is signed in. The key never goes into the game, the source, a log or a chat.

## Why updates are safe

Every release has a note, `update.txt`, with the size and SHA-256 of each file, signed on the PC that makes the releases. The game checks the signature and the file before it changes anything. Whoever takes over this server or listens on the way can't hand out another program that way. What players send each other while they play is **not** encrypted.

## Is it working?

1. On this computer it says `room server on port 27540`, and with a release that has a note `offering version ...`.
2. In the game: Join a city, Room server, type the address. "None right now" means that it answers.
3. From outside the home network, for example with a laptop on a phone's hotspot: the same. If it only works at home, the port is not passed on, or the provider gives no public address.

Limits, so that one visitor can't take everything: 200 rooms, 5 rooms and 32 connections from one address, 12 wrong codes or passwords a minute, 8 downloads at a time (`src/Multi/RoomServer.cs`, at the top).

## For a Claude on this computer

> Set up the City Game room server on this computer. Read `server/README.md` first and keep to it. I give you the program file. Put it into a folder of its own, run it as a service under an account without special rights, on the TCP port I tell you, starting with the computer and again after a crash. Open that port in this computer's firewall only for this program, in all network profiles, since visitors come through a VPN. Don't change my router or my VPN settings. The password goes into `password.txt`: tell me when the file is there and I type it in myself. Never print it. At the end show me the first lines of its log, and tell me what is left for me to do.

## Building it

`dotnet publish server/CityRooms.csproj -c Release -r win-x64` (or `linux-x64`, `linux-arm64`, `osx-arm64`) gives one file. The test is `RoomTest` in the game's tests.
