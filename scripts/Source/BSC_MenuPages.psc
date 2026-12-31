ScriptName BSC_MenuPages Hidden
{Pages of the configuration menu for the player: how far everything is, and where to go for the rest. Nothing here gives, takes or changes anything. BSC_ConfigMenu
draws the lines and answers the clicks; this script only decides what the lines say. Apart from it, so that the instance that a save holds stays small.}

; ---- Overview

; Left column: the castle and its people. Right column: what there is to collect.
Function Overview(BSC_ConfigMenu akMenu) Global
	BSC_Works Works = BSC_Works.Get()
	Int[] Bought = Works.CountPurchases()

	akMenu.AddHeaderOption("Castle")
	AddDeed(akMenu, Works)
	AddSum(akMenu, "Sections built", Pair(Bought, 0), "Boards stand across the doors of what is not built: activate them to build it. The page Castle tells where each section is.")
	AddSum(akMenu, "Merchants hired", Pair(Bought, 1), "In the crafting wing. A contract lies on each empty counter: activate it to hire.")
	akMenu.AddEmptyOption()
	akMenu.AddHeaderOption("Household")
	AddSum(akMenu, "People hired", Pair(Bought, 2), "Each person for hire has a page on the notice boards of the Company Hall.")
	AddHousehold(akMenu, Works)
	AddExpedition(akMenu)
	akMenu.AddEmptyOption()
	akMenu.AddHeaderOption("Decoration")
	AddTheme(akMenu)

	akMenu.SetCursorPosition(1)
	akMenu.AddHeaderOption("Collections")
	AddArmory(akMenu)
	AddBooks(akMenu, Shelves(False))
	AddPapers(akMenu)
	If Works.KnowsPatches()
		AddCollections(akMenu, Works.KnownPatches())
	Else
		AddCounting(akMenu, "Collections of other mods")
	EndIf
	AddShards(akMenu, Works)
	akMenu.AddEmptyOption()
	akMenu.AddHeaderOption("Terraced Gardens")
	AddSum(akMenu, "Beds planted", BSC_Tally.Beds(BSC_Additions.LaterPurchases()), "Activate a bare bed to plant it, or a planting plan to plant a whole part. The page Gardens tells how many beds of each part are planted.")
EndFunction

Function AddDeed(BSC_ConfigMenu akMenu, BSC_Works akWorks) Global
	If BSC_Castle.IsOwned() || (!BSC_Castle.FindSign() && IsLivedIn(akWorks))
		akMenu.AddLine("Skystone Castle", "Yours", "The castle is yours. The sections still closed are built one by one, from the boards across their doors.")
	Else
		akMenu.AddLine("Skystone Castle", "Not yours yet", "It is bought from the sign at its door, outside. If you left its key and its deed in a chest, carry one of them.")
	EndIf
EndFunction

; The key and the deed may lie in a chest. Only the owner reaches the boards inside; those outside can be paid for before the castle is bought.
Bool Function IsLivedIn(BSC_Works akWorks) Global
	Int Index = akWorks.Sections.Length
	While Index > 0
		Index -= 1
		BSC_Purchase Section = akWorks.Sections[Index]
		If Section.IsOwned() && WhereIs(Section.GetTitle()) != OnItsDoor()
			Return True
		EndIf
	EndWhile
	Return False
EndFunction

Function AddHousehold(BSC_ConfigMenu akMenu, BSC_Works akWorks) Global
	BSC_GuestRoom[] Rooms = akWorks.Household.Rooms
	Int[] Staying = new Int[2]
	Bool Open = False
	Int Index = Rooms.Length
	While Index > 0
		Index -= 1
		Open = Open || Rooms[Index].Quarters.IsOwned()
		BSC_Tally.Join(Staying, (Rooms[Index].Current() >= 0) as Int, 1)
	EndWhile
	If Open
		AddSum(akMenu, "Guests staying", Staying, "Guests are chosen on the board of keys of the Company Hall, one for each room. They bring the gold in.")
	Else
		akMenu.AddGrey("Guests staying", NotBuilt())
	EndIf

	If HasVipRoom(akWorks)
		Int[] Followers = new Int[2]
		Followers[0] = akWorks.Vips.CountOwners()
		Followers[1] = akWorks.Vips.Spots.Length
		AddSum(akMenu, "Followers housed", Followers, "Followers who have a bed in the VIP Quarters. The page of the same name tells who they are.")
	Else
		akMenu.AddGrey("Followers housed", NotBuilt())
	EndIf
