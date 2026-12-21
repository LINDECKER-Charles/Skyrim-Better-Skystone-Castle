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
	Actor Player = Game.GetPlayer()
	If Player.IsInCombat() || Player.GetActorValue("InventoryWeight") > Player.GetActorValue("CarryWeight")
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

	ObjectReference Destination = Destinations[Choice]
	Game.FastTravel(Destination)
	; Something else forbids to travel: the fare is paid, the player must arrive.
	If Player.GetDistance(Destination) > 10000.0 || Player.IsInInterior()
		Player.MoveTo(Destination)
	EndIf
	Return True
EndFunction
