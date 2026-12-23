ScriptName BSC_ShardTravel Extends BSC_SkyTravel
{Crystal of a found Skyshard on the map of the Skyshard Arcanaeum: the stars take the player to the place where it was. Read only for Skyshards.}

ObjectReference Property Shard Auto
FormList Property AbsorbedShards Auto
{List in which Skyshards records the absorbed ones.}
Message Property NotFoundMessage Auto

; The preview of the Collection Hall shows every crystal: only the list tells which ones are found.
Function Use()
	If AbsorbedShards.Find(Shard) < 0
		NotFoundMessage.Show()
	Else
		Parent.Use()
	EndIf
EndFunction
