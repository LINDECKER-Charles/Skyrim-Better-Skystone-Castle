ScriptName BSC_Library Extends Quest
{The Great Library as a whole: where each book goes, how many are there, and the preview that fills every shelf, an option of the menu. Everything is looked up by FormID: callers test for None,
in a plugin without the books.
An item is in one container at every moment: it only ever moves by RemoveItem or RemoveAllItems from one to the next, and nothing is made or destroyed. Whatever stops a sorting,
the rest stays where it was.}

; What the last sorting did.
Int Property Shelved Auto Hidden
Int Property Filed Auto Hidden
Int Property Spared Auto Hidden
{Titles, not copies: those move all at once.}
Int Property Refused Auto Hidden
Int Property LeftForQuests Auto Hidden

; None of these relies on an initial value.
; BSC_LibraryRoutes, as an array; for each of its entries the number of the container that it goes to, below 0 for what is shown elsewhere; and those containers.
Form[] Routes
Int[] Owners
Form[] Places
Int RoutesSession
; For each entry of Routes, whether its cabinet holds it. Read again by each sorting.
Bool[] InCabinet
Int PapersFound ; by the last reading of the cabinets
Int PapersInAll ; that the cabinets have a place for
; Whether PapersFound still holds, and how often a cabinet has changed: a reading that something overtook does not count.
Bool PapersKnown
Int PaperMoves
; One sorting at a time. The number changes with each one, and when a game is loaded: a sorting that finds another number stops.
Int Turn
Bool Busy
Bool ShowingMissing
Bool Asked ; the menu asked for a change that is not made yet
Bool Wanted

; ---- What the plugin holds

; BSC_LibraryQuest
BSC_Library Function Get() Global
	Return Game.GetFormFromFile(0x0F0070, BSC_Hall.PluginName()) as BSC_Library
EndFunction