EndFunction

Function AddExpedition(BSC_ConfigMenu akMenu) Global
	BSC_WarTable Table = BSC_WarTable.Get()
	If !Table
		akMenu.AddGrey("Expedition", NotReady())
		Return
	EndIf
	Int Destination = Table.GetDestination()
	If Destination < 0
		akMenu.AddLine("Expedition", "None under way", "The book of the war room, in the Underkeep, sends the hired adventurers on an expedition.")
		Return
	EndIf
	Int Hours = Table.HoursLeft()
	String Left = "back any moment"
	If Hours == 1
		Left = "1 hour left"
	ElseIf Hours > 1
		Left = Hours + " hours left"
	EndIf
	akMenu.AddLine("Expedition", Left, DestinationTitles()[Destination] + ". The adventurers come back by themselves. What they find waits in the open crate of the war room, in the Underkeep.")
EndFunction

Function AddTheme(BSC_ConfigMenu akMenu) Global
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	BSC_Theme Active
	If Themes
		Active = Themes.ThemeNumber(Themes.ActiveTheme())
	EndIf
	If !Active
		akMenu.AddGrey("Theme", NotReady())
		Return
	EndIf
	akMenu.AddLine("Theme", Active.Title, "The theme that the castle follows. The lectern of the showroom switches it, for free. The door of the showroom is in the north alcove of the entrance corridor.")
	akMenu.AddLine("Elements owned", Active.OwnedCount() + " of " + Active.Elements.GetSize(), "The ledgers of the showroom sell the elements of the theme that the castle follows. Each theme has its page here.")
EndFunction

; ---- Household

; Beside the people for hire, which the menu lists: the guest rooms, wing by wing, then what they bring in.
Function Guests(BSC_ConfigMenu akMenu) Global
	BSC_Household Household = BSC_Works.Get().Household
	BSC_GuestRoom[] Rooms = Household.Rooms
	BSC_Purchase Wing
	Bool Built = False
	Int Rents = 0
	Int Spendings = 0
	Int Number = 0
	Int Index = 0
	While Index < Rooms.Length
		BSC_GuestRoom Room = Rooms[Index]
		If Room.Quarters != Wing
			If Wing
				akMenu.AddEmptyOption()
			EndIf
			Wing = Room.Quarters
			Built = Wing.IsOwned()
			Number = 0
			akMenu.AddHeaderOption(Wing.GetTitle())
			If !Built
				akMenu.AddGrey("Rooms", NotBuilt())
			EndIf
		EndIf
		Number += 1
		If Built
			Int Living = Room.Current()
			If Living >= 0
				Rents += Room.Rents[Living]
				Spendings += Room.Spendings[Living]
				akMenu.AddLine("Room " + Number, Room.Guests[Living].GetDisplayName(), "The board of keys of the Company Hall changes who stays here. The guest register, beside the notice boards, tells what each guest brings in.")
			Else
				akMenu.AddLine("Room " + Number, "Free", "Three people ask for each room: choose one on the board of keys of the Company Hall.")
			EndIf
		EndIf
		Index += 1
	EndWhile

	akMenu.AddEmptyOption()
	akMenu.AddHeaderOption("Accounts, per day")
	akMenu.AddLine("Rents", Household.Raise(Rents) + " gold", "What the guests pay comes into the strongbox of the Company Hall. The bard raises the rents by a quarter.")
	akMenu.AddLine("Food and drink", Household.Sell(Spendings) + " gold", "The baker and the barmaid sell one half of it each. The castle accounts, on the desk of the Company Hall, tell what came in since they were last read.")
