ScriptName BSC_BathWater Extends ObjectReference
{Water of a bath: stepping in does what the towel beside it does, once in a while.}

BSC_Refreshment Property Bath Auto
{The towel: it keeps the time of the last bath.}

Event OnTriggerEnter(ObjectReference akActionRef)
	; Followers, guests and the triggers of other mods in the same water count too.
	If akActionRef == Game.GetPlayer()
		Bath.Enter()
	EndIf
EndEvent
