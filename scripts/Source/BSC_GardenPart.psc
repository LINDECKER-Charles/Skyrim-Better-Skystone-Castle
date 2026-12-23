ScriptName BSC_GardenPart Extends BSC_Section
{One of the five parts of the Terraced Gardens. Its beds are bare when it is bought.}

FormList Property Beds Auto

; For the menu. Counted is False until this version has looked at the beds.
Bool Counted
Int Planted
Int BedCount
; Counts what is sown and cleared: a count that something overtook is not kept.
Int Changes

Function Apply()
	Parent.Apply()
	Bool Open = IsOwned()
	Int Index = Beds.GetSize()
	While Index > 0
		Index -= 1
		(Beds.GetAt(Index) as BSC_GardenBed).Open(Open)
	EndWhile
EndFunction

; Nothing grows in a part that is not bought. In one that is, the player decides.
Bool Function IsUpToDate()
	If !Parent.IsUpToDate()
		Return False
	ElseIf IsOwned()
		Return True
	EndIf
	Int Index = Beds.GetSize()
	While Index > 0
		Index -= 1
		If (Beds.GetAt(Index) as BSC_GardenBed).GetCrop()
			Return False
		EndIf
	EndWhile
	Return True
EndFunction

; A bed of this part was sown, or cleared.
Function Forget()
	Changes += 1
	Counted = False
EndFunction

; Counted again only after a bed has changed.
Int Function CountPlanted()
	If Counted
		Return Planted
	EndIf
	Int Before = Changes
	Bool Whole = True
	Form[] All = Beds.ToArray()
	Int Count = 0
	Int Index = All.Length
	While Index > 0
		Index -= 1
		BSC_GardenBed Bed = All[Index] as BSC_GardenBed
		If !Bed
			Whole = False ; its script comes a moment after the load
		ElseIf Bed.GetCrop()
			Count += 1
		EndIf
	EndWhile
	Planted = Count
	BedCount = All.Length
	Counted = Whole && Before == Changes ; last: whoever comes meanwhile counts too
	Return Count
EndFunction

; Call CountPlanted first.
Int Function CountBeds()
	Return BedCount
EndFunction

; The bare beds, then None: a part has 32 beds at most.
BSC_GardenBed[] Function GetBareBeds()
	BSC_GardenBed[] Bare = new BSC_GardenBed[33]
	Int Count = 0
	Int Size = Beds.GetSize()
	Int Index = 0
	While Index < Size
		BSC_GardenBed Bed = Beds.GetAt(Index) as BSC_GardenBed
		If !Bed.GetCrop()
			Bare[Count] = Bed
			Count += 1
		EndIf
		Index += 1
	EndWhile
	Return Bare
EndFunction

Function Uproot(ObjectReference akTo)
	Int Index = Beds.GetSize()
	While Index > 0
		Index -= 1
		(Beds.GetAt(Index) as BSC_GardenBed).Uproot(akTo)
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