EndFunction

; ---- Collections

; Left column: what the castle keeps for Skyrim itself. Right column: what comes from other mods.
Function Collections(BSC_ConfigMenu akMenu) Global
	akMenu.AddHeaderOption("Deep Armory")
	Form[] Vaults = AddArmory(akMenu)
	Int Index = 0
	If Vaults[0]
		String[] Parts = PartTitles()
		While Index < Vaults.Length && Index < Parts.Length
			AddVault(akMenu, Parts[Index], Vaults[Index] as BSC_CollectionVault, "In the Deep Armory. The register of this part places every piece you carry, and shows what is missing.")
			Index += 1
		EndWhile
	EndIf
	akMenu.AddEmptyOption()
	akMenu.AddHeaderOption("Great Library")
	Int[] Books = Shelves(True)
	AddBooks(akMenu, Books)
	AddPapers(akMenu)
	If BSC_Tally.IsKnown(Books)
		String[] Titles = ShelfTitles()
		Index = 0
		While Index < Titles.Length
			AddSum(akMenu, Titles[Index], Pair(Books, Index + 1), "In the Great Library. An empty place shows its book in glass: activate it while you carry the book.")
			Index += 1
		EndWhile
	EndIf

	akMenu.SetCursorPosition(1)
	akMenu.AddHeaderOption("Collection Hall")
	String[] Names = BSC_Tally.CollectionTitles()
	Index = 0
	BSC_Works Works = BSC_Works.Get()
	Bool Known = Works.KnowsPatches()
	Form[] Patches = Works.KnownPatches()
	String[] Files
	Int MapRank = BSC_Tally.MapRank()
	Int CheeseRank = BSC_Tally.CheeseRank()
	While Index < Names.Length
		BSC_CollectionVault Vault = Patches[Index] as BSC_CollectionVault
		If Index == MapRank
			; its own part comes below
		ElseIf !Known
			AddCounting(akMenu, Names[Index])
		ElseIf Vault && Index == CheeseRank
			AddVault(akMenu, Names[Index], Vault, "In the cheese cellar of the crafting wing, through the kitchen. The register by its door shelves every cheese you carry, and shows what is missing. The Register of the Whole Hall does it too.")
		ElseIf Vault
			AddVault(akMenu, Names[Index], Vault, "In the Collection Hall. The register beside its chest places every piece you carry for it, and shows what is missing. The Register of the Whole Hall does it for all the collections at once.")
		Else
			If !Files
				Files = BSC_Tally.PatchNames() ; not for a player who has them all: the page opens at once
			EndIf
			AddMissingPatch(akMenu, Names[Index], Files[Index])
		EndIf
		Index += 1
	EndWhile
	akMenu.AddEmptyOption()
	akMenu.AddHeaderOption("Skyshard Arcanaeum")
	Int[] Found = AddShards(akMenu, Works)
	If BSC_Tally.IsKnown(Found)
		String[] Holds = HoldTitles()
		Index = 0
		While Index < Holds.Length
			AddSum(akMenu, Holds[Index], Pair(Found, Index + 1), "Skyshards found in this hold. The map of the Skyshard Arcanaeum, in the middle of the Great Library, shows where the others are, and turns a finished hold to gold.")
			Index += 1
		EndWhile
	EndIf
EndFunction

