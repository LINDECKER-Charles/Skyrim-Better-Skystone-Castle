ScriptName BSC_Tally Hidden
{How far each collection is, for the configuration menu. Each chest keeps its own count: a page only adds them up. A sum is two numbers, what the player has
then what there is; the first one is below 0 while a chest has not counted yet.}

; Once after each load, away from any page: some seconds, one thing after the other. What it reads is then kept up to date as it changes.
Function ReadAll() Global
	Bool[] Installed = FindInstalled()
	Form[] Patches = FindPatches(Installed)
	Int Tries = 50
	While Tries > 0 && !AreThere(Patches, Installed)
		Tries -= 1
		Utility.Wait(0.1)
		Patches = FindPatches(Installed)
	EndWhile
	BSC_Works.Get().KeepPatches(Patches)
	Int Index = Patches.Length
	While Index > 0
		Index -= 1
		Read(Patches[Index] as BSC_CollectionVault)
	EndWhile
	If Patches[MapRank()]
		(Patches[MapRank()] as BSC_SkyshardMap).ReadHolds()
	EndIf
	Form[] Vaults = BSC_Uniques.Vaults().ToArray()
	Index = Vaults.Length
	While Index > 0
		Index -= 1
		Read(Vaults[Index] as BSC_CollectionVault)
	EndWhile
	BSC_Library Library = BSC_Library.Get()
	If Library
		Library.ReadShelves()
		Library.CountPapers()
	EndIf
	ReadNames()
	Beds(BSC_Additions.LaterPurchases())
	CountOwned()
EndFunction

; What was bought. Both keep their answer until the next purchase.
Function CountOwned() Global
	BSC_Works.Get().CountPurchases()
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes
		BSC_Theme Active = Themes.ThemeNumber(Themes.ActiveTheme())
		If Active
			Active.OwnedCount()
		EndIf
	EndIf
EndFunction

Function Read(BSC_CollectionVault akVault) Global
	If akVault
		akVault.ReadChest()
	EndIf
EndFunction

Function ReadNames() Global
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	Int Number = 0
	If Themes
		Number = Themes.Themes.GetSize()
	EndIf
	While Number > 0
		BSC_Theme Theme = Themes.ThemeNumber(Number)
		If Theme
			Theme.ReadNames()
			Theme.OwnedCount()
		EndIf
		Number -= 1
	EndWhile
EndFunction

; ---- The sums

; False for a sum that is not counted yet, whichever way it says so.
Bool Function IsKnown(Int[] aiSum) Global
	Return aiSum && aiSum[0] >= 0
EndFunction

; The sum of what is not counted yet. A list, where the scripts once answered None: the game cannot cast that into one.
Int[] Function NotCounted() Global
	Int[] Sum = new Int[2]
	Sum[0] = -1
	Return Sum
EndFunction

; Once below 0, it stays there: part of a count is not a count.
Function Join(Int[] akSum, Int aiHeld, Int aiTotal) Global
	If aiHeld < 0
		akSum[0] = -1
	ElseIf akSum[0] >= 0
		akSum[0] = akSum[0] + aiHeld
	EndIf
	akSum[1] = akSum[1] + aiTotal
EndFunction

Int[] Function Uniques(Form[] akVaults) Global
	Int[] Sum = new Int[2]
	Int Index = akVaults.Length
	While Index > 0
		Index -= 1
		BSC_UniqueVault Vault = akVaults[Index] as BSC_UniqueVault
		If Vault
			Join(Sum, Vault.KnownHeld(), Vault.KnownTotal())
		EndIf
	EndWhile
	Return Sum
EndFunction

Int[] Function Replicas(Form[] akVaults) Global
	Int[] Sum = new Int[2]
	Int Index = akVaults.Length
	While Index > 0
		Index -= 1
		BSC_UniqueVault Vault = akVaults[Index] as BSC_UniqueVault
		If Vault
			Join(Sum, Vault.KnownReplicas(), Vault.KnownReplicaTotal())
		EndIf
	EndWhile
	Return Sum
EndFunction

