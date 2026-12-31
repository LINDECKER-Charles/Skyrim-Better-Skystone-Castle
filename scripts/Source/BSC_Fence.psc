ScriptName BSC_Fence Extends Actor
{The fence of the sorting hall. For a fixed price, everything in the bins of the sorting cart and every stolen piece on the player goes back to nobody.
Talking to him opens a menu instead of a conversation: there are no words of his for it. Nothing is charged when he has nothing to go through.}

BSC_SortChest Property SortChest Auto
{The cart: its bins are read at each visit, so a bin given to it later is cleaned too.}
ObjectReference Property Hold Auto
{Out of sight, under the floor: the stolen pieces wait there while he works, one source at a time.}
Int Property Fee = 1000 Auto
{Asked at each visit: as what is paid for day after day, it keeps its price whatever the price level of the castle.}
Message Property Menu Auto
{Buttons, in order: clean the stolen goods, leave. Receives the fee.}
Message Property WorkingMessage Auto
Message Property NothingStolenMessage Auto
Message Property TooPoorMessage Auto
{Receives the fee.}
Message Property CleanedMessage Auto
{Receives the count of pieces made clean on the player, the count of kinds of goods that went through his hands from the bins, then the fee.}
Message Property KeptMessage Auto
{Receives the count of pieces he would not touch: they went back stolen.}
Message Property CartBusyMessage Auto

; Where the pieces in the hold come from, until they are back: a visit cut short by a loaded game gives them back at the next one.
ObjectReference Source
; Pieces that went back stolen during this visit.
Int Kept

; Again on every load, as the game does for its own: the block may not be kept with the save.
Event OnInit()
	BlockActivation(True)
EndEvent

Event OnLoad()
	BlockActivation(True)
EndEvent

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		If akActionRef != Game.GetPlayer()
			Return
		EndIf

		GoToState("Busy")
		Serve(akActionRef)
		GoToState("Ready")
	EndEvent
EndState

; One visit at a time.
State Busy
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState

Function Serve(ObjectReference akPlayer)
	Kept = 0
	If Hold.GetNumItems() > 0
		GiveBack()
	EndIf
	If Menu.Show(Fee) != 0
		Return
	EndIf
	; The cart moves pieces between its bins while it sorts.
	If SortChest.IsActivationBlocked()
		Debug.Trace("BSC_Fence: the cart is sorting, nothing done")
		CartBusyMessage.Show()
		Return
	EndIf
	; Checked first, so that nothing moves for a player who cannot pay.
	If akPlayer.GetItemCount(BSC_Purse.Gold()) < Fee
		TooPoorMessage.Show(Fee)
		Return
	EndIf

	WorkingMessage.Show()
	Int Kinds = 0
	ObjectReference[] Bins = SortChest.RuleBins
	Int Index = 0
	While Index < Bins.Length
		; Several rules share a bin: each bin once.
		If Bins[Index] && Bins.Find(Bins[Index]) == Index
			Kinds += CleanStore(Bins[Index])
		EndIf
		Index += 1
	EndWhile
	ObjectReference Other = SortChest.OtherBin
	If Other && Bins.Find(Other) < 0
		Kinds += CleanStore(Other)
	EndIf
	Int Count = CleanSource(akPlayer)
	Debug.Trace("BSC_Fence: " + Kinds + " kinds of goods from the bins, " + Count + " stolen pieces from the player, " + Kept + " kept")

	If Count > 0 || Kinds > 0
		; Checked before, so it only fails for gold dropped while he worked: the pieces stay clean.
		BSC_Purse.Pay(Fee)
		CleanedMessage.Show(Count, Kinds, Fee)
	ElseIf Kept == 0
		NothingStolenMessage.Show()
	EndIf
	If Kept > 0
		KeptMessage.Show(Kept)
	EndIf
EndFunction

; Kinds of goods that went through his hands. RemoveAllStolenItems finds nothing in a container that is not a person: after a paid visit on 2026-12-31,
; the bins of his save still held every stolen piece they had. So everything in the bin goes through the hold, its owners left behind
; (abKeepOwnership False, as the game gives an actor's goods to the player), and comes back. Quest items stay where they are, as the game wants them.
Int Function CleanStore(ObjectReference akStore)
	Source = akStore
	akStore.RemoveAllItems(Hold, False, False)
	Int Kinds = Hold.GetNumItems()
	Hold.RemoveAllItems(akStore, False, True)
	Source = None
	Return Kinds
EndFunction

; Stolen pieces on the player made clean. Each one goes back to him.
Int Function CleanSource(ObjectReference akSource)
	Source = akSource
	akSource.RemoveAllStolenItems(Hold)
	Int Count = 0
	; Each item leaves the hold whole before the next, so the ones before it keep their number.
	Int Left = Hold.GetNumItems()
	While Left > 0
		Left -= 1
		Count += CleanItem(Hold.GetNthForm(Left), akSource)
	EndWhile
	GiveBack()
	Return Count
EndFunction

; A piece comes out of the hold on its own, with all it carries: its enchantment, its temper, its count. It goes back to nobody, then to its source.
Int Function CleanItem(Form akItem, ObjectReference akSource)
	Int Count = 0
	Int Left = Hold.GetItemCount(akItem)
	While Left > 0
		ObjectReference Piece = Hold.DropObject(akItem, Left)
		If !Piece
			; What the game will not drop, a quest item, goes back as it was.
			Return Count + KeepRest(akItem, akSource)
		EndIf
		Int Before = Left
		Left = Hold.GetItemCount(akItem)
		Pardon(Piece)
		Disown(Piece)
		; What was let go of, in case the game takes the count of a reference as it is given.
		akSource.AddItem(Piece, Before - Left, True)
		If Left >= Before
			Return Count + KeepRest(akItem, akSource)
		EndIf
		Count += Before - Left
	EndWhile
	Return Count
EndFunction

; Always 0 made clean.
Int Function KeepRest(Form akItem, ObjectReference akSource)
	Int Left = Hold.GetItemCount(akItem)
	If Left > 0
		Kept += Left
		Hold.RemoveItem(akItem, Left, True, akSource)
	EndIf
	Return 0
EndFunction

; The service itself: whoever owned the piece, person or faction, does no more.
Function Pardon(ObjectReference akPiece)
	akPiece.SetActorOwner(None)
	If akPiece.GetFactionOwner()
		akPiece.SetFactionOwner(None)
	EndIf
EndFunction

; As the sorting cart does: a container owns what it lets go of, unless a person or a faction already does.
Function Disown(ObjectReference akPiece)
	If !akPiece.GetActorOwner() && !akPiece.GetFactionOwner()
		akPiece.SetActorOwner(None)
	EndIf
EndFunction

; Whatever is left in the hold goes back, stolen, to where it came from: to the player when that is not known.
Function GiveBack()
	ObjectReference Back = Source
	If !Back
		Back = Game.GetPlayer()
	EndIf
	Int Index = Hold.GetNumItems()
	While Index > 0
		Index -= 1
		KeepRest(Hold.GetNthForm(Index), Back)
	EndWhile
	Source = None
EndFunction
