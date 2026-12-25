ScriptName BSC_StudyShelves Extends ObjectReference
{The 80 shelves of the library beside the Dining Hall: fills them with the spare books of the Great Library, or sends their books back there. It hands the work out to several BSC_ShelfHand, one
shelf at a time each: the game answers one question of a script per frame, but it answers several scripts in the same frame.
A book is in one container at every moment: the spare books, or its shelf. What stands on a shelf is only a copy of what the shelf holds, made by the game as when the player fills it himself.}

Int Property Places Auto
{Books that all the shelves hold together.}
Message Property FullMessage Auto
{Receives the number of books.}
Message Property NoMoreMessage Auto
{Receives the number of books.}
Message Property LeftMessage Auto
{Receives the number of books.}
Message Property NoneMessage Auto
Message Property AlreadyFullMessage Auto
Message Property BackMessage Auto
{Receives the number of books.}
Message Property NothingBackMessage Auto
Message Property BackLeftMessage Auto
{Receives the number of books.}

; What Job holds.
Int Property Nothing = 0 AutoReadOnly Hidden
Int Property Filling = 1 AutoReadOnly Hidden
Int Property Emptying = 2 AutoReadOnly Hidden

Float Property Watch = 5.0 AutoReadOnly Hidden
{Seconds between two looks at the hands.}

Int Job
Bool Started   ; every hand is at work
Int Looks      ; since the job began, while it has not started
Bool Left      ; the player went away
Int Moved
Cell Room
Form[] Shelves
Int NextOne

; What a book is, read once per job.
Form[] Known   ; every book that the Great Library shows
Form[] Routed  ; those, and its papers
Form[] Guarded
Form[] ForQuests
Form Deed

; The spare books, one copy of each title before the second ones. Read twice: each title is taken once, then the rest is counted.
Form[] Kinds
Int[] Copies
Int NextKind
Int Pass
Int Given      ; by this pass
Int Waiting    ; books that a hand has asked for and that have not left the chest yet
Bool Reading
Bool RanOut
Int Strangers  ; spare books of other mods, by the last count

; ---- What the plugin holds

; BSC_StudyShelvesRef
BSC_StudyShelves Function Get() Global
	Return Game.GetFormFromFile(0x0F0370, BSC_Hall.PluginName()) as BSC_StudyShelves
EndFunction

