ScriptName BSC_Coffer Extends ObjectReference
{Strongbox or chest of the household: brought up to date just before the player looks into it.}

BSC_Household Property Household Auto

Event OnInit()
	BlockActivation()
EndEvent

Event OnLoad()
	BlockActivation()
EndEvent

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		If akActionRef != Game.GetPlayer()
			Activate(akActionRef, True)
			Return
		EndIf

		GoToState("Busy")
		Household.Settle()
		Activate(akActionRef, True)
		GoToState("Ready")
	EndEvent
EndState

; The accounts take a moment: a second press must not open it again.
State Busy
	Event OnActivate(ObjectReference akActionRef)
		If akActionRef != Game.GetPlayer()
			Activate(akActionRef, True)
		EndIf
	EndEvent
EndState
