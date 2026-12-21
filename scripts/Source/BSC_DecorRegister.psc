ScriptName BSC_DecorRegister Extends ObjectReference
{Ledger at the entrance of the Collection Hall: lets the player choose how the hall is decorated.}

BSC_DecorSlot[] Property Slots Auto
Message Property Menu Auto
{One button per slot, in the order of Slots, then one to leave.}

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		If akActionRef != Game.GetPlayer()
			Return
		EndIf

		GoToState("Busy")
		Int Slot = Menu.Show()
		If Slot < Slots.Length
			Slots[Slot].Open()
		EndIf
		GoToState("Ready")
	EndEvent
EndState

State Busy
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState
