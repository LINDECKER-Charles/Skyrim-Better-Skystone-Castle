ScriptName BSC_SignPrice Extends ObjectReference
{Stands beside the sign that sells the castle, and has it ask for the price of the level that the player chose. The sign can only be reached while the player
is around the gate, and the level is mostly chosen elsewhere: each arrival looks again.}

; Of the last arrival. The sign may get its script a moment after the place loads.
Int Tries

Event OnCellAttach()
	Tries = 10
	RegisterForSingleUpdate(1.0)
EndEvent

Event OnUpdate()
	Tries -= 1
	If !BSC_Castle.PriceSign() && Tries > 0
		RegisterForSingleUpdate(1.0)
	EndIf
EndEvent
