ScriptName BSC_GardenPlan Extends BSC_Usable
{Planting plan of a part of the gardens: one gesture for all of its beds.}

BSC_Gardens Property Gardens Auto
BSC_GardenPart Property Part Auto
Message Property Menu Auto
{Gather, plant one crop everywhere, plant the first selection again, leave.}
Message Property NothingMessage Auto
Message Property PlantedMessage Auto

Function Use()
	If !Part.Propose()
		Return
	EndIf
	Int Choice = Menu.Show()
	If Choice == 0
		If Part.Gather(Game.GetPlayer(), Gardens.GetMostDays()) == 0
			NothingMessage.Show()
		EndIf
	ElseIf Choice == 1
		BSC_Crop Crop = Gardens.ChooseCrop()
		If Crop
			Part.Sow(Crop)
			PlantedMessage.Show()
		EndIf
	ElseIf Choice == 2
		Part.Sow(None)
		PlantedMessage.Show()
	EndIf
EndFunction
