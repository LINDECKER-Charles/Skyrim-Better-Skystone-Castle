ScriptName BSC_BathWatch Extends ObjectReference
{Laid over a bath of the castle where people undress: whoever steps in is looked after, in case a door takes them away without their clothes.}

Event OnCellAttach()
	BSC_Bather.Look()
EndEvent

Event OnTriggerEnter(ObjectReference akActionRef)
	If akActionRef as Actor && akActionRef != Game.GetPlayer()
		BSC_Bather.Look()
	EndIf
EndEvent
