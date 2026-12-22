ScriptName BSC_UniqueLedger Extends BSC_CollectionLedger
{Register of one part of the Deep Armory: the one of a collection, that also tells how far it is and what was left for a quest.}

Message Property LeftMessage Auto
{Number of pieces that a quest still needs.}

State Ready
	Event OnActivate(ObjectReference akActionRef)
		Actor Player = Game.GetPlayer()
		If akActionRef != Player
			Return
		EndIf

		GoToState("Busy")
		BSC_UniqueVault Chest = Vault as BSC_UniqueVault
		Handle(Menu.Show(Chest.CountHeld(), Chest.CountTotal()), Player)
		GoToState("Ready")
	EndEvent
EndState

Function Handle(Int aiChoice, Actor akPlayer)
	Parent.Handle(aiChoice, akPlayer)
	If aiChoice == 0
		Int Left = (Vault as BSC_UniqueVault).LeftForQuests
		If Left > 0
			LeftMessage.Show(Left)
		EndIf
	EndIf
EndFunction
