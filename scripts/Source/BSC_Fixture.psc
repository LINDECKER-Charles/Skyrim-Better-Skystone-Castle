ScriptName BSC_Fixture Extends ObjectReference
{Piece that a later version of the mod may put elsewhere. A save keeps it where it first met it: the linked marker is where the
installed version wants it.}

Event OnLoad()
	ObjectReference Spot = GetLinkedRef()
	If Spot && (GetDistance(Spot) > 1.0 || Math.abs(GetAngleZ() - Spot.GetAngleZ()) > 1.0)
		MoveTo(Spot)
	EndIf
EndEvent
