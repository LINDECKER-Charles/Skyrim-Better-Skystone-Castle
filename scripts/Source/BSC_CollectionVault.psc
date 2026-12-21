ScriptName BSC_CollectionVault Extends ObjectReference
{Storage chest of a collection. The chest is the only source of truth: a collectible is on display while the chest
holds one. Items are moved, never destroyed and re-created, so tempering and enchantments are kept.}

FormList Property Pieces Auto
{Every display piece of the collection (references).}
FormList Property Items Auto
{Every collectible of the collection. Entry N is shown by entry N of Pieces: never reorder only one of the lists.}

Bool ShowingMissing = False

; Both events matter: a save made inside the hall loads the chest without the player walking in.
Event OnLoad()
	Prepare()
EndEvent

Event OnCellAttach()
	Prepare()
EndEvent

Event OnItemAdded(Form akBaseItem, Int aiItemCount, ObjectReference akItemReference, ObjectReference akSourceContainer)
	Int Index = Items.Find(akBaseItem)
	If Index >= 0
		ShowPiece(Index, True)
	EndIf
EndEvent

Event OnItemRemoved(Form akBaseItem, Int aiItemCount, ObjectReference akItemReference, ObjectReference akDestContainer)
	Int Index = Items.Find(akBaseItem)
	If Index >= 0
		ShowPiece(Index, IsShown(akBaseItem))
	EndIf
EndEvent

Function Prepare()
	BSC_Hall.BringPlayerBack()
	ReturnToSpot()
	BSC_Hall.SignUp(Self)
	Refresh()
EndFunction

; A save keeps the chest where it first met it. The linked marker is where the installed version of the hall wants it.
Function ReturnToSpot()
	ObjectReference Spot = GetLinkedRef()
	If Spot && GetDistance(Spot) > 1.0
		MoveTo(Spot)
	EndIf
EndFunction

Int Function GetCollectionSize()
	Return Pieces.GetSize()
EndFunction

; Puts one collectible on display. Returns False when the actor does not carry it.
Bool Function Store(Form akItem, Actor akActor)
	If GetItemCount(akItem) > 0
		Return True
	ElseIf akActor.GetItemCount(akItem) == 0
		Return False
	EndIf
	akActor.RemoveItem(akItem, 1, False, Self)
	Return True
EndFunction

; Moves one of each collectible still missing from the collection. Equipped items stay on the actor.
Int Function StoreFrom(Actor akActor)
	If akActor.GetItemCount(Items) == 0
		Return 0
	EndIf

	Int Stored = 0
	Int Index = Items.GetSize()
	While Index > 0
		Index -= 1
		Form Item = Items.GetAt(Index)
		If Item && akActor.GetItemCount(Item) > 0 && GetItemCount(Item) == 0 && !akActor.IsEquipped(Item)
			akActor.RemoveItem(Item, 1, True, Self)
			Stored += 1
		EndIf
	EndWhile
	Return Stored
EndFunction

Function ReturnAllTo(Actor akActor)
	RemoveAllItems(akActor, True, True)
	Refresh()
EndFunction

; Hands one collectible back. Returns False when the collection does not hold it.
Bool Function ReturnTo(Form akItem, Actor akActor)
	If GetItemCount(akItem) == 0
		Return False
	EndIf
	RemoveItem(akItem, 1, False, akActor)
	Return True
EndFunction

; Shows or hides the pieces the player has not collected yet, to preview or rearrange the room.
Bool Function ToggleMissing()
	ShowingMissing = !ShowingMissing
	Refresh()
	Return ShowingMissing
EndFunction

Function Refresh()
	Bool Everything = ShowsEverything()
	Int Index = Items.GetSize()
	While Index > 0
		Index -= 1
		ShowPiece(Index, Everything || GetItemCount(Items.GetAt(Index)) > 0)
	EndWhile
EndFunction

Bool Function IsShown(Form akItem)
	Return GetItemCount(akItem) > 0 || ShowsEverything()
EndFunction

Bool Function ShowsEverything()
	Return ShowingMissing || BSC_Hall.IsPreviewing()
EndFunction

Function ShowPiece(Int aiIndex, Bool abShow)
	ObjectReference Piece = Pieces.GetAt(aiIndex) as ObjectReference
	If !Piece
		Return
	EndIf

	If abShow
		Piece.EnableNoWait()
	Else
		Piece.DisableNoWait()
	EndIf
EndFunction
