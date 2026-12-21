ScriptName BSC_WorksOffer Extends ObjectReference
{Boards across a section to be built, or contract of a merchant for hire: offers the purchase it stands for.}

BSC_Purchase Property Purchase Auto

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		If akActionRef != Game.GetPlayer()
			Return
		EndIf

		GoToState("Busy")
		Purchase.Propose()
		GoToState("Ready")
	EndEvent
EndState

State Busy
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState
