ScriptName BSC_StudyRegister Extends BSC_Usable
{Register of the library beside the Dining Hall: fills its shelves with the spare books of the Great Library, or sends their books back there. See BSC_StudyShelves.}

Message Property Menu Auto
{Receives the number of spare books, then of free places. Its buttons are those of StudyShelvesWriter.MenuButtons, in the order of the numbers below.}
Message Property NotBuiltMessage Auto
Message Property BusyMessage Auto

; Buttons of Menu. The last one leaves.
Int Property FillShelves = 0 AutoReadOnly Hidden
Int Property SendBack = 1 AutoReadOnly Hidden

; Whatever became of the last visit, the register answers again.
Event OnCellAttach()
	GoToState("Ready")
	BSC_StudyShelves All = BSC_StudyShelves.Get()
	If All
		All.CountStrangers()
	EndIf
EndEvent

Function Use()
	BSC_StudyShelves All = BSC_StudyShelves.Get()
	BSC_Library Library = BSC_Library.Get()
	If !All || !Library || !Library.IsBuilt()
		NotBuiltMessage.Show()
		Return
	ElseIf All.IsBusy()
		BusyMessage.Show()
		Return
	EndIf

	Int Choice = Menu.Show(All.CountSpare(), All.CountFree())
	Bool Begun = True
	If Choice == FillShelves
		Begun = All.Begin(All.Filling)
	ElseIf Choice == SendBack
		Begun = All.Begin(All.Emptying)
	EndIf
	If !Begun
		BusyMessage.Show()
	EndIf
EndFunction
