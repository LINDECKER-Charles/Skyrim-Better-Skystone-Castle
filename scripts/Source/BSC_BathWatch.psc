ScriptName BSC_BathWatch Extends ObjectReference
{Laid over a bath of the castle where people undress: whoever steps in is looked after, in case a door takes them away without their clothes.}

Event OnTriggerEnter(ObjectReference akActionRef)
	If akActionRef as Actor && akActionRef != Game.GetPlayer()
		BSC_Bather Bather = BSC_Bather.Wake()
		If Bather
			Bather.WatchPeople()
		EndIf
	EndIf
EndEvent
