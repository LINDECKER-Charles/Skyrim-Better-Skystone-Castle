ScriptName BSC_CollectionSpot Extends ObjectReference
{Empty place of a collectible, shown as a glass cast of it: activating it puts the collectible the player carries on
display. The spot is enabled only while its piece is not (opposite enable parent), so the two never show together.}

Form Property Item Auto
{The collectible that belongs here.}
BSC_CollectionVault Property Vault Auto
{Storage chest of the collection.}
Message Property NotCarriedMessage Auto

Event OnLoad()
	Prepare()
EndEvent

; OnLoad may not fire again when the player comes back to a cell still held in memory.
Event OnCellAttach()
	Prepare()
EndEvent

Function Prepare()
	BSC_Hall.Freeze(Self)
	BSC_Glass.Glaze(Self)
EndFunction

Event OnActivate(ObjectReference akActionRef)
	Actor Player = Game.GetPlayer()
	If akActionRef == Player && !Vault.Store(Item, Player)
		NotCarriedMessage.Show()
	EndIf
EndEvent
