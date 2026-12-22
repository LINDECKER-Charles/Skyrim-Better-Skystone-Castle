ScriptName BSC_SkyshardMap Extends ObjectReference
{Map of Skyrim on which every absorbed Skyshard lights up. Read only: it never changes anything in Skyshards.}

FormList Property Shards Auto
{Every placed Skyshard.}
FormList Property Lights Auto
{The lit crystal of each Skyshard, in the order of Shards. At most 128: the size of a Papyrus array.}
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

; What the crystals must show. A pass reads them as it goes, so two passes that cross set the same state.
Bool Shown = False
Bool Previewing = False
; A pass stops as soon as a newer one starts: the newest covers every crystal.
Int Generation = 0
; Light() calls so far: a state read from the room must not override a newer one that the room gave meanwhile.
Int Requests = 0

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

; Called by the Skyshard Observatory when the player walks in, and when the room goes dark again.
Function Light(Bool abLit)
	Requests += 1
	Shown = abLit
	If abLit
		Previewing = BSC_Hall.IsPreviewing()
	EndIf
	Prepare()
	CatchUp(False)
	Show()
EndFunction

; A map that is not in the observatory is always lit. abAgain checks every absorbed Skyshard again.
Function Update(Bool abAgain)
	Int Asked = Requests
	Bool Lit = !BSC_SkyRoom.IsDark(Self)
	If Asked == Requests
		Shown = Lit
	EndIf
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

; The holds first: nine zones, two calls each. Then the crystals to show, so that the map fills up as fast as the game enables them; then
; all the others are hidden, even those already hidden, so that a pass cut short leaves nothing behind.
Function Show()
	Generation += 1
	Int Mine = Generation
	ShowZones(Mine)
	Int Index = 0
	While Index < Count && Mine == Generation
		If Shown && (Previewing || Found[Index])
			Crystals[Index].EnableNoWait(True)
		EndIf
		Index += 1
	EndWhile
	Index = 0
	While Index < Count && Mine == Generation
		If !(Shown && (Previewing || Found[Index]))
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
	Int Index = Holds.GetSize()
	While Index > 0 && aiMine == Generation
		Index -= 1
		BSC_SkyZone Zone = Holds.GetAt(Index) as BSC_SkyZone
		If Zone
			Zone.Show(Found, Shown, Previewing)
		EndIf
	EndWhile
EndFunction
