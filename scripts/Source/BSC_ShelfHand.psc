ScriptName BSC_ShelfHand Extends ObjectReference
{One of those who fill and empty the shelves of BSC_StudyShelves, a shelf at a time. The shelves are those of the game, whose script does the rest: it writes each book that comes in or goes out in
one of its 18 slots, a moment later. Only what it has in the version of the game and in the one of the unofficial patch is used here.
What stands on a shelf is a copy, made here as the script of the shelf makes it. A copy that goes while the shelf holds such a book takes that book with it, to nowhere: so filling never touches
one that stands, and emptying waits until the shelf is empty.}

; None of these relies on an initial value.
Bool Property AtWork Auto Hidden
Int Job
Int Run        ; changes with each start: a script that was given up for dead stops by itself
Int Steps      ; changes as the work goes on
Int LastSteps
Int Stalled       ; looks without a step
Bool Again     ; its shelf was begun once already
PlayerBookShelfContainerScript Shelf

; ---- Begin, go on, stop

Function Work(Int aiJob)
	Job = aiJob
	AtWork = True
	Shelf = None
	Again = False
	Stalled = 0
	Run += 1
	RegisterForSingleUpdate(0.01)
EndFunction

; From the watch, every five seconds. A shelf that stops the script twice is left as it is.
Function Look()
	If !AtWork
		Return
	ElseIf Steps != LastSteps
		LastSteps = Steps
		Stalled = 0
		Return
	EndIf
	Stalled += 1
	If Stalled < 2
		Return
	EndIf
	Stalled = 0
	If Again
		Shelf = None
	EndIf
	Again = !Again
	Run += 1
	RegisterForSingleUpdate(0.01)
EndFunction

Event OnUpdate()
	If !AtWork
		Return
	EndIf
	Int Mine = Run
	BSC_StudyShelves All = BSC_StudyShelves.Get()
	If !Shelf
		Shelf = All.NextShelf() as PlayerBookShelfContainerScript
	EndIf
	While Shelf && Mine == Run
		SeeTo(All, Mine)
		If Mine == Run
			Again = False
			Shelf = All.NextShelf() as PlayerBookShelfContainerScript
		EndIf
	EndWhile
	If Mine == Run
		AtWork = False
		All.Rested()
	EndIf
EndEvent

Function SeeTo(BSC_StudyShelves akAll, Int aiRun)
	Steps += 1
	If !Shelf.AlreadyLoaded
		Return ; the game has not told this shelf where its places are
	ElseIf Job == akAll.Emptying && IsBare()
		Return
	EndIf
	Hold()
	If Job == akAll.Emptying
		Clear(akAll) ; it looks at the shelf once it is empty: there is less to ask then
	Else
		If !IsWhole(False, Again)
			Utility.Wait(0.3) ; its script may still be writing down what the player has just done
			IsWhole(True, Again)
		EndIf
		Fill(akAll, aiRun)
	EndIf
	If aiRun == Run
		LetGo()
	EndIf
EndFunction

; The state in which the script of the shelf places its books, and leaves it to who does. Whatever it was at has three seconds to end: a save may have cut it short, or a hand.
Function Hold()
	Int Tries = 30
	While Tries > 0 && !Again && Shelf.GetState() != ""
		Utility.Wait(0.1)
		Steps += 1
		Tries -= 1
	EndWhile
	Shelf.GoToState("PlacingBooks")
EndFunction

; A player who opened the shelf meanwhile has blocked its books, and its script has found the shelf held: nobody else shows what he changed, nor gives him the books back.
Function LetGo()
	Bool Opened = IsBlocked()
	If Opened
		Utility.Wait(1.0) ; that script sets the triggers once more, a quarter of a second after he closes the shelf
		IsWhole(True, True)
	EndIf
	PlaceBooks()
	Shelf.GoToState("")
	If Opened
		Shelf.UnBlockActivate()
	EndIf
EndFunction

; The first one that stands answers for the others.
Bool Function IsBlocked()
	ObjectReference[] Shown = ReadShown()
	Int Slot = 0
	While Slot < Shown.Length
		If Shown[Slot]
			Return Shown[Slot].IsActivationBlocked()
		EndIf
		Slot += 1
	EndWhile
	Return False
