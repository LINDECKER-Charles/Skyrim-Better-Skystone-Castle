ScriptName BSC_GardenPlant Extends ObjectReference
{One of the six plants that the first version placed in a bed, and that only answered for it. Nothing places them any more: this is for the ones that a save still holds.}

BSC_GardenBed Property Bed Auto Hidden

; Its bed takes it away, unless the save was made while it was being placed: no bed would know of it then.
Event OnLoad()
	DisableNoWait()
	Delete()
EndEvent

Event OnActivate(ObjectReference akActionRef)
	If Bed && akActionRef == Game.GetPlayer()
		Bed.Activate(akActionRef)
	EndIf
EndEvent
