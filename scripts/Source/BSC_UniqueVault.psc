ScriptName BSC_UniqueVault Extends BSC_CollectionVault
{Storage chest of the unique items of one part of the Deep Armory. As in the Collection Hall, the chest is the only source of truth. Here an entry of Items may
be a FormList: the records of one item, such as the six levels of Chillrend. Any of them fills the place, and the one that was placed is the one that comes back.
Lists, never arrays: they may grow from one version to the next.}

FormList Property Variants Auto
{For each entry of Items that is a FormList: that list, then its records.}
FormList Property Uncounted Auto
{Entries of Items that have a place but do not count in the total: the player only keeps them by leaving a quest unfinished.}
FormList Property Replicas Auto
{Records of ours that stand in for an item that a quest takes back, each one the last of its entry. A replica gives its place up to the original.}
FormList Property Choices Auto
{One FormList for each choice that a quest gives. It holds a FormList for each side, and a side holds its entries of Items. A choice counts for one, once a side is complete.}

; What Offer answers.
Int Property Missing = 0 AutoReadOnly Hidden
Int Property Placed = 1 AutoReadOnly Hidden
Int Property Needed = 2 AutoReadOnly Hidden
Int Property InUse = 3 AutoReadOnly Hidden
{Worn, or marked as a favorite. Never an answer to something asked for by hand.}

; None of these relies on an initial value.
Bool ShowingAll
; Whether the chest holds each entry, whatever the room shows.
Bool[] Held
; How each entry counts: 0 for one, -1 not at all, above 0 the number of its side of a choice. Read again each time a game is loaded.
Int[] Kinds
Int KindsSession
; For each side, how many entries it holds, and which choice it belongs to. There is no side 0.
Int[] SideSizes
Int[] SideChoices
; What the register tells as it opens. The total is known with Kinds; the other one is counted again only when Held has changed since.
Int Total
Int Displayed
Bool Fresh
; Replicas that the chest holds, of all those that it has a place for, once they were counted.
Bool ReplicasKnown
Int ReplicasHeld
Int ReplicasInAll
; Variants, as an array, since the last reading of the chest.
Form[] Groups

Event OnItemAdded(Form akBaseItem, Int aiItemCount, ObjectReference akItemReference, ObjectReference akSourceContainer)
	Parent.OnItemAdded(akBaseItem, aiItemCount, akItemReference, akSourceContainer)
	Int Slot = FindSlot(akBaseItem)
	If Slot >= 0
		Mark(Slot, True)
		ShowPiece(Slot, True)
		SayWhich(Slot)
		NoteReplica(akBaseItem)
	EndIf
EndEvent

Event OnItemRemoved(Form akBaseItem, Int aiItemCount, ObjectReference akItemReference, ObjectReference akDestContainer)
	Parent.OnItemRemoved(akBaseItem, aiItemCount, akItemReference, akDestContainer)
	Int Slot = FindSlot(akBaseItem)
	If Slot >= 0
		Bool Left = GetItemCount(Items.GetAt(Slot)) > 0
		Mark(Slot, Left)
		ShowPiece(Slot, Left || ShowsEverything())
		SayWhich(Slot)
		NoteReplica(akBaseItem)
	EndIf
EndEvent

; The Deep Armory is not an exhibit of the Collection Hall: its own quest lists its chests.
Function Prepare()
	ReturnToSpot()
	RefreshFor(None)
	CountHeld() ; long the first time: before the player reaches the register
EndFunction

; ---- Places and records

; The place that a record fills, below 0 when it has none here.
Int Function FindSlot(Form akRecord)
	Int Slot = Items.Find(akRecord)
	If Slot < 0
		FormList Group = BSC_Uniques.GroupOf(Variants, akRecord)
		If Group
			Slot = Items.Find(Group)
		EndIf
	EndIf
	Return Slot
EndFunction

Int Function SlotOf(Form akItem)
	Return FindSlot(akItem)
EndFunction

; What stands for an item in the installed version. An item that was given a replica since is a list there, while a save keeps, in its place and its piece, the record that stood for it before.
Form Function CurrentEntry(Form akEntry)
	If akEntry as FormList
		Return akEntry
	EndIf
	Int Slot = FindSlot(akEntry)
	If Slot < 0
		Return akEntry
	EndIf
	Return Items.GetAt(Slot)
