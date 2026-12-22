ScriptName BSC_SkyTravel Extends BSC_Usable
{Capital on the map of the Skyshard Observatory: the stars take the player there, for free.}

ObjectReference Property Destination Auto
Message Property ConfirmMessage Auto
{The first button leaves, any other one stays.}
Message Property CannotTravelMessage Auto
{The game refuses to travel in a fight, or with too heavy a load.}
BSC_SkyReturn Property WayBack Auto
{The star that brings the player back, waiting at the other end.}

; The star goes first: the room darkens and hides this map as soon as the player leaves it.
Function Use()
	If !BSC_Travel.IsFree(Game.GetPlayer())
		CannotTravelMessage.Show()
	ElseIf ConfirmMessage.Show() == 0
		WayBack.WaitAt(Destination)
		BSC_Travel.TakePlayerTo(Destination)
	EndIf
EndFunction