; Answers its chests, or a list with nothing in it while it is not built.
Form[] Function AddArmory(BSC_ConfigMenu akMenu) Global
	If !IsArmoryBuilt()
		akMenu.AddGrey("Unique items", NotBuilt())
		akMenu.AddGrey("Replicas", NotBuilt())
		Return new Form[1]
	EndIf
	Form[] Vaults = BSC_Uniques.Vaults().ToArray()
	AddSum(akMenu, "Unique items", BSC_Tally.Uniques(Vaults), "On display in the Deep Armory. Of the items that a quest gives a choice between, one counts.")
	AddSum(akMenu, "Replicas", BSC_Tally.Replicas(Vaults), "Copies of the items that a quest takes back, or that are wanted elsewhere too, made at the Replica Workbench of the Deep Armory. The original takes the place of its replica: you may never need them all.")
	Return Vaults
EndFunction

; aiShelves is what Shelves answers.
Function AddBooks(BSC_ConfigMenu akMenu, Int[] aiShelves) Global
	If IsLibraryBuilt()
		AddSum(akMenu, "Books", aiShelves, "On the shelves of the Great Library. Its register takes all the books you carry, and the book return beside its desk sorts what you drop: each one goes to its place.")
	Else
		akMenu.AddGrey("Books", NotBuilt())
	EndIf
EndFunction

Function AddPapers(BSC_ConfigMenu akMenu) Global
	If IsLibraryBuilt()
		AddSum(akMenu, "Papers", BSC_Library.Get().KnownPapers(), "Letters, notes, recipes and maps, in the six cabinets of the Great Library. Its book return files them for you.")
	Else
		akMenu.AddGrey("Papers", NotBuilt())
	EndIf
EndFunction

; akPatches is what BSC_Works.KnownPatches answers, once it knows them.
Function AddCollections(BSC_ConfigMenu akMenu, Form[] akPatches) Global
	Int[] Sum = BSC_Tally.Collections(akPatches)
	If Sum[0] == 0 && Sum[1] == 0
		akMenu.AddLine("Collections of other mods", NotInstalled(), "Each mod of the Collection Hall has a patch of its own, in the installer of Better Skystone Castle. The page Collections names them.")
	Else
		AddSum(akMenu, "Collections of other mods", Sum, "On display in the Collection Hall. The page Collections has one line for each mod.")
	EndIf
EndFunction

; Answers what BSC_SkyshardMap.CountHolds does, or a sum that is not counted without the mod.
Int[] Function AddShards(BSC_ConfigMenu akMenu, BSC_Works akWorks) Global
	If !akWorks.KnowsPatches()
		AddCounting(akMenu, "Skyshards")
		Return BSC_Tally.NotCounted()
	EndIf
	Form[] Patches = akWorks.KnownPatches()
	BSC_SkyshardMap Chart = Patches[BSC_Tally.MapRank()] as BSC_SkyshardMap
	If !Chart
		AddMissingPatch(akMenu, "Skyshards", BSC_SkyshardMap.PatchName())
		Return BSC_Tally.NotCounted()
	EndIf
	Int[] Found = Chart.CountHolds()
	AddSum(akMenu, "Skyshards", Found, "The map of the Skyshard Arcanaeum, in the middle of the Great Library, lights each Skyshard that you have absorbed. Its lectern explains it.")
	Return Found
EndFunction

; ---- Gardens

Function Gardens(BSC_ConfigMenu akMenu) Global
	akMenu.AddHeaderOption("Beds planted")
	FormList Later = BSC_Additions.LaterPurchases()
	Form[] All = new Form[1] ; with nothing in it, should the list not be there
	If Later
		All = Later.ToArray()
	EndIf
	BSC_Gardens Whole
	Int Index = 0
	While Index < All.Length
		BSC_GardenPart Part = All[Index] as BSC_GardenPart
		If Part
			ShowPart(akMenu, Part)
			BSC_GardenBed Bed = None
			If !Whole
				Bed = Part.Beds.GetAt(0) as BSC_GardenBed
			EndIf
			If Bed
				Whole = Bed.Gardens
			EndIf
		EndIf
		Index += 1
	EndWhile
	If !Whole
		akMenu.AddGrey("Terraced Gardens", NotReady())
		Return
	EndIf

	akMenu.SetCursorPosition(1)
	akMenu.AddHeaderOption("Harvest")
	akMenu.AddPurchase(Whole.Gardener)
	If Whole.IsTended()
		akMenu.AddLine("Harvest Store", "Filled every day", "The gardener brings what grows to the Harvest Store, on the lower floor of the Terraced Gardens. It waits for you for up to " + Whole.TendedDays + " days.")
	Else
		akMenu.AddLine("Harvest Store", "Needs the gardener", "Without the gardener, you pick the plants yourself. They grow again every three days.")
	EndIf