EndFunction

; The count follows at once, but for an entry of a choice: that one takes a look at the others.
Function Mark(Int aiSlot, Bool abHeld)
	If !Held || aiSlot >= Held.Length || Held[aiSlot] == abHeld
		Return
	EndIf
	Held[aiSlot] = abHeld
	If Fresh && Kinds && aiSlot < Kinds.Length && Kinds[aiSlot] <= 0
		If Kinds[aiSlot] == 0
			Displayed += 2 * (abHeld as Int) - 1
		EndIf
	Else
		Fresh = False
	EndIf
EndFunction

; ---- Replicas

; The replica that holds the place of an entry. None while the original is there, or nothing.
Form Function ReplicaIn(Form akEntry)
	FormList Group = akEntry as FormList
	If !Group || !Replicas
		Return None
	EndIf
	Form Copy = None
	Int Index = Group.GetSize()
	While Index > 0
		Index -= 1
		Form Record = Group.GetAt(Index)
		If Record && GetItemCount(Record) > 0
			If Replicas.Find(Record) < 0
				Return None
			EndIf
			Copy = Record
		EndIf
	EndWhile
	Return Copy
EndFunction

; The name of the piece says whether it is the original.
Function SayWhich(Int aiSlot)
	BSC_ReplicaPiece Piece = Pieces.GetAt(aiSlot) as BSC_ReplicaPiece
	If Piece
		Piece.ShowName()
	EndIf
EndFunction

Function NoteReplica(Form akRecord)
	If ReplicasKnown && Replicas.Find(akRecord) >= 0
		CountReplicas()
	EndIf
EndFunction

Function CountReplicas()
	Form[] All
	If Replicas
		All = Replicas.ToArray()
	EndIf
	Int Sum = 0
	Int Index = All.Length
	While Index > 0
		Index -= 1
		Sum += (GetItemCount(All[Index]) > 0) as Int
	EndWhile
	ReplicasHeld = Sum
	ReplicasInAll = All.Length
	ReplicasKnown = True
EndFunction

; ---- From the player to the chest

Bool Function Store(Form akItem, Actor akActor)
	Return Offer(akItem, akActor) == Placed
EndFunction

; Puts one item on display, asked for by hand: what is worn or marked as a favorite goes too. An item that a quest still needs never does.
Int Function Offer(Form akKnownAs, Actor akActor)
	Form Entry = CurrentEntry(akKnownAs)
	Bool Full = GetItemCount(Entry) > 0
	If Full && !ReplicaIn(Entry)
		Return Placed
	EndIf
	Int Answer = Missing
	If akActor.GetItemCount(Entry) > 0
		Answer = Take(Entry, akActor, BSC_QuestItems.HeldBy(akActor), True, False)
	EndIf
	If Full && Answer == Missing
		Return Placed ; by the replica that is there
	EndIf
	Return Answer
EndFunction

; The replica that he carries along with the original that it stands for: only he knows which one this place is for.
Form Function CopyBeside(Form akKnownAs, Actor akActor)
	FormList Group = CurrentEntry(akKnownAs) as FormList
	If !Group || !Replicas
		Return None
	EndIf
	Form Copy = None
	Bool Original = False
	Int Index = Group.GetSize()
	While Index > 0
		Index -= 1
		Form Record = Group.GetAt(Index)
		If Record && akActor.GetItemCount(Record) > 0
			If Replicas.Find(Record) >= 0
				Copy = Record
			Else
				Original = True
			EndIf
		EndIf
	EndWhile
	If Original
		Return Copy
	EndIf
	Return None
EndFunction

; Everything the actor carries, except what is worn, marked as a favorite or still needed by a quest.
Int Function StoreFrom(Actor akActor)
	Return StoreAmong(akActor.GetContainerForms(), akActor, BSC_QuestItems.HeldBy(akActor), None)
EndFunction

