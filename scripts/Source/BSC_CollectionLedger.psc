ScriptName BSC_CollectionLedger Extends ObjectReference
{Register of a collection: puts the player's collectibles on display or hands them back.}

BSC_CollectionVault Property Vault Auto
{Storage chest of the collection.}
Message Property Menu Auto
{Buttons, in order: display my pieces, take everything back, show or hide missing pieces, leave.}
Message Property StoredMessage Auto
Message Property NothingToStoreMessage Auto
Message Property ReturnedMessage Auto

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		Actor Player = Game.GetPlayer()
		If akActionRef != Player
			Return
		EndIf

		GoToState("Busy")
		Handle(Menu.Show(Vault.GetCollectionSize()), Player)
		GoToState("Ready")
	EndEvent
EndState

State Busy
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState

Function Handle(Int aiChoice, Actor akPlayer)
	If aiChoice == 0
		Int Stored = Vault.StoreFrom(akPlayer)
		If Stored > 0
			StoredMessage.Show(Stored)
		Else
			NothingToStoreMessage.Show()
		EndIf
		TellLeft()
	ElseIf aiChoice == 1
		Vault.ReturnAllTo(akPlayer)
		ReturnedMessage.Show()
	ElseIf aiChoice == 2
		Vault.ToggleMissing()
	EndIf
EndFunction

; What was carried for an empty place, and stayed.
Function TellLeft()
	If Vault.LeftForQuests > 0
		Debug.Notification("Still with me, a quest needs them: " + Vault.LeftForQuests)
	EndIf
	TellInUse()
EndFunction

Function TellInUse()
	If Vault.LeftInUse > 0
		Debug.Notification("Still with me, worn or marked as favorites: " + Vault.LeftInUse)
	EndIf
EndFunction
