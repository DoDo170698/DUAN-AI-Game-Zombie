<p align="center">
  <img src="docs/images/bia-en.jpg" alt="Dead Way Out. The street is listening. First-person co-op zombies for 1 to 6 players">
</p>

<p align="center"><a href="README.md">Tiếng Việt</a> · <b>English</b></p>

<p align="center">
  <a href="https://github.com/DoDo170698/Game-MoDuongMau/releases/download/v0.7.0/DeadWayOut-0.7.0-Windows.zip"><img src="docs/images/tai-windows-en.png" width="300" alt="Download for Windows"></a>
  &nbsp;
  <a href="https://github.com/DoDo170698/Game-MoDuongMau/releases/download/v0.7.0/DeadWayOut-0.7.0-macOS.zip"><img src="docs/images/tai-macos-en.png" width="300" alt="Download for macOS"></a>
</p>

<p align="center">
  Version 0.7.0 · <a href="#download-and-install">How to install</a> · <a href="https://github.com/DoDo170698/Game-MoDuongMau/releases/download/v0.7.0/trailer-en.mp4">Trailer, 72 seconds</a> · <a href="docs/HOW-TO-PLAY.md">How to play</a>
</p>

# Dead Way Out

The power is out, the shutters are down, and the last bus leaves tonight. The dead follow noise, and everything you need to do to get out makes noise.

**Dead Way Out** (Vietnamese title: Mở Đường Máu) is a first-person co-op zombie shooter set in a present-day Vietnamese neighborhood. Six survivors cross four stages in one night to catch the bus. Play alone with five bots, or with up to five friends.

<p align="center"><img src="docs/images/trong-game.webp" width="800" alt="A few seconds of the game: aiming down an alley, the horde in the karaoke house and the parking lot, the boss Bầu Sô and his speakers, a Live Wire charging up"></p>

<table>
  <tr><td><b>Genre</b></td><td>Co-op shooter, roguelite: roads, supplies and cards change from run to run</td></tr>
  <tr><td><b>Players</b></td><td>1 to 6. There are always six survivors, and bots play whoever is missing</td></tr>
  <tr><td><b>One run</b></td><td>4 stages, about 20 to 30 minutes. A quick match takes about 8</td></tr>
  <tr><td><b>Platforms</b></td><td>Windows 10 and 11 · macOS 12 or later, Apple silicon or Intel</td></tr>
  <tr><td><b>Languages</b></td><td>Menus and subtitles in English and Vietnamese. The characters speak Vietnamese</td></tr>
  <tr><td><b>Controls</b></td><td>Keyboard and mouse, or a gamepad</td></tr>
  <tr><td><b>Network</b></td><td>None needed to play alone. Co-op with a room code, from the same house or anywhere else</td></tr>
  <tr><td><b>In-game purchases</b></td><td>None</td></tr>
</table>

## Download and install

