ScriptName BSC_Section Extends BSC_Purchase
{A part of the castle to be built. Until then boards stand in front of its doors, and the doors that load a cell are blocked.}

ObjectReference[] Property Doors Auto
{Doors that load the section, never the ones that lead out of it: the player must not be locked inside. Left empty when only
inner doors lead there: they are not persistent, and the boards are enough.}

Function Apply()
	Parent.Apply()
	If !Doors
		Return
	EndIf

	Bool Closed = !IsOwned()
	Int Index = Doors.Length
	While Index > 0
		Index -= 1
		Doors[Index].BlockActivation(Closed)
	EndWhile
EndFunction
