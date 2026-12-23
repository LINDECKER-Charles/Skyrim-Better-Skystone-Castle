ScriptName BSC_GardenPlan Extends BSC_Usable
{Planting plan of a part of the gardens: one gesture for all of its beds.}

BSC_Gardens Property Gardens Auto
BSC_GardenPart Property Part Auto
Message Property Menu Auto
{Plant the bare beds, gather, clear every bed, leave.}
Message Property NothingMessage Auto

Function Use()
	If !Part.Propose()
		Return
	EndIf
	BSC_GardenBag Bag = BSC_GardenBag.Get()
	Int Choice = Menu.Show()
	If Choice == 0
		BSC_GardenBed[] Bare = Part.GetBareBeds()
		If Bare[0]
			Bag.Fill(Bare)
		Else
			Bag.FullMessage.Show()
		EndIf
	ElseIf Choice == 1
		If Part.Gather(Game.GetPlayer(), Gardens.GetMostDays()) == 0
			NothingMessage.Show()
		EndIf
	ElseIf Choice == 2
		Part.Uproot(Game.GetPlayer())
		Bag.ClearedMessage.Show()
	EndIf
EndFunction
