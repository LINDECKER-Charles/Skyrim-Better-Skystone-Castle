ScriptName BSC_MissingShard Extends BSC_Usable
{Place of a Skyshard that is still to be found, on the map of the Skyshard Arcanaeum. It shows while the crystal is hidden, and leads nowhere.}

Message Property NotFoundMessage Auto

Function Use()
	NotFoundMessage.Show()
EndFunction
