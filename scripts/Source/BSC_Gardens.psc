ScriptName BSC_Gardens Extends ObjectReference
{The Terraced Gardens as a whole: the harvest that the gardener brings to the store.}

FormList Property Parts Auto
{The parts, each one a BSC_GardenPart.}
BSC_Person Property Gardener Auto
ObjectReference Property Store Auto
{Where the harvest goes.}

; The harvest of the gardener waits that long for the player.
Int Property TendedDays = 14 AutoReadOnly Hidden

Bool Function IsTended()
	Return Gardener.IsOwned()
EndFunction

; Nobody else brings anything in: the player picks the plants themselves.
Int Function GetMostDays()
	If IsTended()
		Return TendedDays
	EndIf
	Return 0
EndFunction

; Brings in what the gardener picked since the last time.
Function Settle()
	If !IsTended()
		Return
	EndIf
	Int Index = Parts.GetSize()
	While Index > 0
		Index -= 1
		BSC_GardenPart Part = Parts.GetAt(Index) as BSC_GardenPart
		If Part.IsOwned()
			Part.Gather(Store, TendedDays)
		EndIf
	EndWhile
EndFunction

Function Keep(BSC_Crop akCrop, Int aiDays)
	If aiDays > 0
		Store.AddItem(akCrop.Item, aiDays * akCrop.Yield, True)
	EndIf
EndFunction
