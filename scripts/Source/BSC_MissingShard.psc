ScriptName BSC_MissingShard Extends BSC_Usable
{Place of a Skyshard that is still to be found, on the map of the Skyshard Arcanaeum. It shows while the crystal is hidden, leads nowhere, and tells where to look.}

Message Property NotFoundMessage Auto

Function Use()
	Message Hint = BSC_Hints.OfShard(GetBaseObject())
	If !Hint
		Hint = NotFoundMessage
	EndIf
	Hint.Show()
EndFunction
