ScriptName BSC_GardenPlant Extends ObjectReference
{One of the plants of a bed. The player often points at it rather than at the bed: it answers for the bed.}

BSC_GardenBed Property Bed Auto Hidden

Event OnActivate(ObjectReference akActionRef)
	If Bed && akActionRef == Game.GetPlayer()
		Bed.Activate(akActionRef)
	EndIf
EndEvent