EndFunction

; ---- Fill

Function Fill(BSC_StudyShelves akAll, Int aiRun)
	Int Before = CountBooks()
	Int Free = Shelf.MaxBooksAllowed - Before
	Shelf.CurrentBookAmount = Before
	ObjectReference Chest = BSC_Library.Spare()
	Int Sent = 0
	Bool More = True
	While More && Sent < Free && aiRun == Run
		Form Item = akAll.NextBook()
		If Item
			Chest.RemoveItem(Item, 1, True, Shelf)
			akAll.Took()
			Sent += 1
		Else
			More = False
		EndIf
		Steps += 1
	EndWhile

	WaitFor(Before + Sent)
	If aiRun != Run
		Return
	EndIf
	Int Come = CountBooks() - Before
	If Come > 0
		akAll.Tell(Come)
	EndIf
	Int Tries = 3
	While Tries > 0 && PlaceBooks()
		Tries -= 1
	EndWhile
EndFunction

; Until the script of the shelf has written down that many books. Three seconds at most: what it has not written by then is still in the shelf, and the next visit finds it.
Function WaitFor(Int aiBooks)
	Int Tries = 60
	While Tries > 0 && CountBooks() != aiBooks
		Utility.Wait(0.05)
		Steps += 1
		Tries -= 1
	EndWhile
EndFunction

; Every book that is written down and does not stand yet, and what the player has taken meanwhile. True when there was something to do: he may have done more since.
Bool Function PlaceBooks()
	Form[] Books = ReadBooks()
	ObjectReference[] Shown = ReadShown()
	ObjectReference[] Markers = ReadMarkers()
	Bool Changed = False
	Bool Gone = False
	Int Slot = 0
	While Slot < Books.Length
		If Books[Slot] && !Shown[Slot] && Markers[Slot]
			ObjectReference Placed = Markers[Slot].PlaceAtMe(Books[Slot])
			Show(Slot, Placed)
			Steps += 1
			Changed = True
		ElseIf Shown[Slot] && !Books[Slot]
			Gone = True
		EndIf
		Slot += 1
	EndWhile
	If Gone
		IsWhole(True, False)
	EndIf
	Return Changed || Gone
EndFunction

; ---- Empty

; Nothing written down, nothing that stands, nothing inside.
Bool Function IsBare()
	Form[] Books = ReadBooks()
	ObjectReference[] Shown = ReadShown()
	Int Slot = Books.Length
	While Slot > 0
		Slot -= 1
		If Books[Slot] || Shown[Slot]
			Return False
		EndIf
	EndWhile
	Return Shelf.GetNumItems() == 0
EndFunction

; Every book, whoever put it there: the shelf does not know. Only the deed of the castle and what a quest needs stay.
Function Clear(BSC_StudyShelves akAll)
	Form[] Books = ReadBooks()
	ObjectReference Chest = BSC_Library.Spare()
	SetTriggers("IgnoreBooks")
	Bool[] Goes = new Bool[18]
	Int Going = 0
	Int Staying = 0
	Int Slot = 0
	While Slot < Books.Length
		Int First = -1
		If Books[Slot]
			First = Books.Find(Books[Slot])
		EndIf
		If First == Slot
			If !akAll.MustStay(Books[Slot])
				Goes[Slot] = True
				Shelf.RemoveItem(Books[Slot], CountOf(Books, Books[Slot]), True, Chest)
			EndIf
			Steps += 1
		ElseIf First >= 0
			Goes[Slot] = Goes[First]
		EndIf
		If Goes[Slot]
			Going += 1
		ElseIf First >= 0
			Staying += 1
		EndIf
		Slot += 1
	EndWhile

	Going += SendRest(akAll, Chest)
	WaitFor(Staying)
	ObjectReference[] Shown = ReadShown()
	Slot = 0
	While Slot < Books.Length
		If Goes[Slot] && Shown[Slot]
			Show(Slot, None)
			Shown[Slot].DisableNoWait()
			Shown[Slot].Delete()
			Steps += 1
		EndIf
		Slot += 1
	EndWhile
	IsWhole(True, False) ; what its script had no time to write off, and what the player has just put there
	Shelf.CurrentBookAmount = CountBooks()
	akAll.Tell(Going)
	SetTriggers("WaitForBooks")