EndFunction

Function ShowPart(BSC_ConfigMenu akMenu, BSC_GardenPart akPart) Global
	If akPart.IsOwned()
		akMenu.AddLine(akPart.GetTitle(), akPart.CountPlanted() + " of " + akPart.CountBeds(), "Activate a bare bed to plant it, or the planting plan of this part to plant all of them at once.")
	Else
		akMenu.AddGrey(akPart.GetTitle(), NotBuilt())
	EndIf
EndFunction

; ---- Settings

; What an option of the developer still changes: it may have been left on before those pages were hidden. Empty when nothing is.
String Function LeftOn(BSC_ConfigMenu akMenu) Global
	Bool Free = BSC_Works.Get().AllFree.GetValueInt() == 1
	Bool Preview = akMenu.IsPreviewing() || BSC_Uniques.IsPreviewing() || BSC_Library.IsPreviewing()
	If Free && Preview
		Return "Free prices, previews"
	ElseIf Free
		Return "Free prices"
	ElseIf Preview
		Return "Previews"
	EndIf
	Return ""
EndFunction

String Function AboutLeftOn() Global
	Return "Prices read 0, or rooms show what you do not own. To switch it off: close this menu, type set BSC_DevMenu to 1 in the console, then open the page Developer. Set it back to 0 afterwards."
EndFunction

; ---- Purchases

; What a page says of a purchase: that it is there, what it waits for, or its price.
String Function StateOf(BSC_Purchase akPurchase) Global
	BSC_Person Who = akPurchase as BSC_Person
	If akPurchase.IsOwned()
		If Who || akPurchase as BSC_Merchant
			Return "Hired"
		ElseIf akPurchase as BSC_Section
			Return "Built"
		EndIf
		Return "Yours"
	ElseIf Who && Who.Quarters && !Who.Quarters.IsOwned()
		Return "Needs " + Who.Quarters.GetTitle()
	EndIf
	Return akPurchase.GetPrice() + " gold"
EndFunction

; Where to go for it.
String Function AboutPurchase(BSC_Purchase akPurchase) Global
	If akPurchase as BSC_ThemeElement
		Return AboutElement(akPurchase as BSC_ThemeElement)
	ElseIf akPurchase as BSC_Merchant
		If akPurchase.IsOwned()
			Return "At work in the crafting wing."
		EndIf
		Return "A contract lies on the empty counter, in the crafting wing: activate it to hire."
	ElseIf akPurchase as BSC_Person
		Return AboutPerson(akPurchase as BSC_Person)
	ElseIf akPurchase.IsOwned()
		Return "Built. The boards that closed it are gone."
	EndIf
	Return "To build it, activate its boards: " + WhereIs(akPurchase.GetTitle()) + "."
EndFunction

String Function AboutPerson(BSC_Person akPerson) Global
	If akPerson.IsOwned()
		Return "Hired for good: nobody asks for wages. The castle accounts, on the desk of the Company Hall, call them there or end the contract."
	ElseIf akPerson.Quarters && !akPerson.Quarters.IsOwned()
		Return "Works or sleeps in a section that is not built. First build the " + akPerson.Quarters.GetTitle() + "."
	EndIf
	BSC_Purchase Hall = CompanyHall()
	If Hall && !Hall.IsOwned()
		Return "People are hired from the notice boards of the Company Hall. First build the Company Hall."
	EndIf
	Return "To hire, activate the page of this person on the notice boards of the Company Hall. The price is paid once."
