ScriptName BSC_Air Extends ObjectReference
{The air of a room, whole: fog, and what lights it. As built, or as a theme makes it. It holds data and writes it on a cell; BSC_RoomAir decides
which one. New values come on a new reference: a save would keep the former ones for this one.}

BSC_ThemeElement Property Element Auto
{Shows while the castle shows this element. None for the room as built.}
Float Property FogNear Auto
Float Property FogFar Auto
Float Property FogPower Auto
Int[] Property FogColors Auto
{Red, green and blue near the player, then in the distance.}
Form Property Template Auto
{Lighting template. A plain Form: the game itself has no script for these, only powerofthree's Papyrus Extender.}

; The game only takes a fog for a room without a sky.
Function Dress(Cell akRoom)
	akRoom.SetFogPlanes(FogNear, FogFar)
	akRoom.SetFogPower(FogPower)
	akRoom.SetFogColor(FogColors[0], FogColors[1], FogColors[2], FogColors[3], FogColors[4], FogColors[5])
	If Template && BSC_Glass.IsSupported()
		BSC_CellLight.Set(akRoom, Template)
	EndIf
EndFunction
