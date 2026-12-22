ScriptName BSC_SkyTravel Extends BSC_Usable
{Capital on the map of the Skyshard Observatory: the stars take the player there, for free.}

ObjectReference Property Destination Auto
Message Property ConfirmMessage Auto
{The first button leaves, any other one stays.}
Message Property CannotTravelMessage Auto
{The game refuses to travel in a fight, or with too heavy a load.}

Function Use()
	If !BSC_Travel.IsFree(Game.GetPlayer())
		CannotTravelMessage.Show()
	ElseIf ConfirmMessage.Show() == 0
		BSC_Travel.TakePlayerTo(Destination)
	EndIf
EndFunction