; BSC_LibraryVaults: the chests, in the order of the sections.
FormList Function Vaults() Global
	Return Game.GetFormFromFile(0x0F0071, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_LibraryPreview: 1 while every shelf is full.
GlobalVariable Function Preview() Global
	Return Game.GetFormFromFile(0x0F0072, BSC_Hall.PluginName()) as GlobalVariable
EndFunction

; BSC_LibraryRoutes: the books of the Deep Armory, then each container with the records that go there.
FormList Function RouteList() Global
	Return Game.GetFormFromFile(0x0F0073, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_LibrarySpare
ObjectReference Function Spare() Global
	Return Game.GetFormFromFile(0x0F0074, BSC_Hall.PluginName()) as ObjectReference
EndFunction

; BSC_LibraryQuestItems, made as BSC_QuestItems.Guards.
FormList Function Guards() Global
	Return Game.GetFormFromFile(0x0F0075, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_LibraryCountedQuestItems, made the same way: what a quest looks for on the player, in what people say or in its objectives, without marking it.
FormList Function Counted() Global
	Return Game.GetFormFromFile(0x0F0077, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_LibraryDrop
BSC_LibraryDrop Function Drop() Global
	Return Game.GetFormFromFile(0x0F0076, BSC_Hall.PluginName()) as BSC_LibraryDrop
EndFunction

; Changes each time a game is loaded: what was read from the plugin may have changed with it.
Int Function Session() Global
	BSC_Works Works = BSC_Works.Get()
	If !Works
		Return 0
	EndIf
	Return Works.Session
EndFunction

; BSC_SectionGreatLibraryRef
Bool Function IsBuilt()
	BSC_Purchase Section = Game.GetFormFromFile(0x0F0063, BSC_Hall.PluginName()) as BSC_Purchase
	Return Section && Section.IsOwned()
EndFunction

; ---- Where things go

Function LearnRoutes()
	Int Now = Session()
	If Routes && RoutesSession == Now
		Return
	EndIf
	Form[] All = RouteList().ToArray()
	Int[] NewOwners = Utility.CreateIntArray(All.Length)
	Form[] NewPlaces = Utility.CreateFormArray(32)
	Int Place = -1
	Int Papers = 0
	Bool Filing = False
	Int Index = 0
	While Index < All.Length
		If All[Index] as ObjectReference
			Place += 1
			NewPlaces[Place] = All[Index]
			Filing = !(All[Index] as BSC_LibraryVault)
		ElseIf Filing
			Papers += 1
		EndIf
		NewOwners[Index] = Place
		Index += 1
	EndWhile
	Owners = NewOwners
	Places = NewPlaces
	Routes = All
	PapersInAll = Papers
	RoutesSession = Now
EndFunction

; What is there. The chests know it already, a cabinet is read again: anyone opens it.
Function ReadPlaces()
	LearnRoutes()
	Int Place = 0
	While Place < Places.Length && Places[Place]
		BSC_LibraryVault Vault = Places[Place] as BSC_LibraryVault
		If Vault
			Vault.Learn()
		EndIf
		Place += 1
	EndWhile
	InCabinet = ReadCabinets()
EndFunction

; For each entry of Routes, whether its cabinet holds it. Call LearnRoutes first.
Bool[] Function ReadCabinets()
	Bool[] Found = Utility.CreateBoolArray(Routes.Length)
	Int Before = PaperMoves
	Int Sum = 0
	Int Place = 0
	While Place < Places.Length && Places[Place]
		If !(Places[Place] as BSC_LibraryVault)
			Form[] Inside = (Places[Place] as ObjectReference).GetContainerForms()
			Int Index = Inside.Length
			While Index > 0
				Index -= 1
				Int Route = -1
				If Inside[Index]
					Route = Routes.Find(Inside[Index])
				EndIf
				If Route >= 0 && Owners[Route] == Place && !Found[Route]
					Found[Route] = True
					Sum += 1
				EndIf
			EndWhile
		EndIf
		Place += 1
	EndWhile
	PapersFound = Sum
	PapersKnown = Before == PaperMoves
	Return Found
EndFunction

; ---- Sorting

Bool Function IsBusy()
	Return Busy
EndFunction

; The number of this sorting, 0 while another one is at work.
Int Function Begin()
	If Busy
		Return 0
	EndIf
	Busy = True
	Turn += 1
	Shelved = 0
	Filed = 0
	Spared = 0
	Refused = 0
	LeftForQuests = 0
	Return Turn
EndFunction

; Empties a container: each title that is missing to its shelf, each paper that is missing to its cabinet, every other book to the spare ones. What is no book, belongs to the Deep Armory or
; is needed by a quest goes to akReturn, or stays when it is None. What comes in meanwhile stays. False while another sorting is at work, or when a load has cut this one.
Bool Function Sort(ObjectReference akFrom, Actor akReturn)
	Int Mine = Begin()
	If Mine == 0
		Return False
	EndIf
	BSC_Progress Sign = BSC_Progress.Get()
	If Sign
		Sign.Begin("Great Library", akFrom.GetNumItems(), False)
	EndIf
	ReadPlaces()
	Empty(akFrom, akReturn, GuardedForms(), Mine, Sign)
	Bool Done = End(Mine)
	If Sign
		Sign.Finish()
	EndIf
	Return Done
EndFunction

; What the crafting wing keeps: its books and recipes as Sort does, and from its bookcases of spell tomes one of each title that is missing here. The rest stays there.
Bool Function SortWorkshop(FormList akBins, FormList akTomes)
	Int Mine = Begin()
	If Mine == 0
		Return False
	EndIf
	BSC_Progress Sign = BSC_Progress.Get()
	If Sign
		Sign.Begin("Great Library", CountKinds(akBins) + CountKinds(akTomes), False)
	EndIf
	ReadPlaces()
	Form[] Guarded = GuardedForms()
	Int Index = 0
	While Index < akBins.GetSize() && Mine == Turn
		Empty(akBins.GetAt(Index) as ObjectReference, None, Guarded, Mine, Sign)
		Index += 1
	EndWhile
	Index = 0
	While Index < akTomes.GetSize() && Mine == Turn
		TakeMissing(akTomes.GetAt(Index) as ObjectReference, None, Guarded, Mine, Sign)
		Index += 1
	EndWhile
	Bool Done = End(Mine)
	If Sign
		Sign.Finish()
	EndIf
	Return Done
EndFunction

; Takes from the player what is missing here, one of each. What is worn, marked as a favorite or needed by a quest stays with him, and so does every copy in excess.
Bool Function TakeFrom(Actor akPlayer)
	Int Mine = Begin()
	If Mine == 0
		Return False
	EndIf
	ReadPlaces()
	TakeMissing(akPlayer, akPlayer, GuardedForms(), Mine, None)
	Return End(Mine)
EndFunction

Int Function CountKinds(FormList akContainers)
	Int Sum = 0
	Int Index = akContainers.GetSize()
	While Index > 0
		Index -= 1
		Sum += (akContainers.GetAt(Index) as ObjectReference).GetNumItems()
	EndWhile
	Return Sum
EndFunction

; False when a load has cut the sorting: the game that was loaded has begun another one, or will.
Bool Function End(Int aiTurn)
	If aiTurn == Turn
		Settle()
	EndIf
	Bool Done = aiTurn == Turn
	If Done
		Busy = False
	EndIf
	Return Done
EndFunction

Function Empty(ObjectReference akFrom, Actor akReturn, Form[] akGuarded, Int aiTurn, BSC_Progress akSign)
	Form[] Inside = akFrom.GetContainerForms()
	Form[] ForQuests = BSC_QuestItems.HeldBy(akFrom)
	Form[] Books = Utility.CreateFormArray(Inside.Length)
	Int Known = 0
	Int Index = Inside.Length
	While Index > 0 && aiTurn == Turn
		Index -= 1
		Form Item = Inside[Index]
		Int Route = -1
		If Item
			Route = Routes.Find(Item)
		EndIf
		If Item && (IsRefused(Item, Route) || IsNeeded(Item, ForQuests, akGuarded, True))
			If akReturn
				Int Copies = akFrom.GetItemCount(Item)
				akFrom.RemoveItem(Item, Copies, True, akReturn)
				Refused += Copies
			EndIf
		ElseIf Item
			If Route >= 0
				PutAway(Item, Route, akFrom)
			EndIf
			Books[Known] = Item
			Known += 1
		EndIf
		If akSign && Index % 10 == 0
			akSign.Step(10)
		EndIf
	EndWhile
	If Known > 0 && aiTurn == Turn
		SpareRest(akFrom, Books, aiTurn)
	EndIf
EndFunction

; Copies in excess and books of other mods. Only what was sorted: what has come since stays.
Function SpareRest(ObjectReference akFrom, Form[] akBooks, Int aiTurn)
	ObjectReference Chest = Spare()
	Form[] Left = akFrom.GetContainerForms()
	Int Index = Left.Length
	While Index > 0 && aiTurn == Turn
		Index -= 1
		If Left[Index] && akBooks.Find(Left[Index]) >= 0
			Int Copies = akFrom.GetItemCount(Left[Index])
			If Copies > 0
				akFrom.RemoveItem(Left[Index], Copies, True, Chest)
				Spared += 1
			EndIf
		EndIf
	EndWhile
EndFunction

; akPlayer is None for a container: nothing there is worn nor a favorite.
Function TakeMissing(ObjectReference akFrom, Actor akPlayer, Form[] akGuarded, Int aiTurn, BSC_Progress akSign)
	Form[] Inside = akFrom.GetContainerForms()
	Form[] ForQuests = BSC_QuestItems.HeldBy(akFrom)
	Int Index = Inside.Length
	While Index > 0 && aiTurn == Turn
		Index -= 1
		Form Item = Inside[Index]
		Int Route = -1
		If Item
			Route = Routes.Find(Item)
		EndIf
		If Route >= 0 && IsMissing(Item, Route)
			If IsNeeded(Item, ForQuests, akGuarded, False)
				LeftForQuests += 1
			ElseIf !akPlayer || (!Game.IsObjectFavorited(Item) && !akPlayer.IsEquipped(Item))
				PutAway(Item, Route, akFrom)
			EndIf
		EndIf
		If akSign && Index % 10 == 0
			akSign.Step(10)
		EndIf
	EndWhile
EndFunction

; Not a book, or a book that has its place in the Deep Armory.
Bool Function IsRefused(Form akItem, Int aiRoute)
	If aiRoute >= 0
		Return Owners[aiRoute] < 0
	EndIf
	Return !(akItem as Book)
EndFunction

; Every book and paper that a quest may need. The game is only asked about those.
Form[] Function GuardedForms()
	Form[] Marked = Guards().ToArray()
	Form[] Looked = Counted().ToArray()
	Form[] All = Utility.CreateFormArray(Marked.Length + Looked.Length)
	Int Index = All.Length
	While Index > 0
		Index -= 1
		If Index < Marked.Length
			All[Index] = Marked[Index]
		Else
			All[Index] = Looked[Index - Marked.Length]
		EndIf
	EndWhile
	Return All
EndFunction

Bool Function IsNeeded(Form akItem, Form[] akForQuests, Form[] akGuarded, Bool abByHand)
	If akGuarded.Find(akItem) < 0 && !(akForQuests && akForQuests.Find(akItem) >= 0)
		Return False
	EndIf
	Return BSC_QuestItems.IsNeeded(akItem, akForQuests, abByHand)
EndFunction

Bool Function IsMissing(Form akItem, Int aiRoute)
	If Owners[aiRoute] < 0
		Return False
	EndIf
	BSC_LibraryVault Vault = Places[Owners[aiRoute]] as BSC_LibraryVault
	If Vault
		Return Vault.Lacks(akItem)
	EndIf
	Return !InCabinet[aiRoute]
EndFunction

; One copy to the shelf or to the cabinet, when it is missing there.
Function PutAway(Form akItem, Int aiRoute, ObjectReference akFrom)
	ObjectReference Chest = Places[Owners[aiRoute]] as ObjectReference
	BSC_LibraryVault Vault = Chest as BSC_LibraryVault
	If Vault
		If Vault.Claim(akItem)
			akFrom.RemoveItem(akItem, 1, True, Chest)
			Shelved += 1
		EndIf
	ElseIf !InCabinet[aiRoute]
		InCabinet[aiRoute] = True
		akFrom.RemoveItem(akItem, 1, True, Chest)
		Filed += 1
	EndIf
EndFunction

; The chests have the last word: the books have followed them one by one, this only tells what was missed. Each chest looks by itself, a moment later: a full library takes
; seconds to read, and the player is waiting for the answer.
Function Settle()
	Form[] All = Vaults().ToArray()
	Int Index = All.Length
	While Index > 0
		Index -= 1
		(All[Index] as BSC_LibraryVault).RegisterForSingleUpdate(0.5)
	EndWhile
EndFunction

; Only what stands on the shelves: the cabinets and the spare books open like any container.
Bool Function ReturnAllTo(Actor akPlayer)
	If Begin() == 0
		Return False
	EndIf
	Int Mine = Turn
	FormList All = Vaults()
	Int Index = All.GetSize()
	While Index > 0 && Mine == Turn
		Index -= 1
		(All.GetAt(Index) as ObjectReference).RemoveAllItems(akPlayer, True, True)
	EndWhile
	Return End(Mine)
EndFunction

; For whoever hears that a game was loaded: a sorting that the save has cut stops, and what it left in the book return is sorted again.
Function Loaded()
	Turn += 1
	Busy = False
	BSC_LibraryDrop Box = Drop()
	If Box
		Box.RegisterForSingleUpdate(2.0)
	EndIf
	If Asked
		RegisterForSingleUpdate(1.0)
	EndIf
EndFunction

; ---- The count: each chest keeps its own, so that the register opens at once

Int Function CountHeld()
	Return Tally()[0]
EndFunction

Int Function CountTotal()
	Return Tally()[1]
EndFunction

; The titles on the shelves, then all of them.
Int[] Function Tally()
	Int[] Sums = new Int[2]
	Form[] All = Vaults().ToArray()
	Int Index = All.Length
	While Index > 0
		Index -= 1
		BSC_LibraryVault Vault = All[Index] as BSC_LibraryVault
		If Vault
			If !Vault.HeldIn
				Vault.Learn() ; a save made before the chests counted
			EndIf
			Sums[0] = Sums[0] + Vault.HeldCount
			Sums[1] = Sums[1] + Vault.TotalCount
		EndIf
	EndWhile
	Return Sums
EndFunction

; Titles held in each section, in the order of the shelves.
Int[] Function CountSections()
	Int[] Held = Utility.CreateIntArray(32)
	Form[] All = Vaults().ToArray()
	Int Next = 0
	Int Index = 0
	While Index < All.Length
		BSC_LibraryVault Vault = All[Index] as BSC_LibraryVault
		If !Vault.HeldIn
			Vault.Learn()
		EndIf
		Int[] Here = Vault.HeldIn
		Int Section = 0
		While Section < Here.Length
			Held[Next] = Here[Section]
			Next += 1
			Section += 1
		EndWhile
		Index += 1
	EndWhile
	Return Held
EndFunction

; The shelves as they last counted, for a page that waits for nothing: the titles held, then all of them, for the whole library first. With abEach, the same follows for
; each section, in the order of the shelves. None until every chest has counted.
Int[] Function KnownSections(Bool abEach)
	Int[] Sums = new Int[64]
	Form[] All = Vaults().ToArray()
	Int Next = 2
	Int Index = 0
	While Index < All.Length
		BSC_LibraryVault Vault = All[Index] as BSC_LibraryVault
		If !Vault || !Vault.HeldIn || !Vault.TotalIn || Vault.Reading
			Return None
		EndIf
		Sums[0] = Sums[0] + Vault.HeldCount
		Sums[1] = Sums[1] + Vault.TotalCount
		If abEach
			Int[] Here = Vault.HeldIn
			Int[] Most = Vault.TotalIn
			Int Section = 0
			While Section < Here.Length
				Sums[Next] = Here[Section]
				Sums[Next + 1] = Most[Section]
				Next += 2
				Section += 1
			EndWhile
		EndIf
		Index += 1
	EndWhile
	Return Sums
EndFunction

; Asked after each load, away from any page: only what has never counted, or not since this version.
Function ReadShelves()
	Form[] All = Vaults().ToArray()
	Int Index = All.Length
	While Index > 0
		Index -= 1
		BSC_LibraryVault Vault = All[Index] as BSC_LibraryVault
		If Vault && (!Vault.HeldIn || !Vault.TotalIn || Vault.Reading) ; a save may have cut a reading short
			Vault.Learn()
		EndIf
	EndWhile
EndFunction

; For the menu, which waits for nothing: the papers in the cabinets, then all of them. None until they were counted, or after a change.
Int[] Function KnownPapers()
	If !PapersKnown
		Return None
	EndIf
	Int[] Sum = new Int[2]
	Sum[0] = PapersFound
	Sum[1] = PapersInAll
	Return Sum
EndFunction

; A cabinet was filled or emptied.
Function ForgetPapers()
	PaperMoves += 1
	PapersKnown = False
EndFunction

Int Function CountPapers()
	LearnRoutes()
	ReadCabinets()
	Return PapersFound
EndFunction

; ---- What the shelves show

Bool Function IsPreviewing() Global
	GlobalVariable All = Preview()
	Return All && All.GetValueInt() == 1
EndFunction

Bool Function IsShowingAll() Global
	BSC_Library Library = Get()
	Return IsPreviewing() || (Library && Library.IsShowingMissing())
EndFunction

Bool Function IsShowingMissing()
	Return ShowingMissing
EndFunction

Function ToggleMissing()
	ShowingMissing = !ShowingMissing
	RefreshWithSign()
EndFunction

Function RefreshWithSign()
	FormList All = Vaults()
	Bool Everything = IsShowingAll()
	Int Steps = 0
	Bool Near = False
	Int Index = All.GetSize()
	While Index > 0
		Index -= 1
		BSC_LibraryVault Vault = All.GetAt(Index) as BSC_LibraryVault
		Vault.Learn()
		Steps += Vault.CountChanges(Everything)
		Near = Near || Vault.Is3DLoaded()
	EndWhile
	BSC_Progress Sign = BSC_Progress.Get()
	If Sign
		Sign.Begin("Great Library", Steps, Near)
	EndIf
	RefreshAll(Sign)
	If Sign
		Sign.Finish()
	EndIf
EndFunction

Function RefreshAll(BSC_Progress akSign)
	FormList All = Vaults()
	Bool Everything = IsShowingAll()
	Int Index = All.GetSize()
	While Index > 0
		Index -= 1
		BSC_LibraryVault Vault = All.GetAt(Index) as BSC_LibraryVault
		Vault.Learn()
		Vault.Refresh(Everything, akSign)
	EndWhile
EndFunction

; ---- The preview of the menu, as in the Deep Armory

Bool Function IsWaiting()
	Return Asked
EndFunction

; What the player asked for last.
Bool Function IsOn()
	If Asked
		Return Wanted
	EndIf
	Return IsPreviewing()
EndFunction

; Updates only run once the game is unpaused: the menu never waits for the room.
Function Ask(Bool abShown)
	Wanted = abShown
	Asked = True
	If !IsRunning()
		Start() ; a quest that starts with the game does not always start in a save made before it existed
	EndIf
	RegisterForSingleUpdate(0.1)
EndFunction

Event OnUpdate()
	If !Asked
		Return
	EndIf
	Asked = False
	Preview().SetValueInt(Wanted as Int)
	RefreshWithSign()
EndEvent
