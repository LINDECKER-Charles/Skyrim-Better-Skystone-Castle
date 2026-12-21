ScriptName BSC_DecorRegister Extends ObjectReference
{Decoration ledger, one per room: lets the player choose how that room is decorated.}

BSC_DecorSlot[] Property Slots Auto
{What can be changed in the room.}
Message Property Menu Auto
{One button per slot, in the order of Slots, then one to leave.}

; The player left without an answer: what was on trial goes back.
Event OnCellDetach()
	Int Index = Slots.Length
	While Index > 0
		Index -= 1
		Slots[Index].EndTrial()
	EndWhile
EndEvent

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		If akActionRef != Game.GetPlayer()
			Return
		EndIf

		GoToState("Busy")
		Consult()
		GoToState("Ready")
	EndEvent
EndState

State Busy
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState

; A style on trial is settled before anything else is chosen.
Function Consult()
	BSC_DecorSlot Trial = FindTrial()
	If Trial
		Trial.Conclude()
		Return
	EndIf

	If Slots.Length == 1
		Slots[0].Open()
		Return
	EndIf

	Int Slot = Menu.Show()
	If Slot < Slots.Length
		Slots[Slot].Open()
	EndIf
EndFunction

BSC_DecorSlot Function FindTrial()
	Int Index = Slots.Length
	While Index > 0
		Index -= 1
		If Slots[Index].IsTrying()
			Return Slots[Index]
		EndIf
	EndWhile
	Return None
EndFunction
