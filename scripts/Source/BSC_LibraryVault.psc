ScriptName BSC_LibraryVault Extends BSC_LibraryChest
{Chest of about a hundred titles of the Great Library, out of sight. It is the only source of truth: a book stands on its shelf while the chest holds one of its
records. What the lists say is read once each time a game is loaded, into arrays: from then on a book is found without asking the game anything.}

FormList Property Titles Auto
{For each title the book on the shelf, a reference, then the records of that title: any of them fills the place.}
FormList Property Firsts Auto
{The first book, on the shelf, of each section that this chest holds.}
FormList Property Uncounted Auto
{Books on the shelf that do not count in the total: a quest takes them back, or nobody is sure that they can be had.}

; The count of the titles, which the uncounted ones are left out of. It follows the books as they come and go, and is saved with the game: whoever asks reads it and waits for nothing.
Int Property HeldCount Auto Hidden
Int Property TotalCount Auto Hidden
Int[] Property HeldIn Auto Hidden
{Titles held in each section of this chest. None until the lists were read once.}
Int[] Property TotalIn Auto Hidden
{Titles that count in each section of this chest. None until this version has read the lists.}
Bool Property Reading Auto Hidden
{True while HeldIn starts again from nothing.}

; What Offer answers.
Int Property Missing = 0 AutoReadOnly Hidden
Int Property Placed = 1 AutoReadOnly Hidden
Int Property Needed = 2 AutoReadOnly Hidden

; None of the variables below relies on an initial value.
; Titles, as an array; and for each of its entries, the number of the title that it belongs to.
Form[] Known
Int[] Numbers
Int KnownSession
; By title: where it starts in Known, the section that it belongs to, whether it counts, and whether the chest holds it.
Int[] Heads
Int[] Sections
Bool[] Counted
Bool[] Held
; What each book was last told, so that it is not told twice: 0 not known, 1 hidden, 2 shown.
Int[] Told
; Every book shows, whatever the chest holds.
Bool Everything
; Counts what comes and goes: a reading that something overtook is made again.
Int Changes

; Both events matter: a save made inside the library loads the chest without the player walking in. The second one finds nothing left to tell.
Event OnLoad()
	Prepare()
EndEvent

Event OnCellAttach()
	Prepare()
EndEvent

Function Prepare()
	ReturnToSpot()
	Learn()
	Refresh(BSC_Library.IsShowingAll(), None)
EndFunction

; Asked by the library after a sorting.
Event OnUpdate()
	Learn()
	Refresh(Everything, None)
EndEvent

Event OnItemAdded(Form akBaseItem, Int aiItemCount, ObjectReference akItemReference, ObjectReference akSourceContainer)
	Changes += 1
	Learn()
	Int Title = TitleOf(akBaseItem)
	If Title >= 0
		Mark(Title, True)
		Show(Title)
	EndIf
EndEvent

Event OnItemRemoved(Form akBaseItem, Int aiItemCount, ObjectReference akItemReference, ObjectReference akDestContainer)
	Changes += 1
	Learn()
	Int Title = TitleOf(akBaseItem)
	If Title >= 0
		Bool Left = HeldRecord(Title) as Bool
		Mark(Title, Left)
		Show(Title)
	EndIf
EndEvent

; ---- What the lists say

Function Learn()
	Int Now = BSC_Library.Session()
	If Known && HeldIn && TotalIn && KnownSession == Now
		Return
	EndIf
	Form[] All = Titles.ToArray()
	Form[] Starts = Firsts.ToArray()
	Form[] Left = Uncounted.ToArray()
	Int Size = 0
	Int Index = All.Length
	While Index > 0
		Index -= 1
		Size += ((All[Index] as ObjectReference) as Bool) as Int
	EndWhile

	Int[] NewNumbers = Utility.CreateIntArray(All.Length)
	Int[] NewHeads = Utility.CreateIntArray(Size + 1) ; the last one closes the last title
	Int[] NewSections = Utility.CreateIntArray(Size)
	Bool[] NewCounted = Utility.CreateBoolArray(Size)
	Int[] NewTold = Utility.CreateIntArray(Size)
	Int[] NewTotals = Utility.CreateIntArray(Starts.Length)
	Int Total = 0
	Int Title = -1
	Int Section = -1
	Index = 0
	While Index < All.Length
		If All[Index] as ObjectReference
			Title += 1
			NewHeads[Title] = Index
			If Starts.Find(All[Index]) >= 0
				Section += 1
			EndIf
			NewSections[Title] = Section
			NewCounted[Title] = Left.Find(All[Index]) < 0
			If NewCounted[Title]
				Total += 1
				NewTotals[Section] = NewTotals[Section] + 1
			EndIf
		EndIf
		NewNumbers[Index] = Title
		Index += 1
	EndWhile
	NewHeads[Size] = All.Length

	Reading = True
	Numbers = NewNumbers
	Heads = NewHeads
	Sections = NewSections
	Counted = NewCounted
	Told = NewTold
	Held = Utility.CreateBoolArray(Size)
	HeldIn = Utility.CreateIntArray(Section + 1)
	TotalIn = NewTotals
	TotalCount = Total
	Known = All
	KnownSession = Now
	Read()
	Reading = False
EndFunction