; Several of these records may be those of one entry: it is looked at once.
Int Function StoreAmong(Form[] akRecords, Actor akActor, Form[] akForQuests, BSC_Progress akSign)
	ForgetLeft()
	If !akRecords
		Return 0
	EndIf
	Form[] All = Items.ToArray()
	Groups = Variants.ToArray()
	Bool[] Seen = Utility.CreateBoolArray(All.Length)
	Int Stored = 0
	Int Done = 0
	Int Index = akRecords.Length
	While Index > 0
		Index -= 1
		Int Entry = -1
		If akRecords[Index]
			Entry = EntryOf(akRecords[Index], All)
		EndIf
		If Entry >= 0 && !Seen[Entry]
			Seen[Entry] = True
			Stored += PlaceOrLeave(All[Entry], akActor, akForQuests, False) as Int
		EndIf
		If Entry >= 0
			Done += 1
			TellStep(akSign, Done)
		EndIf
	EndWhile
	Return Stored
EndFunction

Int Function ShowPlace()
	Return BSC_SortShow.DeepArmory()
EndFunction

; The entries of a list, asked for by hand: a suit.
Int Function StoreListed(FormList akEntries, Actor akActor)
	ForgetLeft()
	Form[] ForQuests = BSC_QuestItems.HeldBy(akActor)
	Int Stored = 0
	Int Index = akEntries.GetSize()
	While Index > 0
		Index -= 1
		Form Entry = akEntries.GetAt(Index)
		If Entry && akActor.GetItemCount(Entry) > 0
			Stored += PlaceOrLeave(Entry, akActor, ForQuests, True) as Int
		EndIf
	EndWhile
	Return Stored
EndFunction

; An entry of which the actor carries something. Counts what stays with him, by the reason why.
Bool Function PlaceOrLeave(Form akEntry, Actor akActor, Form[] akForQuests, Bool abByHand)
	Int Answer = Missing
	If GetItemCount(akEntry) == 0 || ReplicaIn(akEntry)
		Answer = Take(akEntry, akActor, akForQuests, abByHand, True)
	EndIf
	If Answer == Needed
		LeftForQuests += 1
	ElseIf Answer == InUse
		LeftInUse += 1
	ElseIf Answer == Missing
		LeftOver += 1 ; the original is there, or he only has a replica of what a replica shows
	EndIf
	Return Answer == Placed
EndFunction

; Moves the first record of the entry that may go, the original before its replica. Where a replica is on display, only the original may take its place:
; it goes in first, then the replica comes back, so that the place is never empty and nothing is lost on the way.
; akForQuests: what BSC_QuestItems.HeldBy answered.
Int Function Take(Form akEntry, Actor akActor, Form[] akForQuests, Bool abByHand, Bool abSilent)
	Int Answer = Missing
	Form Copy = ReplicaIn(akEntry)
	FormList Group = akEntry as FormList
	Int Size = 1
	If Group
		Size = Group.GetSize()
	EndIf
	Int Index = 0
	While Index < Size
		Form Record = akEntry
		If Group
			Record = Group.GetAt(Index)
		EndIf
		If Record && akActor.GetItemCount(Record) > 0 && !(Copy && Replicas.Find(Record) >= 0)
			If BSC_QuestItems.IsNeeded(Record, akForQuests, abByHand)
				Answer = Needed
			ElseIf abByHand || !(akActor.IsEquipped(Record) || Game.IsObjectFavorited(Record))
				akActor.RemoveItem(Record, 1, abSilent, Self)
				If Copy
					RemoveItem(Copy, 1, abSilent, akActor)
				EndIf
				Return Placed
			ElseIf Answer == Missing
				Answer = InUse
			EndIf
		EndIf
		Index += 1
	EndWhile
	Return Answer
EndFunction

; ---- From the chest to the player

Bool Function ReturnTo(Form akItem, Actor akActor)
	Form Entry = CurrentEntry(akItem)
	FormList Group = Entry as FormList
	If !Group
		Return Parent.ReturnTo(Entry, akActor)
	EndIf
	Int Index = 0
	While Index < Group.GetSize()
		If Parent.ReturnTo(Group.GetAt(Index), akActor)
			Return True
		EndIf
		Index += 1
	EndWhile
	Return False
EndFunction