EndFunction

; What the shelf holds beyond its places: a shelf that has lost count takes too many.
Int Function SendRest(BSC_StudyShelves akAll, ObjectReference akChest)
	Form[] Held = Shelf.GetContainerForms()
	Int Sum = 0
	Int Kind = Held.Length
	While Kind > 0
		Kind -= 1
		If Held[Kind] && !akAll.MustStay(Held[Kind])
			Int Copies = Shelf.GetItemCount(Held[Kind])
			If Copies > 0
				Shelf.RemoveItem(Held[Kind], Copies, True, akChest)
				Sum += Copies
			EndIf
			Steps += 1
		EndIf
	EndWhile
	If Sum > 0
		Utility.Wait(0.2) ; its script writes them off first
	EndIf
	Return Sum
EndFunction

Int Function CountOf(Form[] akBooks, Form akBook)
	Int Sum = 0
	Int Slot = akBooks.Length
	While Slot > 0
		Slot -= 1
		If akBooks[Slot] == akBook
			Sum += 1
		EndIf
	EndWhile
	Return Sum
EndFunction

; ---- What the shelf holds, what it has written down and what stands there

; Whether the three agree. The script of the game loses count when the player takes a book that stands there twice, and a save may have cut a job. With abMend, what the shelf holds has the last word.
; abClosely looks at the copies that have their book too: it costs four questions each.
Bool Function IsWhole(Bool abMend, Bool abClosely)
	Form[] Books = ReadBooks()
	ObjectReference[] Shown = ReadShown()
	Form[] Held = Shelf.GetContainerForms()
	Int[] Left = new Int[128]
	Bool Whole = True
	Int Kind = Held.Length
	If Kind > Left.Length
		Kind = Left.Length
	EndIf
	While Kind > 0
		Kind -= 1
		Left[Kind] = Shelf.GetItemCount(Held[Kind])
		Steps += 1
	EndWhile

	; What is written down and is not there.
	Int Slot = 0
	While Slot < Books.Length
		If Books[Slot]
			Kind = Held.Find(Books[Slot])
			If Kind >= 0 && Kind < Left.Length && Left[Kind] > 0
				Left[Kind] = Left[Kind] - 1
			Else
				Whole = False
				Books[Slot] = None
				If abMend
					Write(Slot, None)
				EndIf
			EndIf
		EndIf
		Slot += 1
	EndWhile

	; What stands there and is not written down: the book of that copy, if the shelf still holds one. A copy that the player has taken away is his.
	Slot = 0
	While Slot < Books.Length
		If Shown[Slot] && (!Books[Slot] || abClosely)
			Whole = False
			If abMend
				Form Copied = None
				If StandsAt(Slot, Shown[Slot])
					Copied = Shown[Slot].GetBaseObject()
				EndIf
				Kind = -1
				If Copied && !Books[Slot]
					Kind = Held.Find(Copied)
				EndIf
				If Kind >= 0 && Kind < Left.Length && Left[Kind] > 0
					Left[Kind] = Left[Kind] - 1
					Books[Slot] = Held[Kind]
					Write(Slot, Held[Kind])
				ElseIf !Copied || Copied != Books[Slot]
					Show(Slot, None)
					If Copied
						Discard(Shown[Slot])
					EndIf
				EndIf
			EndIf
		EndIf
		Slot += 1
	EndWhile

	; What is there and is written nowhere.
	Slot = 0
	Kind = 0
	While Kind < Held.Length && Kind < Left.Length
		While Left[Kind] > 0 && Slot < Shelf.MaxBooksAllowed
			If !Books[Slot]
				Whole = False
				Left[Kind] = Left[Kind] - 1
				Books[Slot] = Held[Kind]
				If abMend
					Write(Slot, Held[Kind])
				EndIf
			EndIf
			Slot += 1
		EndWhile
		Left[Kind] = 0
		Kind += 1
	EndWhile
	Return Whole
