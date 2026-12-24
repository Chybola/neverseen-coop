# Neverseen Co-op

![Neverseen Co-op](docs/banner.png)

An unofficial co-op mod for **Swords & Souls: Neverseen** (Windows, Steam version).

[Po polsku](#po-polsku)

Everyone makes their own hero. Gold, home, camp, town and map progress are shared. You can be in different places on the island and meet up for fights.

> **Early version.** It was tested with up to four copies of the game on one computer. A real Steam invitation between two accounts, and 3–4 real players, have not been tested yet.

| | |
|---|---|
| ![Two heroes in one fight](docs/fight.png) | ![The shared island](docs/town.png) |
| ![A duel between two players](docs/duel.png) | ![Helping a fallen friend up](docs/help-up.png) |
| ![Who did what in a fight](docs/result.png) | ![The party window](docs/party.png) |

## Features

- Play through **Steam invitations**, on a **LAN**, or over Radmin VPN / Hamachi. Up to 4 players.
- Each hero has their own stats, skills and items.
- Someone picks a fight, the others get an invitation: **Y** joins, **N** declines.
- Enemies get stronger with every extra player in the fight. The host can change how much.
- **Help a fallen friend up** (Y): once per fight, instead of your turn.
- **Reconnects by itself** for a minute when the connection breaks, and takes you back into a fight that is still running.
- After a fight you see who dealt the most damage and defeated the most enemies.
- **Duels** between two players, without potions and with nothing at stake but the win.
- **Chat** (F5): write a message, or pick a ready one such as "Come and fight!" that everyone reads in their own language.
- **Friends on the island**: their faces show which building they are in, and where they are on the map.
- **Training races**: the same training for 60 seconds, the longest combo wins.
- **Catching up**: whoever is behind the strongest hero of the party gets 10% more experience per level, up to 200%.
- **Gifts**: hand over potions, clovers, coupons and pet food from your backpack.
- **Training records** of the whole party, and a note when somebody beats yours.
- **F6** opens the co-op menu, with the settings for language and enemy strength.
- Co-op uses separate saves. Your solo saves stay untouched.
- In English, German, French, Spanish, Russian, Chinese and Polish. By itself the mod follows the language of the game, and speaks Polish on a Polish Windows. All languages except English and Polish are machine translations, corrections are welcome.

## Installation

1. Close the game.
2. Download the zip from [**Releases**](https://github.com/Chybola/neverseen-coop/releases/latest).
3. In Steam, right-click the game: **Manage > Browse local files**.
4. Extract everything from the zip into that folder, next to `Swords & Souls Neverseen.exe`.
5. Start the game through Steam. The title screen has a new **PLAY TOGETHER (CO-OP)** button.

Every player needs the game and the mod. Version 2.1 also plays together with 2.0, but only players with 2.1 have the new features. It does not play together with 1.x. For LAN games, allow the game in Windows Firewall (TCP 26950, UDP 26951).

To uninstall, delete `BepInEx`, `winhttp.dll`, `doorstop_config.ini` and the mod's text files from the game folder.

## Settings

Language and enemy strength are in the game: **F6 > SETTINGS**. In co-op the host's enemy strength counts for everyone.

Everything is also in `BepInEx\config\neverseen.coop.cfg`, which appears after the first start.

| Setting | Default | Meaning |
|---|---|---|
| `Jezyk` | `auto` | Language: `auto`, `en`, `de`, `fr`, `es`, `ru`, `zh` or `pl` |
| `ZycieWrogowNaGracza` | `100` | Extra enemy health per additional player, in percent |
| `SilaWrogowNaGracza` | `75` | Extra enemy damage per additional player, in percent |
| `MenuKey` | `F6` | Key that opens the co-op menu |
| `MessageKey` | `F5` | Key that opens the chat |
| `LookForUpdates` | `true` | Look for a newer version when the game starts |
| `Port` | `26950` | TCP port for LAN games |

## Looking for new versions

When the game starts, the mod asks GitHub for the number of the newest version. If there is a newer one, the title screen shows a button that opens the download page. The mod sends nothing about you or your game, and it never downloads anything by itself. You can switch this off in **F6 > SETTINGS**.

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

**Nowości w 2.1:** samo łączenie po zerwaniu połączenia, twarze kolegów nad budynkami i na mapie, pisany czat (F5), wyścigi na treningu, szybsze nadganianie poziomu, trochę trudniejsze walki, pięć nowych języków i przycisk do zgłaszania błędów.

> **Wczesna wersja.** Sprawdzona na najwyżej czterech kopiach gry na jednym komputerze. Prawdziwe zaproszenie Steam między dwoma kontami i gra w 3–4 osoby nie były jeszcze sprawdzone.

**Instalacja**

1. Zamknij grę.
2. Pobierz zip z działu [**Releases**](https://github.com/Chybola/neverseen-coop/releases/latest).
3. W Steamie kliknij grę prawym przyciskiem: **Zarządzaj > Przeglądaj pliki lokalne**.
4. Wypakuj całą zawartość zipa do tego folderu, obok `Swords & Souls Neverseen.exe`.
5. Włącz grę przez Steam. W menu głównym pojawi się przycisk **GRAJ RAZEM (CO-OP)**.

Każdy gracz potrzebuje gry i moda. Wersja 2.1 zagra też z 2.0, ale nowości mają tylko gracze z 2.1. Z 1.x się nie połączy. Przy starcie mod pyta GitHub o numer najnowszej wersji, wyłączysz to w **F6 > USTAWIENIA**. Dokładna instrukcja: [INSTRUKCJA CO-OP.txt](INSTRUKCJA%20CO-OP.txt).
