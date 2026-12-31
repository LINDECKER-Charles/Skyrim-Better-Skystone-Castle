ScriptName BSC_WingMove Extends BSC_LastVisit
{Moves the player into the crafting wing that was rebuilt with new walls. What he puts his things in is where it was, or follows its marker: this only carries what lies
about, under a wall of today or over the void, to one place by the entrance of the sorting hall. It works once, the first time that the wing is there with this version. Whatever
stops it, each thing is where it was or by the entrance, and the next visit goes on. Chest is a mere marker: nothing goes into anything. It stands where whoever comes in arrives.}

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

; To the entrance of the wing.
Function SendPeople(Cell akRoom, Int aiVisit)
	Int Index = akRoom.GetNumRefs(43)
	While Index > 0 && Continues(aiVisit)
		Index -= 1
		ObjectReference Who = akRoom.GetNthRef(Index, 43)
		If Who && Who != Game.GetPlayer() && !(Who as MannequinActivatorSCRIPT)
			Who.MoveTo(Self)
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