Int Function ReturnListed(FormList akEntries, Actor akActor)
	Int Returned = 0
	Int Index = akEntries.GetSize()
	While Index > 0
		Index -= 1
		Returned += ReturnTo(akEntries.GetAt(Index), akActor) as Int
	EndWhile
	Return Returned
EndFunction

; ---- What the room shows

Bool Function IsShowingMissing()
	Return ShowingAll
EndFunction

Function ShowMissing(Bool abShown)
	ShowingAll = abShown
EndFunction

Bool Function ShowsEverything()
	Return ShowingAll || BSC_Uniques.IsPreviewing()
EndFunction

; Reads the chest even when everything shows: the count never comes from what is shown.
Bool[] Function FindWanted(BSC_Progress akSign)
	Bool[] Found = Utility.CreateBoolArray(GetCollectionSize())
	Int Index = GetNumItems()
	While Index > 0
		Index -= 1
		Form Record = GetNthForm(Index)
		Int Slot = -1
		If Record
			Slot = FindSlot(Record)
		EndIf
		If Slot >= 0 && Slot < Found.Length && GetItemCount(Record) > 0
			Found[Slot] = True
		EndIf
		If akSign && Index % 50 == 0
			akSign.Step(0)
		EndIf
	EndWhile
	Held = Found
	Fresh = False
	If ShowsEverything()
		Return Utility.CreateBoolArray(Found.Length, True)
	EndIf
	Return Found
EndFunction

; ---- The count: it calls the game for the choices and the pieces left out only, once each time a game is loaded

Int Function CountHeld()
	LearnKinds()
	If !Fresh
		Displayed = Count(True)
	EndIf
	Return Displayed
EndFunction

Int Function CountTotal()
	LearnKinds()
	Return Total
EndFunction

; ---- For the menu, which waits for nothing: what the last count said. Below 0 until there was one.

Int Function KnownHeld()
	If !Kinds || !Held || Total == 0
		Return -1
	EndIf
	If !Fresh
		Displayed = Count(True)
	EndIf
	Return Displayed
EndFunction

Int Function KnownTotal()
	Return Total
EndFunction

Int Function KnownReplicas()
	If !ReplicasKnown
		Return -1
	EndIf
	Return ReplicasHeld
EndFunction

Int Function KnownReplicaTotal()
	Return ReplicasInAll
EndFunction

Function ReadChest()
	Groups = Variants.ToArray()
	Parent.ReadChest() ; Groups stays: another reading may be at work
	CountHeld()
	CountReplicas()
EndFunction

; As FindSlot, on arrays: Groups gives each group, then its records.
Int Function EntryOf(Form akRecord, Form[] akAll)
	Int Entry = akAll.Find(akRecord)
	If Entry >= 0 || !Groups
		Return Entry
	EndIf
	Int Index = Groups.Find(akRecord)
	While Index > 0
		Index -= 1
		If Groups[Index] as FormList
			Return akAll.Find(Groups[Index])
		EndIf
	EndWhile
	Return -1
EndFunction

Function Keep(Bool[] akFound, Int aiSum)
	Held = akFound
	Fresh = False
EndFunction

; A choice counts for one as soon as one of its sides is complete, whatever the others hold: the count never goes past the total.
; Call LearnKinds first.
Int Function Count(Bool abHeld)
	Int Counted = 0
	Int[] Lacking = Utility.CreateIntArray(SideSizes.Length)
	Fresh = abHeld ; nothing below calls the game: what changes later says so
	Int Index = SideSizes.Length
	While Index > 0
		Index -= 1
		Lacking[Index] = SideSizes[Index]
	EndWhile
	Index = Kinds.Length
	While Index > 0
		Index -= 1
		If !abHeld || (Held && Index < Held.Length && Held[Index])
			Int Kind = Kinds[Index]
			If Kind == 0
				Counted += 1
			ElseIf Kind > 0
				Lacking[Kind] = Lacking[Kind] - 1
			EndIf
		EndIf
	EndWhile

	; The sides of a choice follow one another: a new choice starts where the number changes.
	Int Done = -1
	Index = SideSizes.Length
	While Index > 1
		Index -= 1
		If Lacking[Index] <= 0 && SideChoices[Index] != Done
			Done = SideChoices[Index]
			Counted += 1
		EndIf
	EndWhile
	Return Counted
