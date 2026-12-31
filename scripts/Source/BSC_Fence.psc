ScriptName BSC_Fence Extends Actor
{The fence of the sorting hall. For a fixed price, everything in the bins of the sorting cart and every stolen piece on the player goes back to nobody.
Talking to him opens a menu instead of a conversation: there are no words of his for it. Nothing is charged when he has nothing to go through.}

BSC_SortChest Property SortChest Auto
{The cart: its bins are read at each visit, so a bin given to it later is cleaned too.}
ObjectReference Property Hold Auto
{Out of sight, under the floor: the goods wait there while he works, one source at a time.}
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

Int Property TypeArmor = 26 AutoReadOnly Hidden
Int Property TypeWeapon = 41 AutoReadOnly Hidden
Int Property TypeSoulGem = 52 AutoReadOnly Hidden
Int Property Handful = 50 AutoReadOnly Hidden
{Up to that many of one item, the player's go through his hands one at a time: the game only says of a quest item that it is one by not letting go of it.}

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
	If Hold.GetNumItems() > 0
		GiveBack()
	EndIf
	Kept = 0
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
	; The player first: he may walk away while the bins are gone through.
	Int Count = CleanPlayer(akPlayer as Actor)
	Int Kinds = CleanStore(SortChest)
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

; Kinds of goods that went through his hands. The game tells of nothing in a container whether it is stolen, and takes no owner away as it empties one into another,
; even with abKeepOwnership False: after a paid visit on 2026-12-31 the bins of a save still held every stolen piece they had. So everything in the bin goes through
; the hold and is given back clean. Quest items stay where they are, as the game wants them.
Int Function CleanStore(ObjectReference akStore)
	If akStore.GetNumItems() == 0
		Return 0
	EndIf
	Source = akStore
	akStore.RemoveAllItems(Hold, True, False)
	Int Kinds = Hold.GetNumItems()
	CleanHold(akStore, 1)
	Source = None
	Return Kinds
EndFunction

; Stolen pieces on the player made clean. Each one goes back to him, and what he wore of them is put on again.
Int Function CleanPlayer(Actor akPlayer)
	Form RightHand = akPlayer.GetEquippedObject(1)
	Form LeftHand = akPlayer.GetEquippedObject(0)
	Form[] Worn = WornBy(akPlayer)
	Source = akPlayer
	akPlayer.RemoveAllStolenItems(Hold)
	Int Count = CleanHold(akPlayer, Handful)
	Source = None
	If Count > 0
		Dress(akPlayer, Worn)
		Hand(akPlayer, RightHand, 1)
		Hand(akPlayer, LeftHand, 0)
	EndIf
	Return Count
EndFunction

; Everything in the hold goes back clean. Returns the count of pieces.
Int Function CleanHold(ObjectReference akBack, Int aiByHand)
	Int Count = 0
	; Each kind leaves the hold whole before the next, so the ones before it keep their number.
	Int Left = Hold.GetNumItems()
	While Left > 0
		Left -= 1
		Count += CleanKind(Hold.GetNthForm(Left), akBack, aiByHand)
	EndWhile
	Return Count
EndFunction

; A piece comes out of the hold on its own, with all it carries: its enchantment, its temper, its soul. It goes to nobody, then back. One at a time: of two pieces from two
; owners let go of together, one came back stolen. More than aiByHand plain goods carry nothing of their own: as many new ones take their place.
Int Function CleanKind(Form akItem, ObjectReference akBack, Int aiByHand)
	Int Count = Hold.GetItemCount(akItem)
	Int Type = akItem.GetType()
	If Count > aiByHand && Type != TypeArmor && Type != TypeWeapon && Type != TypeSoulGem
		akBack.AddItem(akItem, Count, True)
		Hold.RemoveItem(akItem, Count, True)
		Return Count
	EndIf
	Int Left = Count
	While Left > 0
		ObjectReference Piece = Hold.DropObject(akItem, 1)
		If !Piece
			; What the game will not drop, a quest item, goes back as it was.
			KeepRest(akItem, akBack)
			Return Count - Left
		EndIf
		Disown(Piece)
		akBack.AddItem(Piece, 1, True)
		Left -= 1
	EndWhile
	Return Count
EndFunction

Function KeepRest(Form akItem, ObjectReference akSource)
	Int Left = Hold.GetItemCount(akItem)
	If Left > 0
		Kept += Left
		Hold.RemoveItem(akItem, Left, True, akSource)
	EndIf
EndFunction

; By slot of the body. A piece that takes several is there as many times.
Form[] Function WornBy(Actor akPlayer)
	Form[] Worn = new Form[32]
	Int Slot = 1
	Int Index = 0
	While Index < 32
		Worn[Index] = akPlayer.GetWornForm(Slot)
		Slot *= 2
		Index += 1
	EndWhile
	Return Worn
EndFunction

Function Dress(Actor akPlayer, Form[] akWorn)
	Int Index = 0
	While Index < akWorn.Length
		If akWorn[Index] && !akPlayer.IsEquipped(akWorn[Index]) && akPlayer.GetItemCount(akWorn[Index]) > 0
			akPlayer.EquipItem(akWorn[Index], False, True)
		EndIf
		Index += 1
	EndWhile
EndFunction

; 1 is the right hand and 0 the left one, but 2 to put something in it.
Function Hand(Actor akPlayer, Form akHeld, Int aiHand)
	If akHeld as Weapon && akPlayer.GetEquippedObject(aiHand) != akHeld && akPlayer.GetItemCount(akHeld) > 0
		akPlayer.EquipItemEx(akHeld, 2 - aiHand, False, False)
	EndIf
EndFunction

; The service itself: whoever owned the piece, a person, a faction, or the hold that let go of it, does no more.
Function Disown(ObjectReference akPiece)
	akPiece.SetActorOwner(None)
	If akPiece.GetFactionOwner()
		akPiece.SetFactionOwner(None)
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
