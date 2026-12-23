ScriptName BSC_Gardens Extends ObjectReference
{The Terraced Gardens as a whole: what can grow there, and the harvest that the gardener brings to the store.}

FormList Property Parts Auto
{The parts, each one a BSC_GardenPart.}
BSC_Person Property Gardener Auto
ObjectReference Property Store Auto
{Where the harvest goes.}

Message Property FamilyMenu Auto
{One button per family of crops, then one to leave.}
FormList Property CropMenus Auto
{Menu of each family, in the same order: one button per crop, then one to go back.}
FormList Property Families Auto
{Crops of each family: a list of lists, in the order of the buttons.}

; The beds wait that long for the player while someone tends them.
Int Property TendedDays = 14 AutoReadOnly Hidden

Bool Function IsTended()
	Return Gardener.IsOwned()
EndFunction

Int Function GetMostDays()
	If IsTended()
		Return TendedDays
	EndIf
	Return 1
EndFunction

; None when the player leaves the menu.
BSC_Crop Function ChooseCrop()
	Int Family = FamilyMenu.Show()
	While Family >= 0 && Family < Families.GetSize()
		FormList Crops = Families.GetAt(Family) as FormList
		Int Choice = (CropMenus.GetAt(Family) as Message).Show()
		If Choice >= 0 && Choice < Crops.GetSize()
			Return Crops.GetAt(Choice) as BSC_Crop
		EndIf
		Family = FamilyMenu.Show()
	EndWhile
	Return None
EndFunction

; Brings in what the gardener picked since the last time.
Function Settle()
	If !IsTended()
		Return
	EndIf
	Int Index = Parts.GetSize()
	While Index > 0
		Index -= 1
		BSC_GardenPart Part = Parts.GetAt(Index) as BSC_GardenPart
		If Part.IsOwned()
			Part.Gather(Store, TendedDays)
		EndIf
	EndWhile
EndFunction

Function Keep(BSC_Crop akCrop, Int aiDays)
	If aiDays > 0
		Store.AddItem(akCrop.Item, aiDays * akCrop.Yield, True)
	EndIf
EndFunction