; BSC_StudyShelfList: the nearest bookcase of the lectern first, and in each one the shelf at eye level.
FormList Function ShelfList() Global
	Return Game.GetFormFromFile(0x0F0371, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_StudyHands
FormList Function Hands() Global
	Return Game.GetFormFromFile(0x0F0372, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_StudyBooks: every record that has its place on a shelf of the Great Library.
FormList Function BookList() Global
	Return Game.GetFormFromFile(0x0F0373, BSC_Hall.PluginName()) as FormList
EndFunction

; ---- For the lectern, which waits for nothing

Bool Function IsBusy()
	Return Job != Nothing
EndFunction

; One question for all of them: the game adds up a list. Those of other mods were counted when the player came in.
Int Function CountSpare()
	Return BSC_Library.Spare().GetItemCount(BookList()) + Strangers
EndFunction

Int Function CountFree()
	Form[] All = ShelfList().ToArray()
	Int Free = Places
	Int Index = All.Length
	While Index > 0
		Index -= 1
		Int Held = (All[Index] as PlayerBookShelfContainerScript).CurrentBookAmount
		If Held > 0
			Free -= Held
		EndIf
	EndWhile
	If Free < 0
		Return 0
	EndIf
	Return Free
EndFunction

; A moment of work for each title of another mod: when the player comes in, and after each job.
Function CountStrangers()
	If Job != Nothing
		Return
	EndIf
	LearnBooks()
	ObjectReference Chest = BSC_Library.Spare()
	Form[] There = Chest.GetContainerForms()
	Int Sum = 0
	Int Index = There.Length
	While Index > 0
		Index -= 1
		If There[Index] && Known.Find(There[Index]) < 0 && IsForShelf(There[Index])
			Sum += Chest.GetItemCount(There[Index])
		EndIf
	EndWhile
	Strangers = Sum
EndFunction

; ---- A job

; False while another one is at work.
Bool Function Begin(Int aiJob)
	If Job != Nothing
		Return False
	EndIf
	Job = aiJob
	Started = False
	Looks = 0
	Left = False
	Moved = 0
	NextOne = 0
	NextKind = 0
	Pass = 0
	Given = 0
	Waiting = 0
	Reading = False
	RanOut = False
	RegisterForSingleUpdate(Watch)
	Room = GetParentCell()
	Shelves = ShelfList().ToArray()
	LearnBooks()
	If aiJob == Filling
		ReadKinds()
	EndIf

	Form[] All = Hands().ToArray()
	Int Index = 0
	While Index < All.Length
		(All[Index] as BSC_ShelfHand).Work(aiJob)
		Index += 1
	EndWhile
	Started = True
	Rested()
	Return True
EndFunction

Function LearnBooks()
	Known = BookList().ToArray()
	Routed = BSC_Library.RouteList().ToArray()
	Guarded = BSC_Library.Get().GuardedForms()
	ForQuests = BSC_QuestItems.HeldBy(BSC_Library.Spare())
	Deed = BSC_Castle.GetDeed()
EndFunction

; The next shelf to see to, None when there is no reason to go on.
ObjectReference Function NextShelf()
	If NextOne >= Shelves.Length || (Job == Filling && RanOut)
		Return None
	EndIf
	Int Mine = NextOne
	NextOne += 1
	If !Room || !Room.IsAttached()
		Left = True
		Return None
	EndIf
	Return Shelves[Mine] as ObjectReference
EndFunction

; A hand has seen to a shelf.
Function Tell(Int aiBooks)
	Moved += aiBooks
EndFunction

; A hand has nothing left to do: the last one closes the job.
Function Rested()
	If Job != Nothing && Started && !IsAnyoneAtWork()
		Finish()
	EndIf
EndFunction

Bool Function IsAnyoneAtWork()
	FormList All = Hands()
	Int Index = All.GetSize()
	While Index > 0
		Index -= 1
		If (All.GetAt(Index) as BSC_ShelfHand).AtWork
			Return True
		EndIf
	EndWhile
	Return False
EndFunction

Function Finish()
	If Job == Nothing
		Return ; two hands were the last one
	EndIf
	Int Done = Job
	Job = Nothing
	If Done == Filling
		TellFilled()
	ElseIf Left
		BackLeftMessage.Show(Moved)
	ElseIf Moved == 0
		NothingBackMessage.Show()
	Else
		BackMessage.Show(Moved)
	EndIf
	CountStrangers()
EndFunction

Function TellFilled()
	If RanOut && Moved == 0
		NoneMessage.Show()
	ElseIf RanOut
		NoMoreMessage.Show(Moved)
	ElseIf Left
		LeftMessage.Show(Moved)
	ElseIf Moved == 0
		AlreadyFullMessage.Show()
	Else
		FullMessage.Show(Moved)
	EndIf
EndFunction

; The watch: a hand whose script a new version of the mod has cut short starts its shelf again. It only runs during a job.
Event OnUpdate()
	If Job == Nothing
		Return
	EndIf
	If !Started
		Looks += 1
		If Looks > 2
			Started = True ; nobody is there any more to say so
		EndIf
	Else
		Form[] All = Hands().ToArray()
		Int Index = All.Length
		While Index > 0
			Index -= 1
			(All[Index] as BSC_ShelfHand).Look()
		EndWhile
		Rested()
	EndIf
	If Job != Nothing
		RegisterForSingleUpdate(Watch)
	EndIf
EndEvent

; ---- Which book comes next

; The next spare book for a shelf, None when there is no more. Whoever gets one calls Took once it has left the chest.
Form Function NextBook()
	Int Tries = 60
	While !RanOut
		Int Index = NextIndex()
		If Index >= 0
			Form Item = Kinds[Index]
			Waiting += 1
			If Pass > 2 || (IsForShelf(Item) && HasMore(Item, Index))
				Given += 1
				Return Item
			EndIf
			Waiting -= 1
		ElseIf Waiting > 0 || Reading
			Utility.Wait(0.05) ; the last books of this pass are on their way
			Tries -= 1
			If Tries <= 0 ; whoever had them was cut short
				Tries = 60
				Waiting = 0
				Reading = False
			EndIf
		Else
			NextPass()
		EndIf
	EndWhile
	Return None
EndFunction

Function Took()
	If Waiting > 0
		Waiting -= 1
	EndIf
EndFunction

; Where the next one is in Kinds, -1 at the end of the pass. It asks nobody anything: two hands never get the same one.
Int Function NextIndex()
	If Reading
		Return -1
	EndIf
	While NextKind < Kinds.Length
		Int Index = NextKind
		NextKind += 1
		If Pass <= 2
			If Kinds[Index]
				Return Index
			EndIf
		ElseIf Copies[Index] > 0
			Copies[Index] = Copies[Index] - 1
			Return Index
		EndIf
	EndWhile
	Return -1
EndFunction

; The first pass takes one of each without counting. The second one counts: those after it know how many are left.
Bool Function HasMore(Form akItem, Int aiIndex)
	If Pass < 2
		Return True
	EndIf
	Int There = BSC_Library.Spare().GetItemCount(akItem)
	Copies[aiIndex] = There - 1
	Return There > 0
EndFunction

Function NextPass()
	If Given == 0
		RanOut = True
	ElseIf Pass == 1
		ReadKinds()
	Else
		Pass += 1
		Given = 0
		NextKind = 0
	EndIf
EndFunction

Function ReadKinds()
	Reading = True
	Form[] There = BSC_Library.Spare().GetContainerForms()
	Kinds = There
	Copies = Utility.CreateIntArray(There.Length + 1)
	Pass += 1
	Given = 0
	NextKind = 0
	Reading = False
EndFunction

; Whether something is a book that looks well on a shelf, and that nothing else needs. Papers stay in the chest: a sheet has no back.
Bool Function IsForShelf(Form akItem)
	If !(akItem as Book)
		Return False
	ElseIf Known.Find(akItem) < 0 && (Routed.Find(akItem) >= 0 || StringUtil.Find(akItem.GetWorldModelPath(), "note") >= 0)
		Return False
	EndIf
	Return !MustStay(akItem)
EndFunction

; The deed of the castle, and what a quest needs: nobody moves those.
Bool Function MustStay(Form akItem)
	Return akItem == Deed || BSC_Library.Get().IsNeeded(akItem, ForQuests, Guarded, False)
EndFunction
