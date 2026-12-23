ScriptName BSC_SkyReturn Extends BSC_Usable
{Star that waits where the player lands, and brings them back to the Skyshard Arcanaeum. There is one for the whole world: it stays at the
last landing until it is used, or until the next journey calls it elsewhere. Persistent, and hidden until the first journey.}

Message Property ConfirmMessage Auto
{The first button leaves, any other one stays.}
Message Property CannotTravelMessage Auto

; Beside the way that the landing faces, in sight, at the height of the eyes; Side is in degrees. The landings were chosen with these numbers.
Float Property Away = 130.0 AutoReadOnly
Float Property Side = 35.0 AutoReadOnly
Float Property Height = 90.0 AutoReadOnly

Function WaitAt(ObjectReference akLanding)
	Float Towards = akLanding.GetAngleZ() + Side
	Disable()
	MoveTo(akLanding, Away * Math.Sin(Towards), Away * Math.Cos(Towards), Height, False)
	Enable()
EndFunction

; Where it leads is looked up: a star that a save already met would keep the place that its property gave, in the old observatory.
Function Use()
	If !BSC_Travel.IsFree(Game.GetPlayer())
		CannotTravelMessage.Show()
	ElseIf ConfirmMessage.Show() == 0
		Disable()
		BSC_Travel.MovePartyTo(BSC_Hall.Arcanaeum())
	EndIf
EndFunction