EndFunction

BSC_Purchase Function CompanyHall() Global
	BSC_Purchase[] Sections = BSC_Works.Get().Sections
	Int Index = Sections.Length
	While Index > 0
		Index -= 1
		If Sections[Index].GetTitle() == "Company Hall"
			Return Sections[Index]
		EndIf
	EndWhile
	Return None
EndFunction

String Function AboutElement(BSC_ThemeElement akElement) Global
	If akElement.IsOwned()
		Return "Yours for good. It shows while the castle follows this theme."
	EndIf
	BSC_Purchase Missing = akElement.FirstMissing()
	If Missing
		Return "It stands in a section that is not built. First build the " + Missing.GetTitle() + "."
	EndIf
	Return "Its ledger is in the showroom while the castle follows this theme. The door is in the north alcove of the entrance corridor, before the throne room."
EndFunction

; The boards of a section, by its title: a title never changes once delivered.
String Function WhereIs(String asSection) Global
	If asSection == "Company Hall"
		Return "middle door of the east wall of the throne room"
	ElseIf asSection == "Dining Hall"
		Return "south door of the throne room"
	ElseIf asSection == "West Guest Rooms" || asSection == "East Guest Rooms"
		Return "beside the baths of the Dining Hall"
	ElseIf asSection == "Private Chambers"
		Return "north-east and south-east doors of the throne room"
	ElseIf asSection == "Underkeep"
		Return "trapdoor of the throne room"
	ElseIf asSection == "Garden"
		Return "in the corridor of the Private Chambers"
	ElseIf asSection == "Guard House" || asSection == "Stables" || asSection == "Gatehouse"
		Return OnItsDoor()
	ElseIf asSection == "VIP Quarters"
		Return "east end of the armory"
	ElseIf asSection == "Deep Armory"
		Return "back wall of the armory, left of the door of the crafting wing"
	ElseIf asSection == "Great Library"
		Return "back wall of the armory, right of the door of the crafting wing"
	ElseIf asSection == "Kitchen Garden"
		Return "elven door on the north side of the Garden"
	EndIf
	Return "on its building site, in the Terraced Gardens"
EndFunction

String Function OnItsDoor() Global
	Return "outside, on its door"
EndFunction

; ---- What several pages ask

Bool Function IsArmoryBuilt() Global
	BSC_Uniques Uniques = BSC_Uniques.Get()
	Return Uniques && Uniques.IsBuilt()
EndFunction

Bool Function IsLibraryBuilt() Global
	BSC_Library Library = BSC_Library.Get()
	Return Library && Library.IsBuilt()
EndFunction

; What BSC_Library.KnownSections answers, or a sum of two numbers that is not counted: while the library is not built, or before every shelf has counted.
Int[] Function Shelves(Bool abEach) Global
	If IsLibraryBuilt()
		Int[] Known = BSC_Library.Get().KnownSections(abEach)
		If BSC_Tally.IsKnown(Known)
			Return Known
		EndIf
	EndIf
	Return BSC_Tally.NotCounted()
EndFunction

Bool Function HasVipRoom(BSC_Works akWorks) Global
	Int Index = akWorks.Sections.Length
	While Index > 0
		Index -= 1
		If akWorks.Sections[Index] as BSC_VipSection
			Return akWorks.Sections[Index].IsOwned()
		EndIf
	EndWhile
	Return False
EndFunction

; ---- Lines

; aiSum starts with what the player has, then what there is. Below 0, or None from a script that answers so: not counted yet.
Function AddSum(BSC_ConfigMenu akMenu, String asText, Int[] aiSum, String asAbout) Global
	If !BSC_Tally.IsKnown(aiSum)
		AddCounting(akMenu, asText)
	Else
		akMenu.AddLine(asText, aiSum[0] + " of " + aiSum[1], asAbout)
	EndIf
EndFunction