; Which titles the chest really holds, in one call.
Function Read()
	Int Before = -1
	While Before != Changes
		Before = Changes
		Form[] Inside = GetContainerForms()
		Bool[] Found = Utility.CreateBoolArray(Told.Length)
		Int[] FoundIn = Utility.CreateIntArray(HeldIn.Length)
		Int Sum = 0
		Int Index = Inside.Length
		While Index > 0
			Index -= 1
			Int Title = TitleOf(Inside[Index])
			If Title >= 0 && !Found[Title]
				Found[Title] = True
				If Counted[Title]
					Sum += 1
					Int Section = Sections[Title]
					FoundIn[Section] = FoundIn[Section] + 1
				EndIf
			EndIf
		EndWhile
		If Before == Changes
			Held = Found
			HeldIn = FoundIn
			HeldCount = Sum
		EndIf
	EndWhile
EndFunction

; The only other place that writes Held: the count goes with it, without a call in between.
Function Mark(Int aiTitle, Bool abHeld)
	If Held[aiTitle] == abHeld
		Return
	EndIf
	Held[aiTitle] = abHeld
	If Counted[aiTitle]
		Int Change = 2 * (abHeld as Int) - 1
		HeldCount += Change
		Int Section = Sections[aiTitle]
		HeldIn[Section] = HeldIn[Section] + Change
	EndIf
EndFunction

; The title of a record, or of a book on the shelf. Below 0 when it is not kept here.
Int Function TitleOf(Form akForm)
	Int Index = -1
	If akForm
		Index = Known.Find(akForm)
	EndIf
	If Index < 0
		Return -1
	EndIf
	Return Numbers[Index]
EndFunction

; The record that fills the place of a title: the very one that was put there.
Form Function HeldRecord(Int aiTitle)
	Int Index = Heads[aiTitle] + 1
	Int End = Heads[aiTitle + 1]
	While Index < End
		If GetItemCount(Known[Index]) > 0
			Return Known[Index]
		EndIf
		Index += 1
	EndWhile
	Return None
EndFunction

; ---- For whoever sorts: call Learn first

Bool Function Lacks(Form akRecord)
	Int Title = TitleOf(akRecord)
	Return Title >= 0 && !Held[Title]
EndFunction

; False when the title is there already, or was promised to another copy a moment ago. After True, the copy must come.
Bool Function Claim(Form akRecord)
	Int Title = TitleOf(akRecord)
	If Title < 0 || Held[Title]
		Return False
	EndIf
	Changes += 1
	Mark(Title, True)
	Return True
EndFunction

; ---- By hand, at the shelf

; Puts a book that the actor carries in its place. A favorite goes too: it was asked for. What a quest still needs never does.
Int Function Offer(ObjectReference akBook, Actor akActor)
	Learn()
	Int Title = TitleOf(akBook)
	If Title < 0
		Return Missing
	ElseIf HeldRecord(Title)
		Return Placed
	EndIf
	Int Answer = Missing
	Form[] ForQuests = BSC_QuestItems.HeldBy(akActor)
	Int Index = Heads[Title] + 1
	Int End = Heads[Title + 1]
	While Index < End
		Form Record = Known[Index]
		If akActor.GetItemCount(Record) > 0
			If BSC_QuestItems.IsNeeded(Record, ForQuests, True)
				Answer = Needed
			Else
				Claim(Record) ; a sorting that starts before the book is heard of must not send another one
				akActor.RemoveItem(Record, 1, False, Self)
				Return Placed
			EndIf
		EndIf
		Index += 1
	EndWhile
	Return Answer
EndFunction

; The record that stands for a book on the shelf, None while the chest does not hold it.
Form Function RecordOf(ObjectReference akBook)
	Learn()
	Int Title = TitleOf(akBook)
	If Title < 0
		Return None
	EndIf
	Return HeldRecord(Title)
EndFunction

; ---- What the shelves show

; akSign may be None. Otherwise it is open, and its caller has counted CountChanges steps for this chest.
Function Refresh(Bool abEverything, BSC_Progress akSign)
	Everything = abEverything
	Read()
	Int Steps = 0
	Int Title = Told.Length
	While Title > 0
		Title -= 1
		Steps += Show(Title) as Int
		If akSign && (Steps == 10 || (Title == 0 && Steps > 0))
			akSign.Step(Steps)
			Steps = 0
		EndIf
	EndWhile
EndFunction

Int Function CountChanges(Bool abEverything)
	Int Changing = 0
	Int Title = Told.Length
	While Title > 0
		Title -= 1
		Changing += (Told[Title] != 1 + ((abEverything || Held[Title]) as Int)) as Int
	EndWhile
	Return Changing
EndFunction

; Shows the book or its glass, which follows it the other way round. False when it had been told so already.
Bool Function Show(Int aiTitle)
	Int Wanted = 1 + ((Everything || Held[aiTitle]) as Int)
	If Told[aiTitle] == Wanted
		Return False
	EndIf
	ObjectReference Shelved = Known[Heads[aiTitle]] as ObjectReference
	; Someone else may tell it the opposite during the call, and be overtaken: the last word written is the right one.
	While Told[aiTitle] != Wanted
		Told[aiTitle] = Wanted
		If Wanted == 2
			Shelved.EnableNoWait()
		Else
			Shelved.DisableNoWait()
		EndIf
		Wanted = 1 + ((Everything || Held[aiTitle]) as Int)
	EndWhile
	Return True
EndFunction
