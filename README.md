# Neverseen Co-op

![Neverseen Co-op](docs/banner.png)

An unofficial co-op mod for **Swords & Souls: Neverseen** (Windows, Steam version).

[Po polsku](#po-polsku)

Everyone makes their own hero. Gold, home, camp, town and map progress are shared. You can be in different places on the island and meet up for fights.

> **Early version.** It was tested with up to four copies of the game on one computer. A real Steam invitation between two accounts, and 3–4 real players, have not been tested yet.

| | |
|---|---|
| ![Two heroes against the team boss](docs/team-boss.png) | ![The team strike](docs/team-strike.png) |
| ![Two heroes in one fight](docs/fight.png) | ![The shared island](docs/town.png) |
| ![The arena: team boss, 2 against 2 and tournament](docs/arena.png) | ![Watching a friend's fight](docs/watching.png) |
| ![Giving equipment to a friend](docs/equipment.png) | ![Emotes and titles](docs/emotes.png) |
| ![Picking the difficulty and the twists of a fight](docs/twists.png) | ![The card of a hero with badges](docs/card.png) |
| ![Pointing at a place on the map](docs/map.png) | ![A fishing contest](docs/contest.png) |
| ![A duel between two players](docs/duel.png) | ![Helping a fallen friend up](docs/help-up.png) |
| ![Who did what in a fight](docs/result.png) | ![The party window](docs/party.png) |
| ![Moving a hero between solo and co-op](docs/move-a-hero.png) | ![Team goals and the challenge of the day](docs/goals.png) |

## Features

- Play through **Steam invitations**, on a **LAN**, or over Radmin VPN / Hamachi. Up to 4 players.
- Each hero has their own stats, skills and items.
- **Move heroes between solo and co-op**, in both directions, alone or with the whole island. A copy is made, so nothing is lost.
- Someone picks a fight, the others get an invitation: **Y** joins, **N** declines.
- Enemies get stronger with every extra player in the fight. The host can change how much.
- **Difficulty**: pick NORMAL, HARD or NIGHTMARE for every fight. Harder enemies leave up to 2.5 times the loot.
- **Twists** for more loot: no potions, no helping up, fast enemies, healing enemies. Pick as many as you like.
- **Champions**: bigger, stronger enemies that leave three times as much gold and experience.
- **Team combo**: hit in turns with your friends for up to 30% more damage, until an enemy hits one of you.
- **Team strike**: hitting in turns fills a bar. When it is full, press **Y** and all heroes hit all enemies at once.
- **Team boss**: three bosses with lots of health, a blow that hits everybody, and rage below half of their health. Lots of gold and 30% of a level for each of you.
- **Fight speed**: x1.5 or x2, as fast as the slowest wish in the party.
- **Help a fallen friend up** (Y): once per fight, instead of your turn.
- **Reconnects by itself** for a minute when the connection breaks, and takes you back into a fight that is still running.
- After a fight you see who dealt the most damage, defeated the most enemies and blocked or dodged the most hits.
- **Duels** between two players, without potions and with nothing at stake but the win.
- **2 against 2** for four players, and a **tournament** for three or four: everybody fights everybody, and the winner gets half a level.
- **Watch a friend's fight** live when you are not part of it.
- **Chat** (F5): write a message, or pick a ready one such as "Come and fight!" that everyone reads in their own language. Six **emotes** appear above your hero, and in town beside your name.
- **Point at things**: the middle mouse button marks a place in town, on the map, or an enemy for everybody.
- **Friends on the island**: their faces show which building they are in, and where they are on the map. What they write appears in a bubble above them.
- **Team goals**: three at a time, for gold and experience. Whatever any of you does counts.
- **Challenge of the day**: the same for everybody, for gold and half a level.
- **Hero cards, badges and titles**: 45 badges to earn, saved with your hero. A silver badge brings a title to show beside your name. The card of a friend also takes you to where they are.
- **Training races**: the same training for 60 seconds, the longest combo wins. **Fishing contests**: 120 seconds at a lake, the most fish win.
- **Training together**: 15% more experience for every friend who is in the training camp too.
- **Catching up**: whoever is behind the strongest hero of the party gets 10% more experience per level, up to 200%.
- **Gifts**: hand over potions, clovers, coupons, pet food and equipment that you do not wear.
- **Votes on big purchases**: whoever wants to spend at least half of the shared gold needs the party's yes. The host can switch this off.
- **Records** of the whole party, in training and in the endless fights with 2, 3 and 4 players.
- **F6** opens the co-op menu, with goals, records, a journal of what happened, and the settings.
- Co-op uses separate saves, with a copy of every hero for each of the last 5 days. Your solo saves stay untouched.
- In English, German, French, Spanish, Russian, Chinese and Polish. By itself the mod follows the language of the game, and speaks Polish on a Polish Windows. All languages except English and Polish are machine translations, corrections are welcome.

## Installation

1. Close the game.
2. Download the zip from [**Releases**](https://github.com/Chybola/neverseen-coop/releases/latest).
3. In Steam, right-click the game: **Manage > Browse local files**.
4. Extract everything from the zip into that folder, next to `Swords & Souls Neverseen.exe`.
5. Start the game through Steam. The title screen has a new **PLAY TOGETHER (CO-OP)** button.

Every player needs the game and the mod. Version 4.0 also plays together with 2.0, 2.1 and 3.0, but the new features need 4.0 on both sides. It does not play together with 1.x. For LAN games, allow the game in Windows Firewall (TCP 26950, UDP 26951).

To uninstall, delete `BepInEx`, `winhttp.dll`, `doorstop_config.ini` and the mod's text files from the game folder.

## Moving a hero between solo and co-op

1. Host or join a co-op game.
2. On the title screen, click **MOVE A HERO: SOLO / CO-OP** below the save slots.
3. Pick **FROM SOLO TO CO-OP** or **FROM CO-OP TO SOLO**, and then the hero:
   - **HERO ONLY**: level, stats, skills, items and pets, on a new island.
   - **WITH ISLAND**: also the gold, home, camp, town and map. Guests can bring only the hero to co-op, because the island and the gold are the host's.
4. The hero appears in the first free slot on the other side.

A copy is made, so the hero also stays where they were. No other hero is ever replaced; when all four slots are taken, delete one first.

## Settings

Everything important is in the game: **F6 > SETTINGS**. In co-op the host's enemy strength counts for everyone.

Everything is also in `BepInEx\config\neverseen.coop.cfg`, which appears after the first start.

| Setting | Default | Meaning |
|---|---|---|
| `Jezyk` | `auto` | Language: `auto`, `en`, `de`, `fr`, `es`, `ru`, `zh` or `pl` |
| `ZycieWrogowNaGracza` | `100` | Extra enemy health per additional player, in percent |
| `SilaWrogowNaGracza` | `75` | Extra enemy damage per additional player, in percent |
| `MenuKey` | `F6` | Key that opens the co-op menu |
| `MessageKey` | `F5` | Key that opens the chat |
| `AutoAccept` | `false` | Join fights without asking |
| `ShowFaces` | `true` | Faces of friends in town and on the map |
| `ShowBubbles` | `true` | Messages in bubbles over the heroes |
| `ShowGoals` | `true` | Team goals below the list of players |
| `Sounds` | `true` | Sounds of the mod for invitations and messages |
| `FlashTaskbar` | `true` | The game blinks in the task bar when somebody needs you |
| `LookForUpdates` | `true` | Look for a newer version when the game starts |
| `Port` | `26950` | TCP port for LAN games |

## Looking for new versions

When the game starts, the mod asks GitHub for the number of the newest version. If there is a newer one, the title screen shows a button that opens the download page. The mod sends nothing about you or your game, and it never downloads anything by itself. You can switch this off in **F6 > SETTINGS**.

## Getting an older save back

The first co-op game of a day copies every co-op hero to `%USERPROFILE%\AppData\LocalLow\SoulGame\Swords _ Souls Neverseen\coop\backups`. To get one back, close the game and copy for example `slot0-2026-12-24` over the file `slot0` in the folder `coop`. `slot0` is the first save slot.

## Known problems

- The game rarely closes by itself while starting, before the menu appears. Start it again. The cause is not known.
- Found something else? Click **F6 > SETTINGS > REPORT A PROBLEM**. It shows the log file of this game and opens the page for reports. Add the file to your report; nothing is sent by itself. The mod keeps the logs of the last 5 games in `BepInEx\NeverseenCoop-logs`, without your Windows user name and network addresses.

## Building

You need the game with BepInEx 5 in it (the release zip has it) and a .NET SDK, 6.0 or newer.

```powershell
.\build.ps1 -GameDir "C:\Program Files (x86)\Steam\steamapps\common\Swords & Souls Neverseen"
```

The result is `bin\NeverseenCoop.dll`.

## Credits

- The mod's code and texts were written with an AI tool, [Claude Code](https://claude.com/claude-code).
- It runs on [BepInEx](https://github.com/BepInEx/BepInEx). Licences of everything in the zip: [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
- Swords & Souls: Neverseen is made by SoulGame. This mod is not made, approved or supported by them, and it contains no files of the game.

---

## Po polsku

Nieoficjalny mod co-op do **Swords & Souls: Neverseen** (Windows, wersja ze Steama).

Każdy tworzy własnego bohatera. Złoto, dom, obóz, miasteczko i postęp na mapie są wspólne. Możecie być w różnych miejscach na wyspie i spotykać się na walkach.

**Nowości w 4.0:** boss drużynowy, supercios całej drużyny, utrudnienia za lepsze łupy, walki 2 na 2, turniej, oglądanie walki kolegi na żywo, przenoszenie postaci między solo i co-opem w obie strony, dawanie ekwipunku, głosowanie nad dużymi wydatkami, wyzwanie dnia, emotki, tytuły za odznaki i rekordy w walkach bez końca.

**Nowości w 3.0:** trudność walki do wyboru (z lepszymi łupami), herszci, combo drużyny, szybsze walki (x1,5 i x2), wskazywanie miejsc i wrogów środkowym przyciskiem myszy, dymki z wiadomościami, cele drużyny, odznaki i karty bohaterów, zawody wędkarskie, premia za wspólny trening, dziennik, więcej ustawień i lżejszy mod.

> **Wczesna wersja.** Sprawdzona na najwyżej czterech kopiach gry na jednym komputerze. Prawdziwe zaproszenie Steam między dwoma kontami i gra w 3–4 osoby nie były jeszcze sprawdzone.

**Instalacja**

1. Zamknij grę.
2. Pobierz zip z działu [**Releases**](https://github.com/Chybola/neverseen-coop/releases/latest).
3. W Steamie kliknij grę prawym przyciskiem: **Zarządzaj > Przeglądaj pliki lokalne**.
4. Wypakuj całą zawartość zipa do tego folderu, obok `Swords & Souls Neverseen.exe`.
5. Włącz grę przez Steam. W menu głównym pojawi się przycisk **GRAJ RAZEM (CO-OP)**.

Każdy gracz potrzebuje gry i moda. Wersja 4.0 zagra też z 2.0, 2.1 i 3.0, ale nowości działają tylko między graczami, którzy mają 4.0. Z 1.x się nie połączy. Przy starcie mod pyta GitHub o numer najnowszej wersji, wyłączysz to w **F6 > USTAWIENIA**. Dokładna instrukcja: [INSTRUKCJA CO-OP.txt](INSTRUKCJA%20CO-OP.txt).