; The line of one vault, read straight from it: a page of every collection makes no sum of each, and opens at once.
Function AddVault(BSC_ConfigMenu akMenu, String asText, BSC_CollectionVault akVault, String asAbout) Global
	Int Held = akVault.KnownHeld()
	If Held < 0
		AddCounting(akMenu, asText)
	Else
		akMenu.AddLine(asText, Held + " of " + akVault.KnownTotal(), asAbout)
	EndIf
EndFunction

Function AddCounting(BSC_ConfigMenu akMenu, String asText) Global
	akMenu.AddLine(asText, "Counting...", "The castle counts what it holds for a few seconds after a game is loaded. Time stands still while this menu is open: close the menu for a few seconds, then come back.")
EndFunction

; One of the numbers that go by two.
Int[] Function Pair(Int[] aiPairs, Int aiRank) Global
	Int[] Sum = new Int[2]
	Sum[0] = aiPairs[2 * aiRank]
	Sum[1] = aiPairs[2 * aiRank + 1]
	Return Sum
EndFunction

String Function NotBuilt() Global
	Return "Not built yet"
EndFunction

String Function NotInstalled() Global
	Return "Patch not installed"
EndFunction

; Not greyed out: SkyUI would not tell which patch.
Function AddMissingPatch(BSC_ConfigMenu akMenu, String asText, String asPatch) Global
	akMenu.AddLine(asText, NotInstalled(), "It needs its mod, and the patch " + asPatch + ". Run the installer of Better Skystone Castle again: it offers the patch while that mod is active.")
EndFunction

; A reference that this version has just added to an older save may not have its script yet.
String Function NotReady() Global
	Return "Not ready yet"
EndFunction

; ---- Titles that no record gives to a script. The tests compare them with what the plugins hold.

; In the order of BSC_UniqueVaults.
String[] Function PartTitles() Global
	String[] Titles = new String[6]
	Titles[0] = "Men and Guilds"
	Titles[1] = "Ancient Nords"
	Titles[2] = "Elves, Orcs and Dwemer"
	Titles[3] = "Vampires and Dawnguard"
	Titles[4] = "Dragons and their Priests"
	Titles[5] = "Princes of Oblivion"
	Return Titles
EndFunction

; In the order of the shelves.
String[] Function ShelfTitles() Global
	String[] Titles = new String[13]
	Titles[0] = "Histories and Chronicles"
	Titles[1] = "Lands, Peoples and Beasts"
	Titles[2] = "Dwemer, Scrolls and Learning"
	Titles[3] = "Gods and Daedra"
	Titles[4] = "Songs, Theatre and Riddles"
	Titles[5] = "Tales and Novels"
	Titles[6] = "The Eighteen Skills"
	Titles[7] = "Journals and Diaries"
	Titles[8] = "Spell Tomes: Alteration"
	Titles[9] = "Spell Tomes: Conjuration"
	Titles[10] = "Spell Tomes: Destruction"
	Titles[11] = "Spell Tomes: Illusion"
	Titles[12] = "Spell Tomes: Restoration"
	Return Titles
EndFunction

; In the order of BSC_SKY_Zones.
String[] Function HoldTitles() Global
	String[] Titles = new String[9]
	Titles[0] = "Falkreath"
	Titles[1] = "The Reach"
	Titles[2] = "Haafingar"
	Titles[3] = "Hjaalmarch"
	Titles[4] = "Whiterun"
	Titles[5] = "The Pale"
	Titles[6] = "Winterhold"
	Titles[7] = "Eastmarch"
	Titles[8] = "The Rift"
	Return Titles
EndFunction

; In the order of the menu of the war table.
String[] Function DestinationTitles() Global
	String[] Titles = new String[5]
	Titles[0] = "Hunt in the wilds"
	Titles[1] = "Bandit camp"
	Titles[2] = "Dwemer ruin"
	Titles[3] = "Draugr barrow"
	Titles[4] = "Dragon's lair"
	Return Titles
EndFunction