EndFunction

; Not in a bag, not on the floor, not taken off by a job that was cut.
Bool Function StandsAt(Int aiSlot, ObjectReference akShown)
	ObjectReference[] Markers = ReadMarkers()
	Return Markers[aiSlot] && akShown.GetParentCell() && !akShown.IsDisabled() && akShown.GetDistance(Markers[aiSlot]) < 40.0
EndFunction

; Takes off a copy whose book is not there. The shelf may hold others of the same title: its trigger must not see this one go.
Function Discard(ObjectReference akShown)
	SetTriggers("IgnoreBooks")
	akShown.DisableNoWait()
	akShown.Delete()
	Utility.Wait(0.25)
	SetTriggers("WaitForBooks")
EndFunction

Function SetTriggers(String asState)
	If Shelf.BookShelfTrigger01Ref
		Shelf.BookShelfTrigger01Ref.GoToState(asState)
	EndIf
	If Shelf.BookShelfTrigger02Ref
		Shelf.BookShelfTrigger02Ref.GoToState(asState)
	EndIf
	If Shelf.BookShelfTrigger03Ref
		Shelf.BookShelfTrigger03Ref.GoToState(asState)
	EndIf
	If Shelf.BookShelfTrigger04Ref
		Shelf.BookShelfTrigger04Ref.GoToState(asState)
	EndIf
EndFunction

; ---- The 18 slots of a shelf, which the game has as so many properties

Int Function CountBooks()
	Form[] Books = ReadBooks()
	Int Sum = 0
	Int Slot = Books.Length
	While Slot > 0
		Slot -= 1
		If Books[Slot]
			Sum += 1
		EndIf
	EndWhile
	Return Sum
EndFunction

Form[] Function ReadBooks()
	Form[] All = new Form[18]
	All[0] = Shelf.PlacedBook01
	All[1] = Shelf.PlacedBook02
	All[2] = Shelf.PlacedBook03
	All[3] = Shelf.PlacedBook04
	All[4] = Shelf.PlacedBook05
	All[5] = Shelf.PlacedBook06
	All[6] = Shelf.PlacedBook07
	All[7] = Shelf.PlacedBook08
	All[8] = Shelf.PlacedBook09
	All[9] = Shelf.PlacedBook10
	All[10] = Shelf.PlacedBook11
	All[11] = Shelf.PlacedBook12
	All[12] = Shelf.PlacedBook13
	All[13] = Shelf.PlacedBook14
	All[14] = Shelf.PlacedBook15
	All[15] = Shelf.PlacedBook16
	All[16] = Shelf.PlacedBook17
	All[17] = Shelf.PlacedBook18
	Return All
EndFunction

ObjectReference[] Function ReadShown()
	ObjectReference[] All = new ObjectReference[18]
	All[0] = Shelf.PlacedBook01Ref
	All[1] = Shelf.PlacedBook02Ref
	All[2] = Shelf.PlacedBook03Ref
	All[3] = Shelf.PlacedBook04Ref
	All[4] = Shelf.PlacedBook05Ref
	All[5] = Shelf.PlacedBook06Ref
	All[6] = Shelf.PlacedBook07Ref
	All[7] = Shelf.PlacedBook08Ref
	All[8] = Shelf.PlacedBook09Ref
	All[9] = Shelf.PlacedBook10Ref
	All[10] = Shelf.PlacedBook11Ref
	All[11] = Shelf.PlacedBook12Ref
	All[12] = Shelf.PlacedBook13Ref
	All[13] = Shelf.PlacedBook14Ref
	All[14] = Shelf.PlacedBook15Ref
	All[15] = Shelf.PlacedBook16Ref
	All[16] = Shelf.PlacedBook17Ref
	All[17] = Shelf.PlacedBook18Ref
	Return All
EndFunction