; Of all the collections of other mods that are installed.
Int[] Function Collections(Form[] akPatches) Global
	Int[] Sum = new Int[2]
	Int Index = akPatches.Length
	While Index > 0
		Index -= 1
		BSC_CollectionVault Vault = akPatches[Index] as BSC_CollectionVault ; None for the map
		If Vault
			Join(Sum, Vault.KnownHeld(), Vault.KnownTotal())
		EndIf
	EndWhile
	Return Sum
EndFunction

; Purchases. aiPlace is where the two numbers start in akSums.
Function JoinOwned(Int[] akSums, Int aiPlace, BSC_Purchase[] akPurchases) Global
	Int Index = akPurchases.Length
	While Index > 0
		Index -= 1
		JoinOne(akSums, aiPlace, akPurchases[Index])
	EndWhile
EndFunction

; The same, without the purchases that an earlier list holds.
Function JoinOthers(Int[] akSums, Int aiPlace, BSC_Purchase[] akPurchases, BSC_Purchase[] akBefore) Global
	Int Index = akPurchases.Length
	While Index > 0
		Index -= 1
		If akBefore.Find(akPurchases[Index]) < 0
			JoinOne(akSums, aiPlace, akPurchases[Index])
		EndIf
	EndWhile
EndFunction

; Nothing for a purchase that is not there yet.
Function JoinOne(Int[] akSums, Int aiPlace, BSC_Purchase akPurchase) Global
	If akPurchase
		akSums[aiPlace] = akSums[aiPlace] + (akPurchase.IsOwned() as Int)
		akSums[aiPlace + 1] = akSums[aiPlace + 1] + 1
	EndIf
EndFunction

Function JoinListed(Int[] akSums, Int aiPlace, FormList akPurchases) Global
	If !akPurchases
		Return
	EndIf
	Form[] All = akPurchases.ToArray()
	Int Index = All.Length
	While Index > 0
		Index -= 1
		JoinOne(akSums, aiPlace, All[Index] as BSC_Purchase)
	EndWhile
EndFunction

; Of the parts of the Terraced Gardens, among the later purchases.
Int[] Function Beds(FormList akPurchases) Global
	Int[] Sum = new Int[2]
	If !akPurchases
		Return Sum
	EndIf
	Form[] All = akPurchases.ToArray()
	Int Index = All.Length
	While Index > 0
		Index -= 1
		BSC_GardenPart Part = All[Index] as BSC_GardenPart
		If Part
			Join(Sum, Part.CountPlanted(), Part.CountBeds())
		EndIf
	EndWhile
	Return Sum
EndFunction

; ---- The patches of other mods, by their rank: the chests of the collections in the order of the menu, and among them the map of the Skyshards. Each patch gives its chest the
; same number. A rank never changes hands: a script that a save stopped halfway may still hold the list of an older version. What is new goes to the end.

Int Function MapRank() Global
	Return 6
EndFunction

; The cheeses of Additional Cheese: in the crafting wing, not in the hall.
Int Function CheeseRank() Global
	Return 10
EndFunction

; How many there are, the map included: the length of every list by rank.
Int Function Ranks() Global
	Return 11
EndFunction

; Asking the game for a record of a plugin that is not there would write to its log.
Bool[] Function FindInstalled() Global
	String[] Names = PatchNames()
	Bool[] Installed = new Bool[11]
	Int Index = Installed.Length
	While Index > 0
		Index -= 1
		Installed[Index] = Game.IsPluginInstalled(Names[Index])
	EndWhile
	Return Installed
EndFunction

