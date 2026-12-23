ScriptName BSC_LibraryRegister Extends ObjectReference
{Register of the Great Library: takes the books that are missing from the player and from the crafting wing, tells how far each section is, and gives everything back.}

FormList Property Workshop Auto
{Containers of the crafting wing that hold books and papers: the library takes them all.}
FormList Property WorkshopTomes Auto
{Its bookcases of spell tomes: the library only takes what it misses, one of each.}
Message Property Menu Auto
{Buttons, in order: place what I carry, bring the books, recipes and missing tomes of the crafting wing, how many of each, show or hide the missing ones, take everything back, leave.}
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

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		Actor Player = Game.GetPlayer()
		BSC_Library Library = BSC_Library.Get()
		If akActionRef != Player || !Library
			Return
		EndIf
		GoToState("Open")
		Int[] Count = Library.Tally()
		Handle(Menu.Show(Count[0], Count[1]), Library, Player)
		GoToState("Ready")
	EndEvent
EndState

State Open
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState

Function Handle(Int aiChoice, BSC_Library akLibrary, Actor akPlayer)
	If aiChoice == 0
		If !akLibrary.TakeFrom(akPlayer)
			BusyMessage.Show()
		ElseIf akLibrary.Shelved + akLibrary.Filed + akLibrary.LeftForQuests == 0
			NothingMessage.Show()
		Else
			StoredMessage.Show(akLibrary.Shelved, akLibrary.Filed, akLibrary.LeftForQuests)
		EndIf
	ElseIf aiChoice == 1
		If !akLibrary.SortWorkshop(Workshop, WorkshopTomes)
			BusyMessage.Show()
		ElseIf akLibrary.Shelved + akLibrary.Filed + akLibrary.Spared == 0
			NothingMessage.Show()
		Else
			BroughtMessage.Show(akLibrary.Shelved, akLibrary.Filed, akLibrary.Spared)
		EndIf
	ElseIf aiChoice == 2
		ShowPages(akLibrary)
	ElseIf aiChoice == 3
		akLibrary.ToggleMissing()
	ElseIf aiChoice == 4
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
