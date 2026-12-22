ScriptName BSC_Atmosphere Extends Quest
{The air of the rooms that the themes change: fog and lighting. Each room sees to itself when the player arrives (BSC_RoomAir); this quest does it
for the one he is in, when a purchase, a theme or a loaded game changes it around him.}

FormList Property Rooms Auto
{The BSC_RoomAir reference of each room that a theme changes. Maybe empty.}

; BSC_AtmosphereQuest: the literal is checked against the plugin by the audit and check-repo.
BSC_Atmosphere Function Get() Global
	Return Game.GetFormFromFile(0x0F0003, BSC_Hall.PluginName()) as BSC_Atmosphere
EndFunction

Function Apply()
	Cell Here = Game.GetPlayer().GetParentCell()
	If !Here || !Rooms
		Return
	EndIf
	Int Index = Rooms.GetSize()
	While Index > 0
		Index -= 1
		BSC_RoomAir Room = Rooms.GetAt(Index) as BSC_RoomAir
		If Room && Room.GetParentCell() == Here
			Room.Apply()
		EndIf
	EndWhile
EndFunction
