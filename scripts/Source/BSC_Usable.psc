ScriptName BSC_Usable Extends ObjectReference
{Something the player uses with the activation key. Nobody else can, and a second press does not start it twice.}

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		If akActionRef != Game.GetPlayer()
			Return
		EndIf

		GoToState("Busy")
		Use()
		GoToState("Ready")
	EndEvent
EndState

State Busy
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState

Function Use()
EndFunction
