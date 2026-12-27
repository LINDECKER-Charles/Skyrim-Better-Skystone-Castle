ScriptName BSC_CollectionVault Extends ObjectReference
{Storage chest of a collection. The chest is the only source of truth: a collectible is on display while the chest
holds one. Items are moved, never destroyed and re-created, so tempering and enchantments are kept.}

FormList Property Pieces Auto
{Every display piece of the collection (references).}
FormList Property Items Auto
{Every collectible of the collection. Entry N is shown by entry N of Pieces: never reorder only one of the lists.}

Bool ShowingMissing = False

; None of the variables below relies on an initial value: a chest that a save already holds starts them all at 0, False or None.
; What each piece was last told, so that it is not told twice: 0 not known, 1 hidden, 2 shown.
Int[] States
; Load of the game that States comes from. A new version of the mod may give the pieces another order, and only comes with a load.
Int StatesSession
; One pass at a time: a change that comes during a pass makes it go round again.
Bool Refreshing
Int RefreshingSession
Bool Again
; Which entries of Items the chest holds, and how many: what it holds, never what a preview shows. None until it was read once.
Bool[] Kept
Int KeptCount
; Counts what comes and goes: a reading that something overtook is made again.
Int Moves

; What the last call of StoreFrom or StoreAmong left to the actor, by the reason why.
Int Property LeftForQuests Auto Hidden
{Pieces that a quest still needs.}
Int Property LeftInUse Auto Hidden
{Pieces that he wears, or marked as favorites.}
Int Property LeftOver Auto Hidden
{Pieces whose place is taken already.}

; Both events matter: a save made inside the hall loads the chest without the player walking in.
Event OnLoad()
	Prepare()
EndEvent

Event OnCellAttach()
	Prepare()
EndEvent

Event OnItemAdded(Form akBaseItem, Int aiItemCount, ObjectReference akItemReference, ObjectReference akSourceContainer)
	Again = True
	Moves += 1
	Int Index = Items.Find(akBaseItem)
	If Index >= 0
		ShowPiece(Index, True)
		Note(Index, akBaseItem)
	EndIf
EndEvent

Event OnItemRemoved(Form akBaseItem, Int aiItemCount, ObjectReference akItemReference, ObjectReference akDestContainer)
	Again = True
	Moves += 1
	Int Index = Items.Find(akBaseItem)
	If Index >= 0
		ShowPiece(Index, IsShown(akBaseItem))
		Note(Index, akBaseItem)
	EndIf
EndEvent

; Never moves the player: this runs while the game brings them in through a door. BSC_Works does it, once a game is loaded.
Function Prepare()
	ReturnToSpot()
	BSC_Hall.SignUp(Self)
	RefreshFor(None)
EndFunction

; A save keeps the chest where it first met it, turned as it was. The linked marker is where the installed version of the room wants it.
Function ReturnToSpot()
	BSC_Fixture.GoBack(Self)
EndFunction

Int Function GetCollectionSize()
	Return Pieces.GetSize()
EndFunction

; ---- The count, for the menu: it is kept as things come and go, so that a page waits for nothing

; Below 0 until the chest was read once.
Int Function KnownHeld()
	If !Kept
		Return -1
	EndIf
	Return KeptCount
EndFunction

Int Function KnownTotal()
	If !Kept
		Return 0
	EndIf
	Return Kept.Length
EndFunction

; Asked after each load, away from any page: the chest may be out of reach, and a new version of the mod may have changed the lists. One question for each list,
; whatever its size.
Function ReadChest()
	Form[] All = Items.ToArray()
	Int Before = -1
	While Before != Moves
		Before = Moves
		Form[] Inside = GetContainerForms()
		Bool[] Found = Utility.CreateBoolArray(All.Length)
		Int Sum = 0
		Int Index = Inside.Length
		While Index > 0
			Index -= 1
			Int Entry = -1
			If Inside[Index]
				Entry = EntryOf(Inside[Index], All)
			EndIf
			If Entry >= 0 && !Found[Entry]
				Found[Entry] = True
				Sum += 1
			EndIf
		EndWhile
		If Before == Moves
			Keep(Found, Sum)
		EndIf
	EndWhile
EndFunction

; akAll is Items, as an array.
Int Function EntryOf(Form akRecord, Form[] akAll)
	Return akAll.Find(akRecord)
EndFunction

Function Keep(Bool[] akFound, Int aiSum)
	Kept = akFound
	KeptCount = aiSum
EndFunction

