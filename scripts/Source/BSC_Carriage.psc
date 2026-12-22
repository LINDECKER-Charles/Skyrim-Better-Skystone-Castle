ScriptName BSC_Carriage Extends BSC_Service
{Book of the stables: the carriage of the castle takes the player to any of the nine capitals.}

Message Property Menu Auto
{Receives the fare. One button per destination, then one to leave.}
ObjectReference[] Property Destinations Auto
Int Property Fare = 50 Auto
Message Property TooPoorMessage Auto
{Receives the fare.}
Message Property CannotTravelMessage Auto
{The game refuses to travel in a fight, or with too heavy a load.}

Bool Function Serve()
	If !BSC_Travel.IsFree(Game.GetPlayer())
		CannotTravelMessage.Show()
		Return False
	EndIf

	Int Choice = Menu.Show(Fare)
	If Choice < 0 || Choice >= Destinations.Length
		Return False
	EndIf
	If !BSC_Purse.Pay(Fare)
		TooPoorMessage.Show(Fare)
		Return False
	EndIf

	BSC_Travel.TakePlayerTo(Destinations[Choice])
	Return True
EndFunction
