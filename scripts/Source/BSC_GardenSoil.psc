ScriptName BSC_GardenSoil Extends ObjectReference
{A spot of a bed, with the soil of Hearthfire: smooth while it is bare, turned over once something is planted there. The plants stand on it, and it answers for its bed.}

BSC_GardenBed Property Bed Auto

; The bed tells it too, but may show first: a model that is not there yet does not move.
Event OnLoad()
	Show(Bed.GetCrop() as Bool)
EndEvent

Event OnActivate(ObjectReference akActionRef)
	If akActionRef == Game.GetPlayer()
		Bed.Activate(akActionRef)
	EndIf
EndEvent

Function Show(Bool abPlanted)
	If abPlanted
		PlayAnimation("PlayAnim02")
	Else
		PlayAnimation("PlayAnim01")
	EndIf
EndFunction
