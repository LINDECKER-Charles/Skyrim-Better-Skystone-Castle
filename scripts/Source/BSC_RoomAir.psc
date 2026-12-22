ScriptName BSC_RoomAir Extends ObjectReference
{Gives a room the air of the theme the castle shows, each time the room is built around the player. Nothing says that the game keeps it in a save:
it is given again each time.}

FormList Property Airs Auto
{BSC_Air references: the room as built, then one per theme that changes it.}

Bool Changed ; a theme has given its air at least once: the room as built must then be given back, not left alone

Event OnCellAttach()
	Apply()
EndEvent

; A room that no theme ever changed keeps whatever the game, or another mod, gives it.
Function Apply()
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	Cell Room = GetParentCell()
	If !Themes || !Room || !Airs
		Return
	EndIf
	BSC_Air Wanted = None
	Int Index = Airs.GetSize()
	While Index > 1 && !Wanted
		Index -= 1
		BSC_Air Air = Airs.GetAt(Index) as BSC_Air
		If Air && Air.Element && Themes.IsShown(Air.Element)
			Wanted = Air
		EndIf
	EndWhile
	If Wanted
		Changed = True
	ElseIf Changed
		Wanted = Airs.GetAt(0) as BSC_Air
	EndIf
	If Wanted
		Wanted.Dress(Room)
	EndIf
EndFunction
