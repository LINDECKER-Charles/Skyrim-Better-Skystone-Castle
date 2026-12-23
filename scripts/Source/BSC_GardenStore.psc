ScriptName BSC_GardenStore Extends ObjectReference
{The Harvest Store: what the gardener picked is brought in just before the player looks into it.}

BSC_Gardens Property Gardens Auto

Event OnInit()
	BlockActivation()
EndEvent

Event OnLoad()
	BlockActivation()
EndEvent

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		If akActionRef != Game.GetPlayer()
			Return
		EndIf

		GoToState("Busy")
		Gardens.Settle()
		Activate(akActionRef, True)
		GoToState("Ready")
	EndEvent
EndState

; Counting takes a moment: a second press must not open it again.
State Busy
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState
