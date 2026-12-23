ScriptName BSC_GardenPart Extends BSC_Section
{One of the five parts of the Terraced Gardens: its beds are planted when it is bought.}

FormList Property Beds Auto

Function Apply()
	Parent.Apply()
	Bool Open = IsOwned()
	Int Index = Beds.GetSize()
	While Index > 0
		Index -= 1
		(Beds.GetAt(Index) as BSC_GardenBed).Open(Open)
	EndWhile
EndFunction

; A bed holds a crop as long as its part is bought.
Bool Function IsUpToDate()
	If !Parent.IsUpToDate()
		Return False
	EndIf
	Bool Open = IsOwned()
	Int Index = Beds.GetSize()
	While Index > 0
		Index -= 1
		If ((Beds.GetAt(Index) as BSC_GardenBed).GetCrop() != None) != Open
			Return False
		EndIf
	EndWhile
	Return True
EndFunction

; Every bed is planted with the same crop, or with the one it had at first.
Function Sow(BSC_Crop akCrop)
	Int Index = Beds.GetSize()
	While Index > 0
		Index -= 1
		BSC_GardenBed Bed = Beds.GetAt(Index) as BSC_GardenBed
		If akCrop
			Bed.Sow(akCrop)
		Else
			Bed.Sow(Bed.FirstCrop)
		EndIf
	EndWhile
EndFunction

; Harvests of the whole part, put in one place. A crop that grows in several beds is counted first: each item is given once.
; Returns the number of items.
Int Function Gather(ObjectReference akTo, Int aiMostDays)
	Form[] Items = new Form[32]
	Int[] Counts = new Int[32]
	Int Kinds = 0
	Int Total = 0
	Float Now = Utility.GetCurrentGameTime()
	Int Index = Beds.GetSize()
	While Index > 0
		Index -= 1
		BSC_GardenBed Bed = Beds.GetAt(Index) as BSC_GardenBed
		Int Days = Bed.TakeDays(Now, aiMostDays)
		If Days > 0
			BSC_Crop Crop = Bed.GetCrop()
			Int Kind = Items.Find(Crop.Item)
			If Kind < 0
				Kind = Kinds
				Items[Kind] = Crop.Item
				Kinds += 1
			EndIf
			Counts[Kind] = Counts[Kind] + Days * Crop.Yield
			Total += Days * Crop.Yield
		EndIf
	EndWhile

	While Kinds > 0
		Kinds -= 1
		akTo.AddItem(Items[Kinds], Counts[Kinds])
	EndWhile
	Return Total
EndFunction
