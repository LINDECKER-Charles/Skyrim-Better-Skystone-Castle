ScriptName BSC_LibraryDrop Extends BSC_LibraryChest
{The book return of the Great Library. Once it is closed, each book that is missing goes to its shelf and each paper to its cabinet; the copies in excess, and the books that the library
does not know, go to the spare books; anything else, and what another room shows, comes back to the player.}

Message Property SortedMessage Auto
{Numbers: on the shelves, in the cabinets, among the spare books, back to the player.}

Event OnCellAttach()
	ReturnToSpot()
	Resume()
EndEvent

; Asked by the library when a game is loaded.
Event OnUpdate()
	Resume()
EndEvent

; A save made while it sorted leaves the rest inside.
Function Resume()
	BSC_Library Library = BSC_Library.Get()
	If !Library || Library.IsBusy()
		Return
	EndIf
	BlockActivation(False)
	GoToState("Ready")
	If GetNumItems() > 0 || UI.IsMenuOpen("ContainerMenu")
		Sort(Library)
	EndIf
	; Long, and once per loaded game: not under the hand of the player, who may be on the way to the register.
	Library.CountHeld()
	Library.LearnRoutes()
EndFunction

; It files the papers, and keeps none.
Function Changed()
EndFunction

Function WaitUntilClosed()
	While UI.IsMenuOpen("ContainerMenu")
		Utility.Wait(0.5)
	EndWhile
EndFunction

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		If akActionRef != Game.GetPlayer()
			Return
		EndIf
		GoToState("Sorting")
		; Wait does not elapse while a menu pauses the game. The loop covers mods that keep the game running in menus.
		Utility.Wait(0.5)
		WaitUntilClosed()
		Sort(BSC_Library.Get())
		GoToState("Ready")
	EndEvent
EndState

State Sorting
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState

Function Sort(BSC_Library akLibrary)
	BlockActivation(True)
	; Someone may still have it open, after a load for instance.
	WaitUntilClosed()
	; The register may be at work: a few minutes at most, with a very full bag and a slow machine.
	Int Tries = 300
	While Tries > 0 && GetNumItems() > 0
		Tries -= 1
		If akLibrary.Sort(Self, Game.GetPlayer())
			SortedMessage.Show(akLibrary.Shelved, akLibrary.Filed, akLibrary.Spared, akLibrary.Refused)
			Tries = 0
		Else
			Utility.Wait(1.0)
		EndIf
	EndWhile
	BlockActivation(False)
EndFunction