EndFunction

; Writes into akSlots, from aiFrom, where each entry of a list stands in Items, for CountSlots, and answers where it ends. Neither list changes before another game is loaded.
Int Function PutSlots(FormList akEntries, Int[] akSlots, Int aiFrom)
	Form[] All = Items.ToArray()
	Form[] Entries = akEntries.ToArray()
	Int Next = aiFrom
	Int Index = 0
	While Index < Entries.Length
		Int Slot = All.Find(Entries[Index])
		If Slot >= 0
			akSlots[Next] = Slot
			Next += 1
		EndIf
		Index += 1
	EndWhile
	Return Next
EndFunction

; The same count as above, among the entries whose places stand in akSlots from aiFrom until before aiEnd: adds how many are held to the first number of akSum, how many there are to the second one. A choice is
; never spread over two of these lists. Once the chest was read, this calls nothing of the game.
Function CountSlots(Int[] akSlots, Int aiFrom, Int aiEnd, Int[] akSum)
	LearnKinds()
	If !Held || Held.Length < Kinds.Length
		ReadChest() ; the first seconds after a load
	EndIf
	Int[] Present = new Int[64] ; by side of a choice
	Int[] Here = new Int[64]
	Int Shown = 0
	Int All = 0
	Int Index = aiEnd
	While Index > aiFrom
		Index -= 1
		Int Slot = akSlots[Index]
		Int Kind = Kinds[Slot]
		If Kind == 0
			All += 1
			If Held[Slot]
				Shown += 1
			EndIf
		ElseIf Kind > 0
			Present[Kind] = Present[Kind] + 1
			If Held[Slot]
				Here[Kind] = Here[Kind] + 1
			EndIf
		EndIf
	EndWhile

	Int Known = -1
	Int Done = -1
	Index = SideSizes.Length
	While Index > 1
		Index -= 1
		If Present[Index] > 0
			If SideChoices[Index] != Known
				Known = SideChoices[Index]
				All += 1
			EndIf
			If Here[Index] >= SideSizes[Index] && SideChoices[Index] != Done
				Done = SideChoices[Index]
				Shown += 1
			EndIf
		EndIf
	EndWhile
	akSum[0] = akSum[0] + Shown
	akSum[1] = akSum[1] + All
EndFunction

Function LearnKinds()
	Int Now = CurrentSession()
	If Now > 0 && KindsSession == Now && Kinds && Total > 0
		Return ; the lists only grow between two loads
	EndIf
	Int Size = GetCollectionSize()
	If Kinds && Kinds.Length == Size && Total > 0 && KindsSession == Now
		Return
	EndIf
	Int[] Learned = Utility.CreateIntArray(Size)
	Int Sides = 0
	Int Number = Choices.GetSize()
	While Number > 0
		Number -= 1
		Sides += (Choices.GetAt(Number) as FormList).GetSize()
	EndWhile
	Int[] Sizes = Utility.CreateIntArray(Sides + 1)
	Int[] Owners = Utility.CreateIntArray(Sides + 1)
	Number = Choices.GetSize()
	While Number > 0
		Number -= 1
		FormList Choice = Choices.GetAt(Number) as FormList
		Int Part = Choice.GetSize()
		While Part > 0
			Part -= 1
			FormList Side = Choice.GetAt(Part) as FormList
			Sizes[Sides] = Side.GetSize()
			Owners[Sides] = Number
			SetKind(Learned, Side, Sides)
			Sides -= 1
		EndWhile
	EndWhile
	SetKind(Learned, Uncounted, -1)
	SideSizes = Sizes
	SideChoices = Owners
	Kinds = Learned
	Total = Count(False)
	KindsSession = Now
EndFunction

Function SetKind(Int[] akKinds, FormList akEntries, Int aiKind)
	Int Index = akEntries.GetSize()
	While Index > 0
		Index -= 1
		Int Slot = Items.Find(akEntries.GetAt(Index))
		If Slot >= 0 && Slot < akKinds.Length
			akKinds[Slot] = aiKind
		EndIf
	EndWhile
EndFunction
