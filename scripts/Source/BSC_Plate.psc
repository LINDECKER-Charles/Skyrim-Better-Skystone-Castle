ScriptName BSC_Plate Extends BSC_Usable
{Plate of the player at the table of the dining hall.}

BSC_Kitchen Property Kitchen Auto

Function Use()
	Kitchen.Eat()
EndFunction