Function Note(Int aiEntry, Form akItem)
	If !Kept
		Return
	EndIf
	Bool Inside = GetItemCount(akItem) > 0
	If aiEntry < Kept.Length && Kept[aiEntry] != Inside
		Kept[aiEntry] = Inside
		KeptCount += 2 * (Inside as Int) - 1
	EndIf
EndFunction

; ---- Comings and goings

; The entry that shows a collectible, below 0 when it has none here.
Int Function SlotOf(Form akItem)
	Return Items.Find(akItem)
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

; Moves one of each collectible still missing from the collection. What the actor wears, marked as a favorite or needs for a quest stays with him.
Int Function StoreFrom(Actor akActor)
	ForgetLeft()
	If akActor.GetItemCount(Items) == 0
		Return 0
	EndIf
	Return StoreAmong(akActor.GetContainerForms(), akActor, BSC_QuestItems.HeldBy(akActor), None)
EndFunction

; The same for these records only, all of them carried by the actor: what the chest holds and what the actor has are read once, whatever the size of the collection.
; akForQuests is what BSC_QuestItems.HeldBy answered. akSign may be None: otherwise it is open, and each record that has a place here is one step.
Int Function StoreAmong(Form[] akRecords, Actor akActor, Form[] akForQuests, BSC_Progress akSign)
	ForgetLeft()
	If !akRecords
		Return 0
	EndIf
	; The shorter list is read, the other one searched: with ten collections, a full bag read once for each of them would take seconds.
	Form[] Read = akRecords
	Form[] Searched = Items.ToArray()
	If Searched.Length < Read.Length
		Read = Searched
		Searched = akRecords
	EndIf
	Form[] Inside = GetContainerForms() ; nothing at all for an empty chest
	Int Stored = 0
	Int Done = 0
	Int Index = Read.Length
	While Index > 0
		Index -= 1
		Form Item = Read[Index]
		If Item && Searched.Find(Item) >= 0
			If Inside && Inside.Find(Item) >= 0
				LeftOver += 1
			ElseIf akForQuests && akForQuests.Find(Item) >= 0 ; the quests of other mods: only that mark tells
				LeftForQuests += 1
			ElseIf Game.IsObjectFavorited(Item) || (CanBeWorn(Item) && akActor.IsEquipped(Item))
				LeftInUse += 1
			Else
				akActor.RemoveItem(Item, 1, True, Self)
				Stored += 1
			EndIf
			Done += 1
			TellStep(akSign, Done)
		EndIf
	EndWhile
	Return Stored
EndFunction

; Without a sign the work is that of one collection, which has no show either.
Function TellStep(BSC_Progress akSign, Int aiDone)
	If akSign
		akSign.Step()
		If aiDone % 40 == 0
			BSC_SortShow.Play(ShowPlace()) ; it ends by itself after a while: a large sorting asks for it again as it goes
		EndIf
	EndIf
EndFunction

; The show of the room that the chest is in.
Int Function ShowPlace()
	Return BSC_SortShow.CollectionHall()
EndFunction

; Most collectibles cannot: asking the actor about each one would take a frame.
Bool Function CanBeWorn(Form akItem)
	Return akItem as Armor || akItem as Weapon || akItem as Ammo || akItem as Light
EndFunction

Function ForgetLeft()
	LeftForQuests = 0
	LeftInUse = 0
	LeftOver = 0
EndFunction

Function ReturnAllTo(Actor akActor)
	RemoveAllItems(akActor, True, True)
	RefreshFor(None) ; each item that left has already hidden its piece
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
	ShowMissing(!IsShowingMissing())
	Refresh()
	Return IsShowingMissing()
EndFunction

Bool Function IsShowingMissing()
	Return ShowingMissing
EndFunction

; Only takes note of it: the pieces follow with the next refresh.
Function ShowMissing(Bool abShown)
	ShowingMissing = abShown
EndFunction

; For what the player asked: says how far it is.
Function Refresh()
	BSC_Progress Sign = BSC_Progress.Get()
	If Sign
		Sign.Begin("Collection", CountChanges(), Is3DLoaded())
	EndIf
	RefreshFor(Sign)
	If Sign
		Sign.Finish()
	EndIf
EndFunction

