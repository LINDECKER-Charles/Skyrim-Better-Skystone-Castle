ScriptName BSC_Fixture Extends ObjectReference
{Piece that a later version of the mod may put elsewhere. A save keeps it where it first met it: the linked marker is where the
installed version wants it.}

; What has no model, the box of a mannequin, never loads: it only comes with its cell.
Event OnCellAttach()
	GoBack(Self)
EndEvent

Event OnLoad()
	GoBack(Self)
EndEvent

Function GoBack(ObjectReference Piece) Global
	ObjectReference Spot = Piece.GetLinkedRef()
	If Spot && (Piece.GetDistance(Spot) > 1.0 || IsTurned(Piece, Spot))
		Piece.MoveTo(Spot)
	EndIf
EndFunction

; What was frozen in place reads 270 where the plugin says -90: a whole turn is no difference.
Bool Function IsTurned(ObjectReference Piece, ObjectReference Spot) Global
	Float Apart = Math.abs(Piece.GetAngleZ() - Spot.GetAngleZ())
	Return Apart > 1.0 && Math.abs(Apart - 360.0) > 1.0
EndFunction