| Your computer | File | Size |
|---|---|---|
| Windows 10, 11 (64-bit) | [DeadWayOut-0.7.0-Windows.zip](https://github.com/DoDo170698/Game-MoDuongMau/releases/download/v0.7.0/DeadWayOut-0.7.0-Windows.zip) | 1.92 GB |
| macOS 12 or later (Apple silicon and Intel) | [DeadWayOut-0.7.0-macOS.zip](https://github.com/DoDo170698/Game-MoDuongMau/releases/download/v0.7.0/DeadWayOut-0.7.0-macOS.zip) | 1.94 GB |

The [Releases](https://github.com/DoDo170698/Game-MoDuongMau/releases) page has the newest version, both trailers and the list of changes.

### Windows

1. Download the Windows file above.
2. Right-click the zip and choose **Extract All**. Don't start the game from inside the zip.
3. Open the new folder `DeadWayOut-0.7.0` and run **DeadWayOut.exe**.
4. If Windows says it protected your PC, click **More info**, then **Run anyway**. The game has no paid code signature, so Windows doesn't know it yet.

### macOS

1. Download the macOS file above and double-click it to unpack it.
2. Drag **DeadWayOut** into **Applications**.
3. Double-click it. The game isn't registered with Apple, so macOS blocks it the first time. Click **Done**, not **Move to Trash**.

   <img src="docs/images/macos-lan-dau.png" width="230" alt="The macOS dialog: DeadWayOut Not Opened, with the buttons Move to Trash and Done">

4. Open **System Settings › Privacy & Security**, scroll down to **Security**, click **Open Anyway** and enter your password. From then on a double-click is enough.

   <img src="docs/images/macos-van-mo.png" width="520" alt="The Security section of System Settings: DeadWayOut was blocked to protect your Mac, and the Open Anyway button">

   On macOS 14 and earlier there's a shorter way: **Control-click** the game, choose **Open**, then click **Open** again.

No **Open Anyway** button, or macOS says the game is damaged? Open **Terminal**, paste this line, press Enter and open the game again:

```
xattr -dr com.apple.quarantine /Applications/DeadWayOut.app
```

macOS also asks about the **microphone** when you turn it on in the game, and about your **local network** when you play with friends. Say no to both and you can still play alone.

**Please note:** the macOS version is built from the same source as the Windows one, but it hasn't been played on a real Mac yet. If something breaks, please [report it](#questions) with the log file.

### Updating, moving your progress, uninstalling

| | Windows | macOS |
|---|---|---|
| Settings, profile, saved run and pictures are in | The folder of `DeadWayOut.exe` | `~/Library/Application Support/Dead Way Out` |
| New version | Unpack it into a new folder, then copy `settings.json`, `profile.json`, `run*.json` and the `Anh` folder over | Drag the new version over the old one |
| Uninstall | Delete the game's folder | Delete DeadWayOut from Applications, then the folder in the first row |

<details>
<summary>Check that a download is intact (SHA-256)</summary>

| File | SHA-256 |
|---|---|
| Windows | `828ef6efaa2531c54bd17d0a8bdd89e7e805eba927a0bed1d1f96c9a023960a5` |
| macOS | `3baeaa5822276da4955309ae66f090ec099e159a8fc833738584ec56c7eaaff5` |

Windows, in Command Prompt: `certutil -hashfile DeadWayOut-0.7.0-Windows.zip SHA256`

macOS, in Terminal: `shasum -a 256 DeadWayOut-0.7.0-macOS.zip`

</details>

## System requirements

| | Windows | macOS |
|---|---|---|
| System | Windows 10 or 11, 64-bit | macOS 12 Monterey or later |
| Processor | Intel Core i5-11400F or equivalent | Apple silicon (M1 or later) or Intel |
| Memory | 16 GB RAM | 16 GB RAM |
| Graphics | GeForce GTX 1660 SUPER 6 GB or equivalent, DirectX 12 | Metal support |
| Storage | 5 GB, SSD recommended | 5 GB |

Measured on a GTX 1660 SUPER at 1920×1080, High, with 150 zombies around you: 85 to 115 frames per second on average depending on the scene, 49 to 66 in the heaviest moments. On a slower machine, lower **Graphics** in Settings. The macOS column is an estimate; the speed hasn't been measured on a player's Mac yet.

## Noise is the rule

<p align="center"><img src="docs/images/hem.jpg" width="800" alt="Through the player's eyes: shooting at zombies in an alley under the street lamps"></p>

- Hold a switch to open a gate, and the whole street turns your way. Pick your spot first.
- Gunshots carry the farthest, sprinting is twice as loud as walking, and crouch-walking is silent. Blow your whistle to pull zombies away from a friend.
- **Zombies can hear your microphone** (optional, off by default). They hear a whisper from 8 m, normal talking from 16 m and shouting from 28 m.
- Voice chat fades with distance too: clear up close, faint from down the street. If you're dead you talk over the radio, and zombies don't hear that.
- No microphone? Hold **Q** and pick one of eight phrases. Bots nearby act on three of them, and zombies right next to you hear them too.

## Six survivors

<p align="center"><img src="docs/images/giu-cong.jpg" width="800" alt="The mechanic, the guard, the nurse and the doctor holding a corner of the alley"></p>

<table>
  <tr>
    <td align="center"><img src="docs/images/nguoi-tam.jpg" width="104" alt="Tâm"><br><b>Tâm</b><br>Worker</td>
    <td align="center"><img src="docs/images/nguoi-hanh.jpg" width="104" alt="Hạnh"><br><b>Hạnh</b><br>Nurse</td>
    <td align="center"><img src="docs/images/nguoi-khoa.jpg" width="104" alt="Khoa"><br><b>Khoa</b><br>Doctor</td>
    <td align="center"><img src="docs/images/nguoi-bay.jpg" width="104" alt="Bảy"><br><b>Bảy</b><br>Guard</td>
    <td align="center"><img src="docs/images/nguoi-linh.jpg" width="104" alt="Linh"><br><b>Linh</b><br>Vendor</td>
    <td align="center"><img src="docs/images/nguoi-vinh.jpg" width="104" alt="Vinh"><br><b>Vinh</b><br>Mechanic</td>
  </tr>
</table>

Every job comes with a card of its own, and you keep it even if you die. Win a run in a job to unlock its second card.

| Job | Card from the start | Card you win |
|---|---|---|
| Worker | **Domino**: a zombie you shove staggers every other one it bumps into | **Pass the Mag**: reload fast next to a teammate |
| Nurse | **Not a Breath**: crouch still and zombies farther away can't see you | **Back to Back**: a teammate behind you blocks a hit from the rear |
| Doctor | **Take the Hit**: take half of a hit for the teammate next to you | **Hot Blood**: headshots cost no ammo while your health is low |
| Guard | **Leave It to Me**: special zombies you kill drop ammo | **Searchlight**: a lamp that slows special zombies |
| Vendor | **Golden Voice**: whistle and the zombies around you come after you | **Pot Lid Toss**: throw a ringing pot lid to lure zombies away |
| Mechanic | **Locksmith**: open gates and call for rescue faster | **Last Five**: body hits with the last five rounds count as headshots |

## Guns lie along the way. Go and find them

<p align="center"><img src="docs/images/do-nhat.jpg" width="800" alt="Guns laid out on a tarp near the start"></p>

Everyone starts with a pistol and a machete. Good guns are laid out on a tarp near the start, and more are scattered through every area, different on every run. The bots let you choose first and take what is left. Press **E** to swap. Your old gun stays right there, so you can always swap back.

| You find | Good for |
|---|---|
| **Rifle**, **Carbine** | Any range. The carbine kicks less and hits a little softer |
| **SMG** | A crowd close by |
| **Shotgun**, **Sawed-off** | Arm's length. The sawed-off hits harder, but past ten steps it does next to nothing |
| **Sniper rifle** | It has a scope, and one bullet goes through a whole line |
| **Machine gun** | 100 rounds to hold a gate. Heavy, and slow to reload |
| **Launcher** | Blows up a whole pack, one shell at a time |
| **Crossbow** | Almost silent, for taking them out one by one |
| **Axe** | One blow, one zombie, no ammo |
| **Revolver** | Replaces your pistol: six rounds that all hurt |
| **Incendiary**, **explosive** and **piercing rounds** | They go into the gun you're using. When they run out, it's back to normal ammo |
| **Grenade**, **Molotov**, **Firecrackers** | Hold **G** to aim, let go to throw. Firecrackers don't hurt anyone, they lure zombies away |
| **Armor vest**, **Energy drink**, **Silencer** | Takes half of every hit. Heals you and makes you faster. Makes your gun much quieter |

## Know what you're shooting

Ordinary zombies: aim for the head. These six each need something else:

<table>
  <tr>
    <td width="50%"><img src="docs/images/non-bao-hiem-en.jpg" alt="Helmethead"><br><b>Helmethead.</b> Shrugs off headshots. Shove the helmet off first, then shoot.</td>
    <td width="50%"><img src="docs/images/keo-keo-en.jpg" alt="Taffy Man"><br><b>Taffy Man.</b> You hear his speaker from far away. Shoot it out and the horde around him is stunned for 3 seconds.</td>
  </tr>
  <tr>
    <td><img src="docs/images/ma-no-canh-en.jpg" alt="Mannequin"><br><b>Mannequin.</b> Stands still while someone is looking at it. One of you watches, another cracks the shell with a shove, then shoot.</td>
    <td><img src="docs/images/ong-gac-en.jpg" alt="Watchman"><br><b>Watchman.</b> Sweeps the lot with his flashlight. Sneak around him, or drop him before he's done blowing his whistle.</td>
  </tr>
  <tr>
    <td><img src="docs/images/cau-dien-en.jpg" alt="Live Wire"><br><b>Live Wire.</b> Stops, charges up and lets go, and the current jumps from one of you to the next. Spread out, or shove him before he fires.</td>
    <td><img src="docs/images/ganh-en.jpg" alt="Shoulder Pole"><br><b>Shoulder Pole.</b> One sweep of her pole throws back everyone near her. Break both baskets first.</td>
  </tr>
</table>

### The boss: Bầu Sô

<p align="center"><img src="docs/images/bau-so-en.jpg" width="800" alt="The boss Bầu Sô pulling his fairground speakers"></p>

A fairground showman, blind, who hunts by sound. Make noise to lure him into a ring of lights, have someone throw the breaker to short out his speakers, then everybody shoots them. Break all three and the bus arrives. You have 30 seconds to get the team into the rescue zone.

<p align="center"><img src="docs/images/san-dau.jpg" width="800" alt="Fighting Bầu Sô at the bus station"></p>

## A different way every night

<p align="center"><img src="docs/images/duong-en.jpg" width="800" alt="Two cardboard signs on the safe room counter: Heavy Rain and Traffic Jam"></p>

Go from safe room to safe room through **Crooked Alley, Market Yard, Boarding Row, Food Street, Bike Parking and Alley Karaoke**, and finally the **Bus Station**. Each stage before the station joins two of these places, in one of ten ways. Cover, supplies and special zombies change from run to run.

**Alley Karaoke** is all indoors: a three-metre corridor with two turns, and eight rooms still as they were on the last night. A birthday left halfway, a class reunion, a gilded V.I.P. room, and one where somebody held out and wrote "DON'T OPEN, IT CAN HEAR" on the wall. Switch on the loudspeakers of a room and the zombies go there, long enough for the team to slip past the other way.

From stage 2 on, the team votes for one of two roads. Each sign says what gets harder and what you earn:

| Road | What's harder | What you get |
|---|---|---|
| **Familiar Road** | Nothing unusual | 1 extra ammo box |
| **Crowded** | 15% bigger hordes | 1 extra redraw |
| **Dead Quiet** | Expect the Watchman, and noise carries 30% farther | 2 extra medkits, hordes 35% smaller |
| **Heavy Rain** | Hard to hear zombies coming, and a Live Wire reaches half as far again | Noise carries only 60% as far |
| **Traffic Jam** | Tight gaps and blind corners | 2 extra ammo boxes on the vehicles |
| **Blackout** | No street lights, only flashlights. Zombies see no farther than 15 m either | The next team card is Rare or better |

<table>
  <tr>
    <td width="50%"><img src="docs/images/karaoke.jpg" alt="The karaoke corridor in purple light, the team holding back a horde"></td>
    <td width="50%"><img src="docs/images/cup-dien.jpg" alt="An alley without power, with Shoulder Pole walking up behind the team"></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/mua.jpg" alt="A Live Wire charging up in the rain"></td>
    <td width="50%"><img src="docs/images/bai-giu-xe.jpg" alt="The team running through the gate of the bike parking lot at night"></td>
  </tr>
  <tr>
    <td><img src="docs/images/sau-nguoi.jpg" alt="Six survivors in a safe room"></td>
    <td><img src="docs/images/xe-toi.jpg" alt="The last bus pulling into the station"></td>
  </tr>
</table>

## Every card has a price

<p align="center"><img src="docs/images/nghe-en.jpg" width="800" alt="Picking a job, with the Domino card"></p>

24 upgrade cards, for you or for the whole team. Each one takes something away and says what:

- **Rush Job** (team): gates open twice as fast, but the hordes they call are 30% bigger.
- **Not Done Yet**: keep your primary weapon while you're down, but reviving you takes 6 seconds.
- **Bait Speaker** (team): zombies follow the speaker for 12 seconds, but the next wave is 20% bigger.

You start with 11 cards, and the other 13 unlock through challenges. No permanent stat upgrades, no currency.

## Ways to play

| Mode | What it is |
|---|---|
| **Full Run** | 4 stages with the boss at the end. Three kinds of night: Night Stroll (easy), Regular Night, All-Nighter (unlocks after a win on Regular Night) |
| **Quick Match** | One map, the Bus Station, with the boss at the end |
| **Daily Run** | The same run and the same job for everyone that day, one scored attempt. Solo with five bots |
| **Play with friends** | A room for 2 to 6 players. Join halfway and you take over a bot; leave, and a bot takes over for you |

If you die, you can play on as a surviving bot. You're back at the next safe room, minus your newest card.

## How to play

Pick **Full Run**, press **Enter** for a Night Stroll, pick a job, then follow the objective at the top of the screen.

| Key | What it does | | Key | What it does |
|---|---|---|---|---|
| **W A S D** | Move | | **E** (press) | Pick up, open the locker, vote for a road |
| **Shift** / **Ctrl** / **Space** | Sprint / crouch / jump | | **E** (hold) | Revive, open a gate, throw a breaker |
| **Left** / **right click** | Shoot / aim (click again to stop) | | **4** (hold) | Heal yourself |
| **R** | Reload | | **Tab** | Your cards |
| **1** / **2** | Main weapon / sidearm | | **Q** (hold) | Quick phrases |
| **F** | Shove zombies back | | **T** | Whistle |
| **G** (hold, let go) | Throw a grenade, Molotov or firecrackers | | **Middle click** | Mark a target for the team |
| **V** (hold) | Talk | | **Esc** | Pause, Settings |

Change keys in **Settings › Controls**. Got a gamepad? Plug it in, and the text on screen switches to its buttons. The keys are the same on a Mac, with **Control** to crouch.

Five things to remember:

1. Aim for the head. With the rifle one headshot is usually enough. Body shots take three.
2. Surrounded? Shove first with **F**, then shoot.
3. Pick your friends up: get close and hold **E** for 4 seconds. The first time someone goes down you have 40 seconds, and less every time after that.
4. Zombies don't hear you crouch-walking.
5. Dead doesn't mean done: wait 15 seconds, then press **E** to play on as a bot.

The full guide: [How to play](docs/HOW-TO-PLAY.md).

## Playing with friends

1. Everyone downloads **the same version**.
2. One of you picks **Play with friends › Create a room**. If your computer asks about the network, choose **Allow**.
3. The lobby shows a code of 8 characters, like `K7XM-4QPT`. Hit **Copy code** and send it to your friends.
4. They pick **Play with friends**, hit **Paste**, then **Join**. People on the same network also see the room in the list and can double-click it.
5. Everyone picks a job and hits **Ready**. The host hits **Start**.

You don't need a VPN, an account or an open port on your router. If the host leaves or drops out, somebody else becomes the host of the same room with the same code, and the team starts the stage over.

The connection goes straight from one computer to the other and is encrypted. The host and whoever joins can see each other's IP address, and anyone with the code can join, so only send it to people you know.

Windows and Mac players are meant to share a room, but that pair hasn't been tried yet.

## Easier to see, hear and dodge

Sound captions with an arrow for the direction, subtitles that name the speaker, longer warnings before big hits, less gore, fewer flashes, less screen shake, aim assist for gamepads. None of it costs you points or unlocks.

## Questions

<details>
<summary>The game stutters, or my computer gets hot</summary>

Open **Settings** and lower **Graphics** by one step. On the first start the game picks a level for your graphics card.

</details>

<details>
<summary>The game is in Vietnamese</summary>

Hit the **English** button in the bottom right corner of the main menu, or change it in the first row of **Settings**.

</details>

<details>
<summary>My friends don't see my room</summary>

- Everyone needs the same version of the game.
- You join by code and read **Can't find this room**: check the code. The host has to switch on **Friends elsewhere join with a code** before creating the room.
- You read **Your PCs can't connect**: the two routers block each other, which happens in offices, schools and on some mobile networks. Let somebody else host, try another network, or share a VPN.
- Windows: let `DeadWayOut.exe` through the firewall on private networks.
- macOS: switch Dead Way Out on in **System Settings › Privacy & Security › Local Network**.

</details>

<details>
<summary>Zombies don't hear my microphone</summary>

- It's off by default. Turn it on in **Settings** under **Zombies hear you**, then drag **Threshold** above the noise in your room.
- Your computer may be blocking it: allow the game under Microphone in the privacy settings of Windows or macOS.

</details>

<details>
<summary>Does the game record me or send data anywhere?</summary>

There are no accounts, ads or statistics, and nothing is recorded. When you play alone, the game contacts nobody.

When you create a room for friends elsewhere, or enter a room code, two computers have to find each other. The game asks servers of Cloudflare and Google for your Internet address and sends encrypted invitations through the service ntfy.sh. These services see your IP address, as every website you open does, but they can't read the invitation and don't learn your name. If you don't want that, switch off **Friends elsewhere join with a code** before you create a room.

Your voice only leaves your computer when you're in a room with other people and have switched on **Teammates hear your voice** yourself.

</details>

<details>
<summary>How do I report a bug?</summary>

Say where you were and what you had just done, and add the run code from the results screen if there is one. Attach the log:

- Windows: `%USERPROFILE%\AppData\LocalLow\DeadWayOut\Dead Way Out\Player.log`
- macOS: `~/Library/Logs/DeadWayOut/Dead Way Out/Player.log`

</details>

## Where it stands

On Windows, version 0.7.0 can be played from start to finish, alone or together. Known gaps: the macOS version hasn't been played on a real Mac yet, gamepads haven't been tried with real hardware yet, and room codes haven't been tried between two real homes yet.

## For developers

Built with Unity 6000.6.6f1, URP and C#. How to open the project, build the Windows and macOS versions and run the tests: [docs/PHAT-TRIEN.md](docs/PHAT-TRIEN.md) (in Vietnamese). The design documents are in [docs/team](docs/team).

## Credits and licences

- Third-party models, textures, sounds and fonts, with their authors and licences: [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md). In the game they're under **Credits**, and the full licence texts are in the `Licenses` folder that comes with it.
- Use of AI: the Vietnamese voices were generated before release with a text-to-speech model (Supertonic 3) using its built-in voices; nobody's voice was cloned. The text, the music, some sounds, models and textures, and the code were made with the help of an AI assistant. Three pictures on the karaoke screens came from an image generator (Z-Image-Turbo). Nothing is generated while you play.
- Some licences still have to be confirmed, so please don't repost the game or its assets anywhere else.
