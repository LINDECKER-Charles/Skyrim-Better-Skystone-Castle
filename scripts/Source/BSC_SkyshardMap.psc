ScriptName BSC_SkyshardMap Extends ObjectReference
{Map of the Skyshard Arcanaeum, on which every absorbed Skyshard lights up. Read only: it never changes anything in Skyshards.}

FormList Property Shards Auto
{Every placed Skyshard.}
FormList Property Lights Auto
{The lit crystal of each Skyshard, in the order of Shards. At most 128: the size of a Papyrus array. What stands for a missing one follows its
crystal by itself, the other way round.}
FormList Property AbsorbedShards Auto
{List in which Skyshards records the absorbed ones, in the order they are found.}
Message Property ProgressMessage Auto

; Lights, read once: a pass then costs one call per crystal.
ObjectReference[] Crystals
Int Count = 0
Int Listed = -1
; By index of Shards: absorbed. Filled from AbsorbedShards, of which Handled entries are already read.
Bool[] Found
Int Handled = 0

; What CountHolds answers, and the size of AbsorbedShards that it was worked out from.
Int[] Sums
Int SumsOf

; What the crystals must show. A pass reads it as it goes, so two passes that cross set the same state.
Bool Previewing = False
; A pass stops as soon as a newer one starts: the newest covers every crystal.
Int Generation = 0

Event OnLoad()
	BSC_Hall.SignUp(Self)
	Update(False)
EndEvent

Event OnCellAttach()
	BSC_Hall.SignUp(Self)
	Update(False)
EndEvent

Event OnActivate(ObjectReference akActionRef)
	If akActionRef == Game.GetPlayer()
		Message Text = Guide()
		If !Text
			Text = ProgressMessage
		EndIf
		Text.Show(AbsorbedShards.GetSize(), Shards.GetSize())
		Update(True)
	EndIf
EndEvent

; Called when the preview of the Collection Hall changes.
Function Refresh()
	Update(False)
EndFunction

; abAgain checks every absorbed Skyshard again.
Function Update(Bool abAgain)
	Previewing = BSC_Hall.IsPreviewing()
	Prepare()
	CatchUp(abAgain)
	Show()
EndFunction

; A save made before this version, or a patch whose list changed, starts over.
Function Prepare()
	Int Size = Lights.GetSize()
	If Crystals && Size == Listed
		Return
	EndIf
	Int Kept = Size
	If Kept > 128
		Kept = 128
	EndIf
	ObjectReference[] Read = new ObjectReference[128]
	Int Index = 0
	While Index < Kept
		Read[Index] = Lights.GetAt(Index) as ObjectReference
		Index += 1
	EndWhile
	Crystals = Read
	Count = Kept
	Listed = Size
	Found = new Bool[128]
	Handled = 0
EndFunction

; Skyshards are absorbed out in the world, never while the map is in use. An entry is claimed before it is read, so two calls never read it
; twice; a full check is rebuilt aside, so that a pass running meanwhile still sees what was found.
Function CatchUp(Bool abAgain)
	Int Total = AbsorbedShards.GetSize()
	If abAgain || Total < Handled
		Bool[] Fresh = new Bool[128]
		Int Entry = 0
		While Entry < Total
			Mark(Fresh, AbsorbedShards.GetAt(Entry))
			Entry += 1
		EndWhile
		Found = Fresh
		Handled = Total
		Return
	EndIf
	While Handled < Total
		Int Claimed = Handled
		Handled += 1
		Mark(Found, AbsorbedShards.GetAt(Claimed))
	EndWhile
EndFunction

Function Mark(Bool[] akFound, Form akShard)
	Int Index = Shards.Find(akShard)
	If Index >= 0 && Index < Count
		akFound[Index] = True
	EndIf
EndFunction

; BSC_SKY_MapStand. The patch must be there.
BSC_SkyshardMap Function Get() Global
	Return Game.GetFormFromFile(0x000EC8, PatchName()) as BSC_SkyshardMap
EndFunction

