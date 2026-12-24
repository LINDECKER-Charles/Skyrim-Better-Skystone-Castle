ScriptName BSC_LibraryRegister Extends ObjectReference
{Register of the Great Library: takes the books of the player, all of them or the missing ones, and those of the crafting wing, tells how far each section is, and gives everything back.}

FormList Property Workshop Auto
{Containers of the crafting wing that hold books and papers: the library takes them all.}
FormList Property WorkshopTomes Auto
{Its bookcases of spell tomes: the library only takes what it misses, one of each.}
Message Property Menu Auto
{Its buttons are those of BookWriter.MenuButtons, in the order of the numbers below.}
Message Property BooksPage Auto
{Titles of the sections, without the spell tomes.}
Message Property TomesPage Auto
{Spell tomes by school, then the papers of the cabinets.}
Message Property StoredMessage Auto
{Numbers: on the shelves, in the cabinets, left for a quest.}
Message Property BroughtMessage Auto
{Numbers: on the shelves, in the cabinets, among the spare books.}
Message Property NothingMessage Auto
Message Property BusyMessage Auto
Message Property ReturnedMessage Auto

; Buttons of Menu. The last one leaves.
Int Property PlaceAll = 0 AutoReadOnly Hidden
Int Property PlaceMissing = 1 AutoReadOnly Hidden
Int Property FetchWorkshop = 2 AutoReadOnly Hidden
Int Property OpenMore = 3 AutoReadOnly Hidden

; Buttons of MoreMenu, as BookWriter.MoreButtons. The last one leaves.
Int Property CountTitles = 0 AutoReadOnly Hidden
Int Property ToggleMissing = 1 AutoReadOnly Hidden
Int Property TakeBack = 2 AutoReadOnly Hidden
Int Property GoBack = 3 AutoReadOnly Hidden

; BSC_LibraryMore. By number: the register of a save made before it has no such property.
Message Function MoreMenu() Global
	Return Game.GetFormFromFile(0x0F0310, BSC_Hall.PluginName()) as Message
EndFunction

; Whatever became of the last visit, the register answers again.
Event OnCellAttach()
	BSC_Library Library = BSC_Library.Get()
	If Library && !Library.IsBusy()
		GoToState("Ready")
	EndIf
EndEvent

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		Actor Player = Game.GetPlayer()
		BSC_Library Library = BSC_Library.Get()
		If akActionRef != Player || !Library
			Return
		EndIf
		GoToState("Open")
		Int[] Count = Library.Tally()
		Bool Asks = True
		While Asks
			Asks = False
			Int Choice = Menu.Show(Count[0], Count[1])
			If Choice == OpenMore
				Choice = MoreMenu().Show()
				Asks = Choice == GoBack
				HandleMore(Choice, Library, Player)
			Else
				Handle(Choice, Library, Player)
			EndIf
		EndWhile
		GoToState("Ready")
	EndEvent
EndState

State Open
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState

Function Handle(Int aiChoice, BSC_Library akLibrary, Actor akPlayer)
	If aiChoice == PlaceAll
		TakeAll(akLibrary, akPlayer)
	ElseIf aiChoice == PlaceMissing
		If !akLibrary.TakeFrom(akPlayer)
			BusyMessage.Show()
		ElseIf akLibrary.Shelved + akLibrary.Filed + akLibrary.LeftForQuests == 0
			NothingMessage.Show()
		Else
			StoredMessage.Show(akLibrary.Shelved, akLibrary.Filed, akLibrary.LeftForQuests)
		EndIf
	ElseIf aiChoice == FetchWorkshop
		If !akLibrary.SortWorkshop(Workshop, WorkshopTomes)
			BusyMessage.Show()
		ElseIf akLibrary.Shelved + akLibrary.Filed + akLibrary.Spared == 0
			NothingMessage.Show()
		Else
			BroughtMessage.Show(akLibrary.Shelved, akLibrary.Filed, akLibrary.Spared)
		EndIf
	EndIf
EndFunction

Function HandleMore(Int aiChoice, BSC_Library akLibrary, Actor akPlayer)
	If aiChoice == CountTitles
		ShowPages(akLibrary)
	ElseIf aiChoice == ToggleMissing
		akLibrary.ToggleMissing()
	ElseIf aiChoice == TakeBack
		If akLibrary.ReturnAllTo(akPlayer)
			ReturnedMessage.Show()
		Else
			BusyMessage.Show()
		EndIf
	EndIf
EndFunction

Function ShowPages(BSC_Library akLibrary)
	Int[] Held = akLibrary.CountSections()
	BooksPage.Show(Held[0], Held[1], Held[2], Held[3], Held[4], Held[5], Held[6], Held[7])
	TomesPage.Show(Held[8], Held[9], Held[10], Held[11], Held[12], akLibrary.CountPapers())
EndFunction

; ---- All my books

Function TakeAll(BSC_Library akLibrary, Actor akPlayer)
	Bool Occupied = akLibrary.IsBusy()
	If akLibrary.TakeAllFrom(akPlayer)
		String Told = PlacedText(akLibrary) + KeptText(akLibrary)
		If Told == ""
			Debug.Notification("I carry no book.")
		Else
			Debug.MessageBox(Told)
		EndIf
	ElseIf Occupied
		BusyMessage.Show()
	Else
		Debug.Notification("The sorting was cut short: the other books are still with me.")
	EndIf
EndFunction

; Only what there is to say: a record would show a line for each zero.
String Function PlacedText(BSC_Library akLibrary)
	Int Sum = akLibrary.Shelved + akLibrary.Filed + akLibrary.Spared
	If Sum == 0
		Return ""
	EndIf
	Return "Books and papers put away: " + Sum + Line("On the shelves", akLibrary.Shelved) + Line("In the cabinets", akLibrary.Filed) + Line("Among the spare books", akLibrary.Spared)
EndFunction

String Function KeptText(BSC_Library akLibrary)
	Int Sum = akLibrary.LeftForQuests + akLibrary.LeftAsFavorites + akLibrary.LeftForDisplay + akLibrary.LeftToRead + akLibrary.LeftUnknown
	If Sum == 0
		Return ""
	EndIf
	String Before = ""
	If akLibrary.Shelved + akLibrary.Filed + akLibrary.Spared > 0
		Before = "\n\n"
	EndIf
	Return Before + "Still with me: " + Sum + Line("Needed by a quest", akLibrary.LeftForQuests) + Line("Favorites", akLibrary.LeftAsFavorites) + Line("For the Deep Armory or the Collection Hall", akLibrary.LeftForDisplay) + Line("Spell tomes to read", akLibrary.LeftToRead) + Line("From other mods, and a quest may need them (the book return takes them)", akLibrary.LeftUnknown)
EndFunction

String Function Line(String asWhat, Int aiCount)
	If aiCount == 0
		Return ""
	EndIf
	Return "\n" + asWhat + ": " + aiCount
EndFunction
