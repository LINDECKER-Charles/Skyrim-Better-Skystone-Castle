ScriptName BSC_Coffer Extends ObjectReference
{Strongbox or chest of the household: brought up to date just before the player looks into it.}

BSC_Household Property Household Auto

Event OnInit()
	BlockActivation()
EndEvent

Event OnLoad()
	BlockActivation()
EndEvent

Event OnActivate(ObjectReference akActionRef)
	If akActionRef == Game.GetPlayer()
		Household.Settle()
	EndIf
	Activate(akActionRef, True)
EndEvent
