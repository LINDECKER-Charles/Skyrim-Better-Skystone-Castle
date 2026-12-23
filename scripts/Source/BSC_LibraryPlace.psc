ScriptName BSC_LibraryPlace Extends ObjectReference
{The empty place of a book in the Great Library: the same book in glass, see-through by its own model. It shows while its book does not.}

BSC_LibraryVault Property Vault Auto
ObjectReference Property Shelved Auto
{The book that takes its place.}
Message Property NotCarriedMessage Auto
Message Property NeededMessage Auto

Event OnActivate(ObjectReference akActionRef)
	Actor Player = Game.GetPlayer()
	If akActionRef != Player
		Return
	EndIf
	Int Answer = Vault.Offer(Shelved, Player)
	If Answer == Vault.Needed
		NeededMessage.Show()
	ElseIf Answer == Vault.Missing
		NotCarriedMessage.Show()
	EndIf
EndEvent
