ScriptName BSC_VipTome Extends BSC_Usable
{Spell tome at the entrance of the VIP Quarters: gives back the spell and the power that send a companion there, as often as needed. It is never taken nor used up:
the game would destroy it with the first reading, and no copy of it may end up in the bag of the player.}

BSC_VipQuarters Property House Auto
Message Property KnownMessage Auto

; Again on every load, as the game does for its own: the block may not be kept with the save.
Event OnInit()
	BlockActivation(True)
EndEvent

Event OnLoad()
	BlockActivation(True)
	BSC_Hall.Freeze(Self)
EndEvent

Function Use()
	If !House.GiveSpells()
		KnownMessage.Show()
	EndIf
EndFunction
