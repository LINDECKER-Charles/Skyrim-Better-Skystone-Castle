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

; Moves the player with everyone who follows them, which MoveTo does not promise by itself.
Function MovePartyTo(ObjectReference akDestination) Global
	; Listed first: once the player has left, nobody stands around any more.
	Actor[] Followers = FollowersAround()
	Game.GetPlayer().MoveTo(akDestination)
	Int Index = 0
	While Index < Followers.Length && Followers[Index]
		Followers[Index].MoveTo(akDestination)
		Index += 1
	EndWhile
EndFunction

; The followers who stand around the player and were not told to wait, from the first entry on: None ends them.
Actor[] Function FollowersAround() Global
	Actor[] Followers = new Actor[32]
	Int Count = 0
	Cell Place = Game.GetPlayer().GetParentCell()
	Int Index = Place.GetNumRefs(43)
	While Index > 0 && Count < Followers.Length
		Index -= 1
		Actor Who = Place.GetNthRef(Index, 43) as Actor
		If IsComing(Who)
			Followers[Count] = Who
			Count += 1
		EndIf
	EndWhile

	; Outdoors, the cell stops at a border that nobody sees: DialogueFollower knows the ones behind it.
	Quest FollowerQuest = Game.GetFormFromFile(0x0750BA, "Skyrim.esm") as Quest
	Index = FollowerQuest.GetNumAliases()
	While Index > 0 && Count < Followers.Length
		Index -= 1
		ReferenceAlias Slot = FollowerQuest.GetNthAlias(Index) as ReferenceAlias
		If Slot
			Actor Known = Slot.GetReference() as Actor
			If IsComing(Known) && Followers.Find(Known) < 0
				Followers[Count] = Known
				Count += 1
			EndIf
		EndIf
	EndWhile
	Return Followers
EndFunction

; Moves every follower out of a place, even those told to wait.
Function FetchFollowers(Cell akFrom, ObjectReference akDestination) Global
	; Someone out in the world may be in no cell either.
	If !akFrom
		Return
	EndIf

	; Those of every follower mod, when the player is there too: a cell that is not loaded has nobody.
	Int Index = akFrom.GetNumRefs(43)
	While Index > 0
		Index -= 1
		Actor Who = akFrom.GetNthRef(Index, 43) as Actor
		If Who && Who != Game.GetPlayer() && Who.IsPlayerTeammate()
			Who.MoveTo(akDestination)
		EndIf
	EndWhile

	; From afar, only DialogueFollower tells who they are.
	Quest FollowerQuest = Game.GetFormFromFile(0x0750BA, "Skyrim.esm") as Quest
	Index = FollowerQuest.GetNumAliases()
	While Index > 0
		Index -= 1
		ReferenceAlias Slot = FollowerQuest.GetNthAlias(Index) as ReferenceAlias
		If Slot
			Actor Known = Slot.GetReference() as Actor
			If Known && Known.GetParentCell() == akFrom
				Known.MoveTo(akDestination)
			EndIf
		EndIf
	EndWhile
EndFunction

Bool Function IsComing(Actor akWho) Global
	Return akWho && akWho.Is3DLoaded() && !akWho.IsDead() && akWho.IsPlayerTeammate() && akWho.GetActorValue("WaitingForPlayer") == 0.0
EndFunction
