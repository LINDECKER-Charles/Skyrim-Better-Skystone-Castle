ScriptName BSC_Tally Hidden
{How far each collection is, for the configuration menu. Each chest keeps its own count: a page only adds them up. A sum is two numbers, what the player has
then what there is; the first one is below 0 while a chest has not counted yet.}

; Once after each load, away from any page: some seconds, one thing after the other. What it reads is then kept up to date as it changes.
Function ReadAll() Global
	Form[] Patches = FindPatches()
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
	EndIf
	ReadNames()
	Beds(BSC_Additions.LaterPurchases())
	BSC_Works.Get().CountPurchases()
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

Int[] Function Of(BSC_CollectionVault akVault) Global
	Int[] Sum = new Int[2]
	Join(Sum, akVault.KnownHeld(), akVault.KnownTotal())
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
	Int Index = MapRank()
	While Index > 0
		Index -= 1
		BSC_CollectionVault Vault = akPatches[Index] as BSC_CollectionVault
		If Vault
			Join(Sum, Vault.KnownHeld(), Vault.KnownTotal())
		EndIf
	EndWhile
	Return Sum
EndFunction

; Purchases, without those that another list holds, or None. aiPlace is where the two numbers start in akSums.
Function JoinOwned(Int[] akSums, Int aiPlace, BSC_Purchase[] akPurchases, BSC_Purchase[] akBefore) Global
	Int Held = 0
	Int All = 0
	Int Index = akPurchases.Length
	While Index > 0
		Index -= 1
		BSC_Purchase Purchase = akPurchases[Index]
		If Purchase && (!akBefore || akBefore.Find(Purchase) < 0)
			All += 1
			If Purchase.IsOwned()
				Held += 1
			EndIf
		EndIf
	EndWhile
	akSums[aiPlace] = akSums[aiPlace] + Held
	akSums[aiPlace + 1] = akSums[aiPlace + 1] + All
EndFunction

Function JoinListed(Int[] akSums, Int aiPlace, FormList akPurchases) Global
	If !akPurchases
		Return
	EndIf
	Form[] All = akPurchases.ToArray()
	Int Index = All.Length
	While Index > 0
		Index -= 1
		BSC_Purchase Purchase = All[Index] as BSC_Purchase
		If Purchase
			akSums[aiPlace] = akSums[aiPlace] + (Purchase.IsOwned() as Int)
			akSums[aiPlace + 1] = akSums[aiPlace + 1] + 1
		EndIf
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

; ---- The patches of other mods: the chests of the collections in the order of the menu, then the map of the Skyshards. Each patch gives its chest the same number.

Int Function MapRank() Global
	Return 6
EndFunction

; None stands for a patch that is not installed. Asking the game for a record of a plugin that is not there would write to its log.
Form[] Function FindPatches() Global
	Form[] Found = new Form[7]
	If Game.IsPluginInstalled(ColorfulPatch())
		Found[0] = Game.GetFormFromFile(0x000800, ColorfulPatch()) as BSC_CollectionVault
	EndIf
	If Game.IsPluginInstalled(BooksPatch())
		Found[1] = Game.GetFormFromFile(0x000800, BooksPatch()) as BSC_CollectionVault
	EndIf
	If Game.IsPluginInstalled(DuckyPatch())
		Found[2] = Game.GetFormFromFile(0x000800, DuckyPatch()) as BSC_CollectionVault
	EndIf
	If Game.IsPluginInstalled(EggsPatch())
		Found[3] = Game.GetFormFromFile(0x000800, EggsPatch()) as BSC_CollectionVault
	EndIf
	If Game.IsPluginInstalled(DollsPatch())
		Found[4] = Game.GetFormFromFile(0x000800, DollsPatch()) as BSC_CollectionVault
	EndIf
	If Game.IsPluginInstalled(TreasuresPatch())
		Found[5] = Game.GetFormFromFile(0x000800, TreasuresPatch()) as BSC_CollectionVault
	EndIf
	If Game.IsPluginInstalled(BSC_SkyshardMap.PatchName())
		Found[MapRank()] = BSC_SkyshardMap.Get()
	EndIf
	Return Found
EndFunction

String[] Function CollectionTitles() Global
	String[] Titles = new String[6]
	Titles[0] = "More Colorful Collectibles"
	Titles[1] = "HP Lovecraft Books"
	Titles[2] = "World of Ducky"
	Titles[3] = "Golden Egg Treasure Hunt"
	Titles[4] = "Additional Hearthfire Dolls"
	Titles[5] = "Skyrim's Unique Treasures"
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
