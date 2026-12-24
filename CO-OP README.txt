NEVERSEEN CO-OP 3.1.0
Co-op mod for Swords & Souls: Neverseen (Windows, Steam version)


INSTALLATION

1. Close the game.
2. In Steam, right-click the game: Manage > Browse local files.
   This opens the folder with "Swords & Souls Neverseen.exe".
3. Extract EVERYTHING from the zip into that folder.
   Next to the .exe you should now have: the BepInEx folder, winhttp.dll
   and doorstop_config.ini.
4. Start the game through Steam as usual. The first start takes a bit longer.
5. The title screen now has a "PLAY TOGETHER (CO-OP)" button.

Every player needs the game and the mod. Version 3.1 also plays together with
2.0, 2.1 and 3.0. The features of 3.0, such as difficulty and team goals, need
at least 3.0 for everyone. It does not play together with 1.x.
When you update, replace all files.


PLAYING THROUGH STEAM

Host:   PLAY TOGETHER > ON STEAM > invite a friend from the list.
Friend: has the game running and accepts the invitation in Steam.


PLAYING ON A LAN (Radmin VPN and Hamachi work too)

Host:   PLAY TOGETHER > ON THE LAN. If Windows Firewall asks, allow it.
Friend: PLAY TOGETHER > the game shows up in the list, or type the host's IP.
Ports:  TCP 26950 and UDP 26951.


HOW IT WORKS

- Everyone picks a save slot and creates their own hero with their own stats,
  skills and items.
- Shared: gold, home, camp, town and progress on the map.
- You can be in different places on the island.
- When someone picks a fight on the map, the others get an invitation:
  Y joins, N declines.
- The more players in a fight, the stronger the enemies.
- F6 opens the co-op menu. SETTINGS there has the language, the enemy strength
  and switches for faces, bubbles, goals and sounds. In co-op the host's enemy
  strength counts for everyone.
- Co-op uses separate saves. Your normal saves stay untouched.


BRINGING A HERO FROM YOUR SOLO GAME

1. Host or join a co-op game.
2. On the title screen, click BRING A HERO FROM SOLO below the save slots.
3. HERO ONLY: level, stats, skills, items and pets, on a new island.
   WITH ISLAND (only for the host): also your gold, home, camp, town and map.
   Guests bring the hero only, because the island and the gold are the host's.
4. The hero appears in the first free co-op slot. Click it to start.
Co-op gets a copy. Your solo game stays as it is, and what you do in co-op does
not go back to it. When all four co-op slots are taken, delete a hero first.


IN A FIGHT

- When a friend has fallen, Y helps them up. Everyone can do that once per
  fight, and it takes their turn.
- Whoever starts the fight can pick HARD or NIGHTMARE while the others are
  answering. Enemies get stronger and leave more loot. Everybody who comes
  along needs version 3.0.
- A CHAMPION is bigger and stronger, and leaves three times as much.
- Team combo: hit in turns. Every hit by a different hero than the last one
  adds 5% damage, up to 30%. It ends when an enemy hits one of you, so block
  and dodge.
- SPEED on the right makes the fight faster. It runs as fast as the slowest
  wish in the party.
- The middle mouse button points at an enemy, for everybody to see.
- After a fight you see who dealt the most damage, who defeated the most
  enemies, and who blocked and dodged the most hits.
- Lost the connection? The game tries to connect again for a minute.
  If the fight is still going on, Y takes you back into it. The same works
  after the game closed, once you have joined again.


TOGETHER ON THE ISLAND

- F5 opens the chat. Press Enter, write, and Enter sends it. For a ready
  message such as "Come and fight!" click it or press a key from 1 to 8.
- The middle mouse button points at a place in town or on the map.
- Faces of your friends show which building they are in, and where they are
  on the map.
- RACE in the training camp: everybody does the same training for 60 seconds,
  and the longest combo wins. FISHING CONTEST at a lake: 120 seconds, and the
  most fish win.
- Every friend who is in the training camp too brings 15% more experience.
- Team goals: three at a time, below the list of players. Whatever any of you
  does counts. Each brings gold for all and 20% of a level for everybody.
- Whoever is behind the strongest hero of the party gets more experience:
  10% for every level, up to 200%.
- F6 > GIFT: give a friend a potion, clover, coupon or pet food.
  Weapons and armour cannot be handed over.
- F6 > DUEL: one against one, without potions. Nothing is at stake, because
  the gold is shared. The game counts the wins. Whoever runs away loses.
- F6 > CARD: the hero of a friend, with their badges, and GO THERE takes you to
  them. Badges are saved with your hero.
- F6 > RECORDS: the best training results of the whole party.
- F6 > JOURNAL: the notes you may have missed.


NEW VERSIONS

When the game starts, the mod asks GitHub for the newest version number and
shows a button if there is a newer one. It downloads nothing by itself and
sends nothing about you. You can switch this off in F6 > SETTINGS.


LANGUAGE

The mod follows the language of the game, and speaks Polish on a Polish
Windows. To choose it yourself, press F6 and open SETTINGS. German, French,
Spanish, Russian and Chinese are machine translations.


GETTING AN OLDER SAVE BACK

The first co-op game of a day copies every co-op hero. The copies of the last
5 days are in
%USERPROFILE%\AppData\LocalLow\SoulGame\Swords _ Souls Neverseen\coop\backups
To get one back, close the game and copy for example slot0-2026-12-24 over the
file slot0 in the folder coop. slot0 is the first save slot.


UNINSTALLING

Delete from the game folder: the BepInEx folder, winhttp.dll,
doorstop_config.ini and the text files of the mod.
The game is then back to normal.


IF SOMETHING DOES NOT WORK

- No co-op button: the files are in the wrong folder. Check step 3.
- "Mod versions differ": use the same zip on both computers.
- The game closes while starting, before the menu appears: this happens
  rarely, just start it again.
- Anything else: F6 > SETTINGS > REPORT A PROBLEM shows the log file of this
  game and opens the page for reports. Add the file there. Nothing is sent by
  itself. The last 5 logs are in BepInEx\NeverseenCoop-logs.


This is an unofficial fan mod. It is not made or supported by SoulGame.
It was written with an AI tool (Claude Code).
It uses BepInEx 5.4.23.6; see THIRD-PARTY-NOTICES.txt.
