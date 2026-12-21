ScriptName BSC_Harvest Extends BSC_Service
{Basket of the garden: what was picked since the last time, of the crop the player chooses.}

Message Property Menu Auto
{One button per crop, then one to leave.}
LeveledItem[] Property Crops Auto
{What a basket of each crop holds, in the order of the buttons.}

Bool Function Serve()
	Int Crop = Menu.Show()
	If Crop < 0 || Crop >= Crops.Length
		Return False
	EndIf
	Game.GetPlayer().AddItem(Crops[Crop])
	Return True
EndFunction
