ScriptName BSC_CollectionPiece Extends ObjectReference
{A collectible on display. It reuses the look of the item but is not the item: the item itself is in the vault.}

Form Property Item Auto
{The collectible this piece stands for.}
BSC_CollectionVault Property Vault Auto
{Storage chest of the collection.}
Bool Property Readable = False Auto
{True for books: activating the piece opens the book instead of taking it.}
Message Property NotOwnedMessage Auto
{Shown when the player tries to take a piece that is only previewed.}

Event OnLoad()
	BSC_Hall.Freeze(Self)
EndEvent

; OnLoad may not fire again when the player comes back to a cell still held in memory.
Event OnCellAttach()
	BSC_Hall.Freeze(Self)
EndEvent

Event OnActivate(ObjectReference akActionRef)
	Actor Player = Game.GetPlayer()
	If akActionRef != Player
		Return
	EndIf

	If Readable
		Read(Player)
	Else
		Take(Player)
	EndIf
EndEvent

Function Take(Actor akPlayer)
	If !Vault.ReturnTo(Item, akPlayer)
		NotOwnedMessage.Show()
	EndIf
EndFunction

; Opens a throwaway copy of the book. Picking it up from the reading screen takes the real one out of the vault.
Function Read(Actor akPlayer)
	Int Owned = akPlayer.GetItemCount(Item)
	ObjectReference Copy = PlaceAtMe(Item)
	Copy.Activate(akPlayer)
	Utility.Wait(0.2)

	If akPlayer.GetItemCount(Item) > Owned
		akPlayer.RemoveItem(Item, 1, True)
		Take(akPlayer)
	Else
		Copy.DisableNoWait()
		Copy.Delete()
	EndIf
EndFunction