; For the menu: the Skyshards found, then all of them, for the whole map first, then for each hold in the order of Zones. Read from the list of Skyshards itself, since
; Found waits for the player to come near the map. Read again only when that list has grown.
Int[] Function CountHolds()
	If !Sums || SumsOf != AbsorbedShards.GetSize()
		ReadHolds()
	EndIf
	Return Sums
EndFunction

Function ReadHolds()
	Int[] Read = new Int[32]
	Form[] All = Shards.ToArray()
	Form[] Holds = Zones().ToArray()
	Form[] Mine
	Int Absorbed = AbsorbedShards.GetSize()
	If Absorbed > 0
		Mine = AbsorbedShards.ToArray()
	EndIf
	Int Index = Holds.Length
	While Index > 0
		BSC_SkyZone Zone = Holds[Index - 1] as BSC_SkyZone
		If Zone
			Read[2 * Index] = CountFound(Zone.Members, All, Mine)
			Read[2 * Index + 1] = Zone.Members.Length
			Read[0] = Read[0] + Read[2 * Index]
			Read[1] = Read[1] + Read[2 * Index + 1]
		EndIf
		Index -= 1
	EndWhile
	Sums = Read
	SumsOf = Absorbed
EndFunction

Int Function CountFound(Int[] aiMembers, Form[] akAll, Form[] akMine)
	If !akMine
		Return 0
	EndIf
	Int Part = 0
	Int Index = aiMembers.Length
	While Index > 0
		Index -= 1
		Part += (akMine.Find(akAll[aiMembers[Index]]) >= 0) as Int
	EndWhile
	Return Part
EndFunction

String Function PatchName() Global
	Return "BetterSkystoneCastle-Skyshards.esp"
EndFunction

; BSC_SKY_Guide and BSC_SKY_Zones of the patch: looked up, since a map already stored in a save would receive neither a new property nor the
; new value of an old one.
Message Function Guide() Global
	Return Game.GetFormFromFile(0x000BDF, PatchName()) as Message
EndFunction

FormList Function Zones() Global
	Return Game.GetFormFromFile(0x000BDC, PatchName()) as FormList
EndFunction

; BSC_SKY_Golds, in the order of Zones: the golden crystals of each hold, one reference for all of them. None in a patch that does not have it.
FormList Function Golds() Global
	Return Game.GetFormFromFile(0x000FE1, PatchName()) as FormList
EndFunction

; In the order of Zones. Those of the menu are the same, but without SkyUI the menu does not load.
String Function HoldTitle(Int aiHold) Global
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
	Return Titles[aiHold]
EndFunction

; The holds first: nine zones, a few calls each. Then the crystals to show, so that the map fills up as fast as the game enables them; then
; all the others are hidden, even those already hidden, so that a pass cut short leaves nothing behind.
Function Show()
	Generation += 1
	Int Mine = Generation
	ShowZones(Mine)
	Int Index = 0
	While Index < Count && Mine == Generation
		If Previewing || Found[Index]
			Crystals[Index].EnableNoWait(True)
		EndIf
		Index += 1
	EndWhile
	Index = 0
	While Index < Count && Mine == Generation
		If !(Previewing || Found[Index])
			Crystals[Index].DisableNoWait(True)
		EndIf
		Index += 1
	EndWhile
EndFunction

Function ShowZones(Int aiMine)
	FormList Holds = Zones()
	If !Holds
		Return
	EndIf
	FormList Golden = Golds()
	Int Index = Holds.GetSize()
	While Index > 0 && aiMine == Generation
		Index -= 1
		BSC_SkyZone Zone = Holds.GetAt(Index) as BSC_SkyZone
		If Zone
			Zone.Show(Found, Previewing)
			If Golden && Zone.ShowGold(Golden.GetAt(Index) as ObjectReference, Previewing)
				Debug.Notification(HoldTitle(Index) + ": every Skyshard is found. Its crystals turn to gold.")
			EndIf
		EndIf
	EndWhile
EndFunction