ObjectReference[] Function ReadMarkers()
	ObjectReference[] All = new ObjectReference[18]
	All[0] = Shelf.BookMarker01
	All[1] = Shelf.BookMarker02
	All[2] = Shelf.BookMarker03
	All[3] = Shelf.BookMarker04
	All[4] = Shelf.BookMarker05
	All[5] = Shelf.BookMarker06
	All[6] = Shelf.BookMarker07
	All[7] = Shelf.BookMarker08
	All[8] = Shelf.BookMarker09
	All[9] = Shelf.BookMarker10
	All[10] = Shelf.BookMarker11
	All[11] = Shelf.BookMarker12
	All[12] = Shelf.BookMarker13
	All[13] = Shelf.BookMarker14
	All[14] = Shelf.BookMarker15
	All[15] = Shelf.BookMarker16
	All[16] = Shelf.BookMarker17
	All[17] = Shelf.BookMarker18
	Return All
EndFunction

Function Write(Int aiSlot, Form akBook)
	If aiSlot == 0
		Shelf.PlacedBook01 = akBook
	ElseIf aiSlot == 1
		Shelf.PlacedBook02 = akBook
	ElseIf aiSlot == 2
		Shelf.PlacedBook03 = akBook
	ElseIf aiSlot == 3
		Shelf.PlacedBook04 = akBook
	ElseIf aiSlot == 4
		Shelf.PlacedBook05 = akBook
	ElseIf aiSlot == 5
		Shelf.PlacedBook06 = akBook
	ElseIf aiSlot == 6
		Shelf.PlacedBook07 = akBook
	ElseIf aiSlot == 7
		Shelf.PlacedBook08 = akBook
	ElseIf aiSlot == 8
		Shelf.PlacedBook09 = akBook
	ElseIf aiSlot == 9
		Shelf.PlacedBook10 = akBook
	ElseIf aiSlot == 10
		Shelf.PlacedBook11 = akBook
	ElseIf aiSlot == 11
		Shelf.PlacedBook12 = akBook
	ElseIf aiSlot == 12
		Shelf.PlacedBook13 = akBook
	ElseIf aiSlot == 13
		Shelf.PlacedBook14 = akBook
	ElseIf aiSlot == 14
		Shelf.PlacedBook15 = akBook
	ElseIf aiSlot == 15
		Shelf.PlacedBook16 = akBook
	ElseIf aiSlot == 16
		Shelf.PlacedBook17 = akBook
	ElseIf aiSlot == 17
		Shelf.PlacedBook18 = akBook
	EndIf
EndFunction

Function Show(Int aiSlot, ObjectReference akShown)
	If aiSlot == 0
		Shelf.PlacedBook01Ref = akShown
	ElseIf aiSlot == 1
		Shelf.PlacedBook02Ref = akShown
	ElseIf aiSlot == 2
		Shelf.PlacedBook03Ref = akShown
	ElseIf aiSlot == 3
		Shelf.PlacedBook04Ref = akShown
	ElseIf aiSlot == 4
		Shelf.PlacedBook05Ref = akShown
	ElseIf aiSlot == 5
		Shelf.PlacedBook06Ref = akShown
	ElseIf aiSlot == 6
		Shelf.PlacedBook07Ref = akShown
	ElseIf aiSlot == 7
		Shelf.PlacedBook08Ref = akShown
	ElseIf aiSlot == 8
		Shelf.PlacedBook09Ref = akShown
	ElseIf aiSlot == 9
		Shelf.PlacedBook10Ref = akShown
	ElseIf aiSlot == 10
		Shelf.PlacedBook11Ref = akShown
	ElseIf aiSlot == 11
		Shelf.PlacedBook12Ref = akShown
	ElseIf aiSlot == 12
		Shelf.PlacedBook13Ref = akShown
	ElseIf aiSlot == 13
		Shelf.PlacedBook14Ref = akShown
	ElseIf aiSlot == 14
		Shelf.PlacedBook15Ref = akShown
	ElseIf aiSlot == 15
		Shelf.PlacedBook16Ref = akShown
	ElseIf aiSlot == 16
		Shelf.PlacedBook17Ref = akShown
	ElseIf aiSlot == 17
		Shelf.PlacedBook18Ref = akShown
	EndIf
EndFunction
