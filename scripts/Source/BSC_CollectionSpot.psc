ScriptName BSC_CollectionSpot Extends ObjectReference
{Empty place of a collectible: activating it puts the collectible the player carries on display. The spot is enabled only
while its piece is not (opposite enable parent), so the two never show together.}

Form Property Item Auto
{The collectible that belongs here.}
BSC_CollectionVault Property Vault Auto
{Storage chest of the collection.}
Message Property NotCarriedMessage Auto

Event OnActivate(ObjectReference akActionRef)
	Actor Player = Game.GetPlayer()
	If akActionRef == Player && !Vault.Store(Item, Player)
		NotCarriedMessage.Show()
	EndIf
EndEvent