; None for a patch that is not installed, or whose chest has no script yet.
Form[] Function FindPatches(Bool[] abInstalled) Global
	Form[] Found = new Form[11]
	If abInstalled[0]
		Found[0] = Game.GetFormFromFile(0x000800, ColorfulPatch()) as BSC_CollectionVault
	EndIf
	If abInstalled[1]
		Found[1] = Game.GetFormFromFile(0x000800, BooksPatch()) as BSC_CollectionVault
	EndIf
	If abInstalled[2]
		Found[2] = Game.GetFormFromFile(0x000800, DuckyPatch()) as BSC_CollectionVault
	EndIf
	If abInstalled[3]
		Found[3] = Game.GetFormFromFile(0x000800, EggsPatch()) as BSC_CollectionVault
	EndIf
	If abInstalled[4]
		Found[4] = Game.GetFormFromFile(0x000800, DollsPatch()) as BSC_CollectionVault
	EndIf
	If abInstalled[5]
		Found[5] = Game.GetFormFromFile(0x000800, TreasuresPatch()) as BSC_CollectionVault
	EndIf
	If abInstalled[MapRank()]
		Found[MapRank()] = BSC_SkyshardMap.Get()
	EndIf
	If abInstalled[7]
		Found[7] = Game.GetFormFromFile(0x000800, GremlinsPatch()) as BSC_CollectionVault
	EndIf
	If abInstalled[8]
		Found[8] = Game.GetFormFromFile(0x000800, StolenPatch()) as BSC_CollectionVault
	EndIf
	If abInstalled[9]
		Found[9] = Game.GetFormFromFile(0x000800, SkullsPatch()) as BSC_CollectionVault
	EndIf
	If abInstalled[CheeseRank()]
		Found[CheeseRank()] = Game.GetFormFromFile(0x000800, CheesePatch()) as BSC_CollectionVault
	EndIf
	Return Found
EndFunction

; What was just added to a save may get its script a moment after the load.
Bool Function AreThere(Form[] akPatches, Bool[] abInstalled) Global
	Int Index = akPatches.Length
	While Index > 0
		Index -= 1
		If abInstalled[Index] && !akPatches[Index]
			Return False
		EndIf
	EndWhile
	Return True
EndFunction

; By rank, as CollectionTitles.
String[] Function PatchNames() Global
	String[] Names = new String[11]
	Names[0] = ColorfulPatch()
	Names[1] = BooksPatch()
	Names[2] = DuckyPatch()
	Names[3] = EggsPatch()
	Names[4] = DollsPatch()
	Names[5] = TreasuresPatch()
	Names[6] = BSC_SkyshardMap.PatchName() ; MapRank
	Names[7] = GremlinsPatch()
	Names[8] = StolenPatch()
	Names[9] = SkullsPatch()
	Names[10] = CheesePatch() ; CheeseRank
	Return Names
EndFunction

; A list of the collections leaves MapRank out: the map is no chest of the hall.
String[] Function CollectionTitles() Global
	String[] Titles = new String[11]
	Titles[0] = "More Colorful Collectibles"
	Titles[1] = "HP Lovecraft Books"
	Titles[2] = "World of Ducky"
	Titles[3] = "Golden Egg Treasure Hunt"
	Titles[4] = "Additional Hearthfire Dolls"
	Titles[5] = "Skyrim's Unique Treasures"
	Titles[6] = "Skyshards"
	Titles[7] = "BadGremlins Collection"
	Titles[8] = "Immersive Stolen Goods"
	Titles[9] = "100 Demon Skulls"
	Titles[10] = "Additional Cheese"
	Return Titles
EndFunction

String Function ColorfulPatch() Global
	Return "BetterSkystoneCastle-MoreColorfulCollectibles.esp"
EndFunction

String Function BooksPatch() Global
	Return "BetterSkystoneCastle-LovecraftBooks.esp"
EndFunction

String Function DuckyPatch() Global
	Return "BetterSkystoneCastle-WorldOfDucky.esp"
EndFunction

String Function EggsPatch() Global
	Return "BetterSkystoneCastle-GoldenEggs.esp"
EndFunction

String Function DollsPatch() Global
	Return "BetterSkystoneCastle-HearthfireDolls.esp"
EndFunction

String Function TreasuresPatch() Global
	Return "BetterSkystoneCastle-UniqueTreasures.esp"
EndFunction

String Function GremlinsPatch() Global
	Return "BetterSkystoneCastle-BadGremlins.esp"
EndFunction

String Function StolenPatch() Global
	Return "BetterSkystoneCastle-StolenGoods.esp"
EndFunction

String Function SkullsPatch() Global
	Return "BetterSkystoneCastle-DemonSkulls.esp"
EndFunction

; In the cheese cellar of the crafting wing, not in the hall.
String Function CheesePatch() Global
	Return "BetterSkystoneCastle-AdditionalCheese.esp"
EndFunction
