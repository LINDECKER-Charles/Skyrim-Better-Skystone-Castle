# The household

![The people of the castle](images/people.jpg)

Who lives and works in the castle, and what each room does for the player. The rooms are [built section by section](CASTLE-WORKS.md).

Not tested in game yet.

## Hiring people

In the **Company Hall**, one page per person hangs on the notice boards. Activate a page to read the job and the price, and
to hire. **The price is paid once: nobody asks for wages.** The page then leaves the boards: what hangs there is who can still be hired. The **castle accounts**, on the desk of the same hall,
list the people hired, to call one of them to the hall or to end their contract. Whoever is dismissed, or dies, has their page on the boards again. Hiring them again costs the full price, and
what was left on someone who died is put in the sideboard of gifts.

| People | Price | What they do |
|---|---|---|
| 8 guards | 500 each | Gate, ramparts, throne room, stairs, training yard. Each one adds to the chances of the expeditions |
| Captain of the Guard | 1,500 | Trains the player in the yard of the Guard House |
| Envoy | 800 | Settles bounties at the Gatehouse |
| Chef, server | 1,000, 500 | Cook what the player orders, and serve it in the Dining Hall. Both are needed |
| Waitress | 500 | Waits at the tables of the Dining Hall with the server: [service at the tables](#service-at-the-tables) |
| Bard | 750 | Plays in the Dining Hall. Rents are 25 percent higher |
| Librarian, court wizard | 800, 1,000 | Sell books and magic. The librarian also helps to study |
| Blacksmith, canteen keeper | 1,000, 500 | Sell their goods |
| Baker, barmaid | 500 each | Sell their goods. Each of them brings in half of what the guests can spend in a day |
| Gardener, stable hand | 600, 500 | Fill the basket of the Garden and tend the [Terraced Gardens](TERRACED-GARDENS.md), keep the carriage ready |
| Housecarl | 1,500 | Follows the player when asked |
| 8 adventurers | 1,000 to 2,500 | Follow the player when asked, or go on expeditions |

Someone who works in a section can only be hired once it is built. The Stair Guard needs the Private Chambers: the stairs lead there. The adventurers sit in the Company Hall as soon as it is built, and
only move in once hired. Six of them already lived in Skystone Castle; Durgash gro-Khar and Stands-In-Rime are new, and so is the waitress, Elise Duvant.

## Service at the tables

Besides the order book of the kitchen, the player can order at the table. From 7 to 23, the server (Lielle Caria) and the waitress walk between the tables of
the Dining Hall once they are hired: the server at the long table, where the castle gave her serving spots, the waitress at the round tables. When the player sits down there, one of them comes over: the waitress, or the server when there is no waitress.
Talking to either of them opens a menu instead of a conversation:

- **Order a meal**: the order book of the chef opens, with its dishes, prices and limits. A meal still takes a chef and a server.
- **Bring my plate**: while a meal is on the table, eat it wherever the player sits.
- **Something to drink**: ale, Nord mead, wine, Alto wine or a sweet roll, at twice what the game says they are worth.

Any choice sends her back to the tables, and so does getting up or leaving the hall; an hour later she stops waiting anyway. When a meal is laid while the
player still sits there, she comes back to bring the plate. The waitress sleeps in the Gatehouse once it is built: the six beds of the Underkeep are taken.

## Guests

Ten rooms of the Dining Hall have one bed each. The board of keys of the Company Hall has a plaque per room: choose who stays
there among three people, or nobody. A guest sleeps in the bed of the room, comes to eat when a meal is served, and spends the rest of
the day walking around: hall of the baths, library, dining table, throne room, Company Hall and [its bath](#the-bath-of-the-company-hall), and the garden once it can be reached.

### Visits to the gallery

Once a day, each guest walks to the gallery of the castle: the exhibition of arms, then the collections. They go from one piece to the next, stop about twelve seconds
in front of each, and end with an hour in the court, where they talk, sit or look around.

- **When**: each room has its own hour, whoever stays there, from 8:00 (West Room 1) to 17:00 (East Room 5). The first half of the rooms takes the even hours, the
  other half the odd ones. A visit lasts four hours of the game, twelve minutes for the player, the walk from the bed included: four guests at most are there at a time, between 8:00
  and 21:00.
- **Where**: an hour in each of three rooms of the collections, never the same one twice nor two guests at the same one, then an hour in the court. A room that [does not show](mods/hall-rooms.md)
  because its mod is missing is replaced by one of two ways, west and east, through the exhibition, the passage and the court. The places to stop are those of `layouts/gallery.json`. Nobody goes to the
  Deep Armory, the Great Library, the crafting wing or the VIP Quarters, not even on the way.
- **What comes first**: a meal on the table, and the night. Without the Dining Hall, nobody visits anything: the guests are not there yet.
- **Who**: the guests only. The people for hire keep their posts, which the services need, and the adventurers wait where the player looks for them. Followers come along with the
  player, as everywhere.

Staying is not free. The guests are the ones who bring gold in, and each of them does it in their own way:

- **Rent**, every day. The bard adds 25 percent to all of them.
- **Food and drink**, every day, up to the amount below. The baker and the barmaid sell one half of it each: without them, the guests spend nothing.
  When the chef has a [meal](#what-each-room-does) served, each guest also pays for their plate the full amount.
- **A tip**, on some days more than on others: anything from nothing to the amount below. Some never leave one.
- **A gift**, every day, on the **sideboard of gifts** of the Company Hall, on the other side of the stairs from the accounts.

The **guest register**, on the small table at the west end of the hiring boards, lists the rooms of one wing at a time: the guest who
stays in each room, their trade, rent, food and drink, largest tip and gift, or the three people who ask for a room that is free, with their
terms. The amounts are the ones of today: the bard raises the rents, and food and drink only count the sellers who are hired. A room amount
that the household rounds is marked *about*. The last lines give the totals of all the rooms per day, as the accounts count them. A long
wing goes on in a second box. The register only reads: the accounts on the desk are still the ones that settle the days gone by.

In gold per day: rent, food and drink, largest tip.

| Room | First | Second | Third |
|---|---|---|---|
| West Room 1 | Livia Marcello, noble: 60 + 30 + 40, a silver or gold ring | Burzub gro-Shatur, miner: 20 + 25 + 5, ore and charcoal | Hjalda Frost-Step, pilgrim: 15 + 10 + 0, cures and restoring potions |
| West Room 2 | Calindor, scholar: 25 + 10 + 5, a book | Ezzariq, sailor: 25 + 30 + 15, bottles from the last port | Faelwen, hunter: 20 + 10 + 5, game |
| West Room 3 | Corentin Montclair, bard: 20 + 20 + 10, a book of songs and tales | Nirelle, alchemist: 30 + 10 + 10, uncommon ingredients | Holgar, farmer: 15 + 15 + 5, a crate of vegetables |
| West Room 4 | Tilvura Dralas, priest: 15 + 10 + 0, blessed restoring potions | Cassius Varo, merchant: 45 + 25 + 25, a piece of jewelry | Reeds-At-Dawn, fisher: 15 + 15 + 5, the catch of the day |
| West Room 5 | Rahim, armourer: 30 + 15 + 10, a weapon to sell or break down | Ingrith, jeweller: 40 + 15 + 20, a small gem | Bjarte, brewer: 25 + 35 + 15, Honningbrew mead |
| East Room 1 | Edmond Lavoie, enchanter: 35 + 15 + 15, a soul gem | Sigrunn, trapper: 20 + 20 + 5, pelts, hides and tusks | Swims-With-Lanterns, herbalist: 20 + 10 + 5, common ingredients |
| East Room 2 | Caranwe, mage: 35 + 15 + 10, a scroll | Drusilla Terent, tailor: 25 + 15 + 10, leather and strips | Dar'vasha, caravaneer: 35 + 20 + 20, moon sugar |
| East Room 3 | Kisharra, fortune teller: 20 + 15 + 15, a potion or a poison | Torleik, smelter: 20 + 25 + 5, ingots | Decimus Albin, courier: 20 + 15 + 10, a book found on the road |
| East Room 4 | Ulagra gra-Mog, cook: 20 + 15 + 5, prepared food | Father Marius, priest: 15 + 10 + 0, healing potions | Hallfrid, beekeeper: 15 + 15 + 5, honeycombs |
| East Room 5 | Thaerin, fletcher: 20 + 15 + 5, a sheaf of arrows | Velas Ondren, wine merchant: 45 + 30 + 25, wine, ale and mead | Samira, spice merchant: 45 + 20 + 20, salt |

## VIP Quarters

Twenty beds behind the armory, for the followers of the player. **They stay for free**, whichever mod they come from, and twenty is the most.
Followers who are scattered all over Skyrim end up in one place. The room needs [SKSE64](mods/skse64.md), as the sorting cart does: without it, no follower is found.
There are four ways to send them there, once the section is built:

- the spell **Send One Companion to the VIP Quarters**, held in a hand: aim it at a companion, near or far, in a fight or not. Whoever it hits leaves, alone. It costs
  no magicka, nobody around hears it, and it angers nobody;
- the lesser power **Send to the VIP Quarters**, from anywhere: it sends the follower within reach that the player looks at. With nobody in front of the
  player, it offers to send all the followers who stand around;
- the **register** near the door of the room: it gives a bed to every follower who came along;
- the **plate** over each bed, which bears the name of its owner: it sends for them, or ends their stay.

The player has the spell and the power as long as the room is built. A save made before the spell existed learns it the next time it is loaded. Whoever lost one of them reads the
**spell tome** on the desk near the door of the room: it gives both back, as often as needed, and stays there.

**Whoever is sent leaves the service of the player and arrives at once.** To take them along again, ask them as usual.

Whoever has a bed keeps it. They sleep there at night, live in the room by day, leave with the player when asked, and go back by themselves each time they part ways.
The people of the castle who follow the player are sent like anyone else; the others have a bed already.

| Follower | What happens when they are sent |
|---|---|
| Follows the player, with the words of the game or with [Nether's Follower Framework](mods/nethers-follower-framework.md) | Is dismissed, then arrives at once |
| Is Serana, or Leo Belmont of [Dracula's Castle](mods/draculas-castle.md) | Leaves the quest that makes them follow, as when they are told farewell, then arrives at once |
| Follows the player in a way of their own that this mod does not know | Arrives at once, and is held in the room: their own mod still believes that they wait for the player there |
| Does not follow the player at the moment, but would | Arrives at once |
| Is hired in the castle and does not follow the player | Goes back to their post at once |
| Anyone else | Is refused |

With no bed left, a message says so, and nobody leaves.

The spell and the power take the same companions, the animals that travel with the player among them. They leave everyone else alone, and say why: the dead, what was summoned or
raised, the guests of the castle, strangers, and animals that do not follow the player. Whoever has a bed already, an animal too, is sent back to it.

## Accounts

- Everything the guests pay comes into the **strongbox** of the Company Hall. It is there for the player to take.
- The **castle accounts**, on the desk, show how many people are hired, how many guests stay, what came in since the last reading (rents, tips, food and drink) and
  what the strongbox holds. The first button leads to the [people hired](#hiring-people).
- Nothing runs in the background: the days gone by are settled at once when the player opens the strongbox or reads the accounts, and before anyone comes or goes.
  After a long absence, rents and sales are paid in full, gifts for seven days at most.

## What each room does

| Room | Service | Who | Price and limits |
|---|---|---|---|
| Kitchen and Dining Hall | Order one of eight dishes. It is on the table at once, for three hours. Eating at the plate of the player gives a bonus for eight hours of the game. The guests pay for theirs | Chef, server | 40 to 150 gold, one order every eight hours |
| Bath of the Dining Hall, bath of the Company Hall | Health, magicka and stamina come back faster, diseases are cured. Use the towel of the Dining Hall, or just walk into the water of either ([`BSC_BathWater`](../scripts/Source/BSC_BathWater.psc), a trigger over the pool): the same bath, in silence when it is not ready. [The player undresses in the water](#undressing-in-the-bath) | | Free, once a day |
| Library | One point in any skill, up to level 60 | Librarian | 8 gold per level, once a day |
| Training yard of the Guard House | One point in a weapon skill, Block, Light Armor or Heavy Armor, up to level 90 | Captain | 12 gold per level, once a day |
| War room of the Underkeep | Send all the adventurers of the castle on one of five expeditions, for one to three days. The spoils wait in the open crate of the room | Adventurers | Free |
| War room of the Underkeep | [Call the adventurers](#war-council) to sit around the war table | Adventurers | Free |
| Garden | A basket of one of six kinds of produce | Gardener | Free, once a day |
| [Terraced Gardens](TERRACED-GARDENS.md) | Fifty-two beds where the player plants any of forty crops and picks them; the gardener also brings a harvest to the Harvest Store | Gardener; without one, only the plants to pick | Free, every day, up to 14 days kept |
| Stables | Travel to one of nine holds | Stable hand | 50 gold |
| Gatehouse | Settle the bounty of any hold | Envoy | The bounty and 100 gold |
| Private Chambers | Beds and storage for the player, the spouse and the children | | |
| VIP Quarters | [Beds for twenty followers](#vip-quarters) | | Free |
| Armory, crafting wing, Collection Hall, showroom | [Crafting and sorting](CRAFTING-WING.md), [collections](mods/collections.md), [decorations](CASTLE-WORKS.md#themes) | | |

Expeditions:

| Destination | Adventurers needed | Days |
|---|---|---|
| Hunt in the wilds | 1 | 1 |
| Bandit camp | 2 | 1 |
| Dwemer ruin | 3 | 2 |
| Draugr barrow | 4 | 2 |
| Dragon's lair | 6 | 3 |

The chances of success are shown before they leave: more adventurers and more guards raise them. The spoils depend on the destination, not on how
many went, and a failure brings back half as much. Everyone always comes home. Whoever follows the player stays out of it.

### Undressing in the bath

Stepping into the bath of the Dining Hall or into the one of the Company Hall takes the clothes of the player off, and leaving it puts the same ones back on. *Undress in the baths*, on the page Settings of the configuration menu, turns it off (`BSC_BathUndress`).

- Off: head, hair, body, hands, forearms, feet, calves, shield, cloak, backpack. Rings, amulets, circlets, weapons, spells and quivers stay on. Nothing leaves the inventory.
- Every way out counts: the steps, a door, the map, a spell. [`BSC_Bather`](../scripts/Source/BSC_Bather.psc) does not wait for the water to see the
  player leave: once a second, only while they are in the bath, it asks where they are. It does nothing the rest of the time.
- The same piece comes back, not one of its kind: a tempered or enchanted copy is told from another by the number SKSE64 gives it.
- What the player put on in the meantime stays on, and what they sold is left out.
- Not in a fight, not as a werewolf or a vampire lord, and not when their health is only what their clothes give.
- The other baths of the castle (garden, blood bath, outside) undress people, as Lazz made them, not the player.

People undress in the real baths only. Those who leave one by a door without their clothes are looked for and dressed again, in the castle and on its grounds, see [the page of Diziet's mod](mods/diziet-bath-undressing.md#notes).
Not tested in game.

### The bath of the Company Hall

The bath that Lazz made there holds water again: for the guests, and for whoever lives or waits in the castle. Each kind of guest has two hours for it: 11 to 13, 17 to 19, or 20 to 22.

- Whoever steps in is undressed, and dressed again as they step out, or when they leave by a door.
- The player bathes there as in the Dining Hall. The two baths count as one: once a day.
- Until version 1.0.0 it was dry, with training dummies in it. The five weapon racks that stood there are now by the wall, on the left of the stairs that go up to the long table. In a save where they are
  still in the bath, [`BSC_PoolRacks`](../scripts/Source/BSC_PoolRacks.psc) brings them there on the next visit, each with the weapon that hangs on it.

Not tested in game.

### War council

The red flag on the map of the war table calls every hired adventurer who is in the castle: away on an expedition or travelling with the player, they
stay out of it. The ones who are in the war room walk to the table, the others arrive at once on the floor of the room, on the side of its doors. They sit in the nine
chairs around the table for four hours of the game, then go back to their day. Activating the flag while they sit tells the hours left, and can send them
back at once.

## How it works

| Script | Role |
|---|---|
| [`BSC_Household`](../scripts/Source/BSC_Household.psc) | The quest that holds everyone, and settles rents, tips, sales and gifts |
| [`BSC_Person`](../scripts/Source/BSC_Person.psc), [`BSC_Adventurer`](../scripts/Source/BSC_Adventurer.psc) | A [purchase](CASTLE-WORKS.md#how-it-works) that brings someone in |
| [`BSC_GuestRoom`](../scripts/Source/BSC_GuestRoom.psc) | Who stays in a room. The choice is a global variable |
| [`BSC_GuestRegister`](../scripts/Source/BSC_GuestRegister.psc) | Guest register: reads the rooms of the household, writes nothing. Its names, trades and gifts come from `layouts/guests.json` |
| [`BSC_Contract`](../scripts/Source/BSC_Contract.psc), [`BSC_AccountBook`](../scripts/Source/BSC_AccountBook.psc), [`BSC_Coffer`](../scripts/Source/BSC_Coffer.psc) | Pages of the boards, accounts with the menus of the people hired, strongbox and sideboard of gifts |
| [`BSC_Service`](../scripts/Source/BSC_Service.psc) | What the services share: who is needed, one use a day |
| [`BSC_VipQuarters`](../scripts/Source/BSC_VipQuarters.psc), `BSC_VipGuest`, `BSC_VipPlaque`, `BSC_VipRegister`, `BSC_VipSending`, `BSC_VipAiming`, `BSC_VipTome`, `BSC_VipSection` | The quest whose aliases are the beds of the VIP Quarters, their owners, the plates, the register, the power, the aimed spell, its tome and the section |
| `BSC_Kitchen`, `BSC_Plate`, `BSC_Refreshment`, `BSC_Study`, `BSC_WarTable`, `BSC_Harvest`, `BSC_Carriage`, `BSC_BountyBook` | One service each |
| [`BSC_Council`](../scripts/Source/BSC_Council.psc) | The flag of the war council. A global calls the adventurers: a package of theirs, before all the others, waits for it |
| [`BSC_TableService`](../scripts/Source/BSC_TableService.psc), [`BSC_Waitress`](../scripts/Source/BSC_Waitress.psc), [`BSC_Diner`](../scripts/Source/BSC_Diner.psc) | The quest of the service at the tables, whose aliases are the two waitresses and the player |

- **No record of a person of Skystone Castle is changed.** Their placed references are ours to show or hide, and their day comes from
  packages on the aliases of `BSC_HouseholdQuest`. A mod that changes their looks does not conflict.
- The pages, the keys of the guest rooms and the plates of a meal show nothing the crosshair can catch: an invisible activator stands over each one,
  with the model of the click trigger of the weapon plaques of the player homes (`WeaponRackCOAMidACTIVATORPlayerHouse`) and its fixed collision.
  Boxes without a model, as the base game uses, gave no prompt over the pages in game, so the audit refuses them for anything to click.
  The keys were boxes before, unturned and a little further in the room; a save keeps a persistent reference where it first met it, so each key's
  trigger links to an `XMarkerHeading` at its place, and `BSC_Fixture` moves it there when it loads (as for the door of the crafting wing).
- **No new line of dialogue**: a silent line would be worse than none. Everything goes through objects to activate and message boxes. The waitresses are the
  one exception to objects: talking to them opens a message box.
  Followers use the words of the base game.
- The people for hire and the guests only live in the rooms of Skystone Castle. The VIP Quarters are the one room of this mod where people live.
- **Followers of the player are not changed either.** An alias gives them a bed and two packages, on two conditions: the room is built, and they are not with the
  player. The alias is emptied when their stay ends or when they die, and nothing of it stays on them.
- **The hold.** Someone who is still a teammate once every known way to dismiss them was tried is told to wait for the player (`WaitingForPlayer`, the mark of the base game), is no longer
  a teammate, and enters the alias of their bed in `BSC_VipHoldQuest`, whose priority (100) comes before the one of every follower system that was read. Its only package, a life in the room, holds as long
  as that mark is there. Told to follow again, or a teammate again within sight of the player, they leave the hold and are as their mod knew them. Every sending is looked at once more after five
  seconds, and every hold at each load.
- **The pages.** A marker per person, linked to their contract and on while they are hired, takes the page and its activator off the boards. The state is worked out from the
  contract, at each load too: a save made before the marker finds its boards in order.
- **The visits** are five packages per room, at the head of the day of its guests: three patrols of the base game of an hour each along the markers of a room of the gallery, linked in a ring, that wait
  for the global of that room; the patrol through what always shows, for the hours when they do not run; then a sandbox in the court. `GalleryVisits` makes them all from the places to stop of the layout. No alias is added, moved or renumbered, and no package that was there before changes: a save
  keeps who stands in an alias by its number, and what is new comes at the head of its packages, as for the war council ([decision 9](ARCHITECTURE.md)).
  `tools/navmesh.ps1 -Check` walks from every bed to every place to stop.
- Guests and new adventurers borrow the face, the voice and the race of people of the base game.
- What there is to change is in [`tools/works`](../tools/works/README.md): people and prices in `People.cs`, services in `Services.cs`, guests in
  `layouts/guests.json`, rooms in `layouts/rooms.json`.

## Limits

- Not tested in game. Checked outside the game: links, conditions, packages, script properties, orientation and overlaps of every piece.
- Guest register: how much text a message box shows before it is cut is not known. A page holds 24 lines at most, enough for a wing whose five rooms are let, counting two for each
  line of terms; `MostLines` on the register changes it.
- The people of the castle do not come back by themselves on an existing save: they have to be hired, like in a new game.
- To check on a save made before the click triggers: aim at each key of the guest rooms. From the console, `prid` on a key's trigger
  (references 020D88, 020D95, 020DA1, 020DAD, 020DB9, 020DC5, 020DD2, 020DDE, 020DEA, 020DF6, behind the load order index of the plugin),
  then `getpos x` and `getangle z`, give the placement of the plugin (x 5516.5, angle 90), not the old one (5522.5, 0).
- Visits to the gallery: that a guest who already stays in the castle takes up the visits, and when, is not checked in game. If one never goes, letting the room to someone else, then to
  them again, is the first thing to try. How long a way takes is reckoned for
  the pace of time that the game starts with (20): with a slower one the guests go round again, with a faster one they turn back earlier.
- A place to stop that moves after a release needs a new key in the layout: a save keeps a persistent reference where it first met it.
- A meal or an expedition whose hour was missed is caught up the next time its book is used.
- Service at the tables: whether a seated player can talk to the waitress who comes over is not checked in game yet. On a save made before it, the waitress
  comes last on the page Household of the configuration menu, after the people the household already knew.
- VIP Quarters: someone who was dismissed in the way of their own system, and whom a quest of a higher priority (above 55) needs, follows that quest first. Someone who is held in the room does not:
  a story that needs them waits until the player takes them along again, or ends their stay with the plate of their bed.
- VIP Quarters: a follower held in the room still counts for their own mod, which may keep their place among its followers.
- VIP Quarters: how long Nether's Follower Framework takes to let go of someone was not measured in game. The message comes before, and they leave right after.
- VIP Quarters: a dog that was dismissed with the words of the game still counts as a follower for the game, and does not come by itself. The
  [Unofficial Patch](https://www.nexusmods.com/skyrimspecialedition/mods/266) fixes this bug (32499). Sent while it still travels with the player, with the spell, the power or the register, it comes
  either way.
- VIP Quarters: an animal gets a bed like anyone else. What it does there at night, when the others lie down, was not looked at in game.
- VIP Quarters: not tried in game yet: whether the aimed spell answers on a dead body. It is cast like Courage, the spell of the base game made for allies, whose look and sounds it has. A shot that
  hits nobody says nothing.
- A follower mod can take the housecarl and the adventurers along. They stay out of the expeditions as long as it marks them as teammates.
