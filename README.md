# Neverseen Co-op

![Neverseen Co-op](docs/banner.png)

An unofficial co-op mod for **Swords & Souls: Neverseen** (Windows, Steam version).

[Po polsku](#po-polsku)

Everyone makes their own hero. Gold, home, camp, town and map progress are shared. You can be in different places on the island and meet up for fights.

> **Early version.** It was tested with two copies of the game on one computer. A real Steam invitation between two accounts, and 3–4 real players, have not been tested yet.

| | |
|---|---|
| ![Two heroes in one fight](docs/fight.png) | ![The shared island](docs/town.png) |
| ![An invitation to a fight](docs/invitation.png) | ![Hosting or joining a game](docs/play-together.png) |

The pictures show version 1.0. Since 1.1 the menu is on F6, and F7 / F8 answer an invitation.

## Features

- Play through **Steam invitations**, on a **LAN**, or over Radmin VPN / Hamachi. Up to 4 players.
- Each hero has their own stats, skills and items.
- Someone picks a fight, the others get an invitation: **F7** joins, **F8** declines.
- Enemies get stronger with every extra player in the fight. The host can change how much.
- **F6** opens the co-op menu, with the settings for language and enemy strength.
- Co-op uses separate saves. Your solo saves stay untouched.
- Polish on a Polish Windows, English everywhere else.

## Installation

1. Close the game.
2. Download the zip from [**Releases**](https://github.com/Chybola/neverseen-coop/releases/latest).
3. In Steam, right-click the game: **Manage > Browse local files**.
4. Extract everything from the zip into that folder, next to `Swords & Souls Neverseen.exe`.
5. Start the game through Steam. The title screen has a new **PLAY TOGETHER (CO-OP)** button.

Every player needs the game and the mod. For LAN games, allow the game in Windows Firewall (TCP 26950, UDP 26951).

To uninstall, delete `BepInEx`, `winhttp.dll`, `doorstop_config.ini` and the mod's text files from the game folder.

## Settings

Language and enemy strength are in the game: **F6 > SETTINGS**. In co-op the host's enemy strength counts for everyone.

Everything is also in `BepInEx\config\neverseen.coop.cfg`, which appears after the first start.

| Setting | Default | Meaning |
|---|---|---|
| `Jezyk` | `auto` | Language: `auto`, `pl` or `en` |
| `ZycieWrogowNaGracza` | `100` | Extra enemy health per additional player, in percent |
| `SilaWrogowNaGracza` | `20` | Extra enemy damage per additional player, in percent |
| `MenuKey` | `F6` | Key that opens the co-op menu |
| `Port` | `26950` | TCP port for LAN games |

## Known problems

- The game rarely closes by itself while starting, before the menu appears. Start it again. The cause is not known.
- Found something else? Open an issue and attach `BepInEx\LogOutput.log` from the game folder.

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

> **Wczesna wersja.** Sprawdzona na dwóch kopiach gry na jednym komputerze. Prawdziwe zaproszenie Steam między dwoma kontami i gra w 3–4 osoby nie były jeszcze sprawdzone.

**Instalacja**

1. Zamknij grę.
2. Pobierz zip z działu [**Releases**](https://github.com/Chybola/neverseen-coop/releases/latest).
3. W Steamie kliknij grę prawym przyciskiem: **Zarządzaj > Przeglądaj pliki lokalne**.
4. Wypakuj całą zawartość zipa do tego folderu, obok `Swords & Souls Neverseen.exe`.
5. Włącz grę przez Steam. W menu głównym pojawi się przycisk **GRAJ RAZEM (CO-OP)**.

Każdy gracz potrzebuje gry i moda. Dokładna instrukcja: [INSTRUKCJA CO-OP.txt](INSTRUKCJA%20CO-OP.txt).
