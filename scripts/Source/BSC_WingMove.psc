ScriptName BSC_WingMove Extends BSC_LastVisit
{Moves the player into the crafting wing that was rebuilt with new walls. What he puts his things in is where it was, or follows its marker: this only carries what lies
about, under a wall of today or over the void, to one place by the entrance of the sorting hall. It works once, the first time that the wing is there with this version. Whatever
stops it, each thing is where it was or by the entrance, and the next visit goes on. Chest is a mere marker: nothing goes into anything. It stands where whoever comes in arrives.
The merchants of the wing and the fence go back to their stalls instead, once more in a save where an earlier build of this move sent them to the entrance.}

Bool Property Seated Auto Hidden
{The keepers stood at their stalls once the move was done. False in a save made before.}

; None of these relies on an initial value.
Float PlaceX
Float PlaceY
Float PlaceZ
Int Told ; how many of the things laid down he heard of

BSC_WingMove Function Get() Global
	Return Game.GetFormFromFile(0x0F03C0, BSC_Hall.PluginName()) as BSC_WingMove
EndFunction

; For whoever hears that a game was loaded: a save made inside may stand in a wall, or over the void.
Function Loaded()
	If !Done && IsHere()
		Game.GetPlayer().MoveTo(Self)
		RegisterForSingleUpdate(1.0)
	EndIf
	Seat()
EndFunction

Function Begin()
	Parent.Begin()
	Seat()
EndFunction

; Looked up by number, not given as a property: a save that already holds this script keeps the properties it had.
ObjectReference[] Function Keepers()
	ObjectReference[] Found = new ObjectReference[7]
	Found[0] = Game.GetFormFromFile(0x0101C2, BSC_Hall.PluginName()) as ObjectReference ; enchanter
	Found[1] = Game.GetFormFromFile(0x0101CB, BSC_Hall.PluginName()) as ObjectReference ; apothecary
	Found[2] = Game.GetFormFromFile(0x0101D4, BSC_Hall.PluginName()) as ObjectReference ; smith
	Found[3] = Game.GetFormFromFile(0x0101DD, BSC_Hall.PluginName()) as ObjectReference ; armorer
	Found[4] = Game.GetFormFromFile(0x0101E6, BSC_Hall.PluginName()) as ObjectReference ; cook
	Found[5] = Game.GetFormFromFile(0x0101EF, BSC_Hall.PluginName()) as ObjectReference ; treasurer
	Found[6] = Game.GetFormFromFile(0x026122, BSC_Hall.PluginName()) as ObjectReference ; fence
	Return Found
EndFunction

; Once in each game, after the move: an earlier build of it sent them to the entrance with everyone else. Whoever is not loaded goes all the same.
Function Seat()
	If !Done || Seated
		Return
	EndIf
	ObjectReference[] Found = Keepers()
	Int Index = Found.Length
	While Index > 0
		Index -= 1
		If Found[Index]
			Found[Index].MoveToMyEditorLocation()
		EndIf
	EndWhile
	Seated = True
EndFunction

Function Carry(Cell akRoom, Int aiVisit)
	PlaceX = Chest.GetPositionX()
	PlaceY = Chest.GetPositionY()
	PlaceZ = Chest.GetPositionZ()
	Parent.Carry(akRoom, aiVisit)
EndFunction

; What was laid down here already stays.
Bool Function IsInside(ObjectReference akPiece)
	Float East = akPiece.GetPositionX() - PlaceX
	Float North = akPiece.GetPositionY() - PlaceY
	Float Up = akPiece.GetPositionZ() - PlaceZ
	Return East < 0.0 || East > 300.0 || North < 0.0 || North > 300.0 || Up < -50.0 || Up > 400.0
EndFunction

; To the entrance of the wing, but the keepers: each to his stall.
Function SendPeople(Cell akRoom, Int aiVisit)
	ObjectReference[] Found = Keepers()
	Int Index = akRoom.GetNumRefs(43)
	While Index > 0 && Continues(aiVisit)
		Index -= 1
		ObjectReference Who = akRoom.GetNthRef(Index, 43)
		If Who && Who != Game.GetPlayer() && !(Who as MannequinActivatorSCRIPT)
			If Found.Find(Who) >= 0
				Who.MoveToMyEditorLocation()
			Else
				Who.MoveTo(Self)
			EndIf
		EndIf
	EndWhile
EndFunction

; Nobody who left nothing there hears of it.
Function Tell()
	If Laid > Told
		Told = Laid
		Debug.Notification("What lay about in the crafting wing is by the entrance of the sorting hall.")
	EndIf
EndFunction

Function TellWithoutSkse()
	Debug.Notification("Without SKSE64, what lay about in the former crafting wing stays where it was.")
EndFunction
