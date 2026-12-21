ScriptName BSC_VipRegister Extends BSC_Usable
{Register of the VIP Quarters: gives a bed to every follower who came with the player.}

BSC_VipQuarters Property House Auto
Message Property Menu Auto
{Receives the beds taken and the beds of the room. The first button gives a bed to everyone.}

Function Use()
	If Menu.Show(House.CountOwners(), House.Spots.Length) == 0
		House.SendEveryone()
	EndIf
EndFunction
