ScriptName BSC_LibraryChest Extends ObjectReference
{A container of the Great Library. A save keeps it, with what it holds, where it first met it: the linked marker is where this version of the room wants it.}

Event OnCellAttach()
	ReturnToSpot()
EndEvent

Function ReturnToSpot()
	ObjectReference Spot = GetLinkedRef()
	If Spot && GetDistance(Spot) > 1.0
		MoveTo(Spot)
	EndIf
EndFunction
