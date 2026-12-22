ScriptName BSC_Travel Hidden
{Journeys from the castle to a marker of the world, by road or by the stars: the same rules as the map of the game.}

; The game refuses to travel in a fight, or with too heavy a load.
Bool Function IsFree(Actor akTraveler) Global
	Return !akTraveler.IsInCombat() && akTraveler.GetActorValue("InventoryWeight") <= akTraveler.GetActorValue("CarryWeight")
EndFunction

; Followers come along with FastTravel. When something else forbids to travel, the player arrives all the same.
Function TakePlayerTo(ObjectReference akDestination) Global
	Actor Player = Game.GetPlayer()
	Game.FastTravel(akDestination)
	If Player.GetDistance(akDestination) > 10000.0 || Player.IsInInterior()
		Player.MoveTo(akDestination)
	EndIf
EndFunction
