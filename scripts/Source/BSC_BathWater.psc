ScriptName BSC_BathWater Extends ObjectReference
{Water of a bath: stepping in does what the towel beside it does, once in a while, and undresses the player.}

BSC_Refreshment Property Bath Auto
{The towel: it keeps the time of the last bath.}

; No property for the bather: the water of a save made before it existed would keep it empty.
Event OnTriggerEnter(ObjectReference akActionRef)
	; The triggers of other mods in the same water count too.
	If !(akActionRef as Actor)
		Return
	EndIf

	BSC_Bather Bather = BSC_Bather.Wake()
	If akActionRef == Game.GetPlayer()
		If Bather
			Bather.Enter()
		EndIf
		Bath.Enter()
	ElseIf Bather
		Bather.WatchPeople()
	EndIf
EndEvent