; Pieces that a refresh would tell something new. Once every piece is known, only a preview that starts or ends leaves something to tell: what must
; show then holds what shows, or the reverse, and their sizes are enough. Reading the chest itself takes seconds, before any sign could be up.
Int Function CountChanges()
	Int Size = GetCollectionSize()
	If !States || States.Length != Size || StatesSession != CurrentSession()
		Return Size
	EndIf
	Int Unknown = 0
	Int Visible = 0
	Int Index = Size
	While Index > 0
		Index -= 1
		If States[Index] == 0
			Unknown += 1
		ElseIf States[Index] == 2
			Visible += 1
		EndIf
	EndWhile

	Int Wanted = Size
	If !ShowsEverything()
		Wanted = GetNumItems()
	EndIf
	Int Changes = Unknown + Math.Abs(Wanted - Visible) as Int
	If Changes > Size
		Return Size
	EndIf
	Return Changes
EndFunction

; akSign may be None. Otherwise it is open, and its caller has counted CountChanges() steps for this chest.
Function RefreshFor(BSC_Progress akSign)
	Int Now = CurrentSession()
	Again = True
	; A pass of an earlier load may never come back: it does not hold this one.
	If Refreshing && RefreshingSession == Now
		If akSign
			akSign.Step(CountChanges())
		EndIf
		Return
	EndIf
	Refreshing = True
	RefreshingSession = Now
	RenewStates(Now)
	While Again && RefreshingSession == Now
		Again = False
		ShowAll(FindWanted(akSign), akSign, Now)
		akSign = None ; its steps are counted once
	EndWhile
	If RefreshingSession == Now
		Refreshing = False
	EndIf
EndFunction

Int Function CurrentSession()
	BSC_Works Works = BSC_Works.Get()
	If !Works
		Return 0
	EndIf
	Return Works.Session
EndFunction

Function RenewStates(Int aiSession)
	Int Size = GetCollectionSize()
	If !States || States.Length != Size || StatesSession != aiSession
		States = Utility.CreateIntArray(Size)
		StatesSession = aiSession
	EndIf
EndFunction

; What each piece must be. The chest is read item by item, not piece by piece: it holds few of them for a long time.
Bool[] Function FindWanted(BSC_Progress akSign)
	Bool Everything = ShowsEverything()
	Bool[] Wanted = Utility.CreateBoolArray(GetCollectionSize(), Everything)
	If Everything
		Return Wanted
	EndIf
	Int Index = GetNumItems()
	While Index > 0
		Index -= 1
		Form Item = GetNthForm(Index)
		Int Piece = -1
		If Item
			Piece = Items.Find(Item)
		EndIf
		If Piece >= 0 && Piece < Wanted.Length && GetItemCount(Item) > 0
			Wanted[Piece] = True
		EndIf
		If akSign && Index % 50 == 0
			akSign.Step(0) ; the reading alone may last longer than a sign waits for news
		EndIf
	EndWhile
	Return Wanted
EndFunction

; Stops when a game was loaded meanwhile: another pass is at work, and knows better.
Function ShowAll(Bool[] akWanted, BSC_Progress akSign, Int aiSession)
	Int Index = akWanted.Length
	Int Uncounted = 0
	While Index > 0 && RefreshingSession == aiSession
		Index -= 1
		Uncounted += ShowPiece(Index, akWanted[Index]) as Int
		If akSign && (Uncounted == 10 || (Index == 0 && Uncounted > 0))
			akSign.Step(Uncounted)
			Uncounted = 0
		EndIf
	EndWhile
EndFunction

Bool Function IsShown(Form akItem)
	Return GetItemCount(akItem) > 0 || ShowsEverything()
EndFunction

Bool Function ShowsEverything()
	Return ShowingMissing || BSC_Hall.IsPreviewing()
EndFunction

; False when the piece already had been told so.
Bool Function ShowPiece(Int aiIndex, Bool abShow)
	Int Told = 1 + (abShow as Int)
	Bool Known = States && aiIndex < States.Length
	If Known
		If States[aiIndex] == Told
			Return False
		EndIf
		States[aiIndex] = Told
	EndIf

	ObjectReference Piece = Pieces.GetAt(aiIndex) as ObjectReference
	If !Piece
		Return True
	EndIf
	Tell(Piece, Told)
	; Someone else may have told it the opposite between the two lines above, and been overtaken: the last state written is the right one.
	While Known && aiIndex < States.Length && States[aiIndex] != Told && States[aiIndex] != 0
		Told = States[aiIndex]
		Tell(Piece, Told)
	EndWhile
	Return True
EndFunction

Function Tell(ObjectReference akPiece, Int aiState)
	If aiState == 2
		akPiece.EnableNoWait()
	Else
		akPiece.DisableNoWait()
	EndIf
EndFunction
