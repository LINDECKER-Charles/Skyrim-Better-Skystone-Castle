ScriptName BSC_GardenBag Extends ObjectReference
{What the player plants goes through this container, out of sight: it opens like the fertile soil of Hearthfire. Once it is closed, each thing that grows fills a
bed, and the rest comes back. One for all the gardens, looked up by FormID: the beds that a save already holds would never learn of a new property.}

FormList Property Items Auto
{Everything that can be planted.}
FormList Property Crops Auto
{What grows from it, each one a BSC_Crop. Entry N comes from entry N of Items: never reorder only one of the lists.}

Message Property PlantedMessage Auto
Message Property SomeBackMessage Auto
{Number: beds planted. The rest came back.}
Message Property RefusedMessage Auto
{Nothing was planted.}
Message Property FullMessage Auto
{Every bed of a part is planted.}
Message Property BedMenu Auto
{For a planted bed: plant something else, clear it, leave.}
Message Property ClearedMessage Auto

; Whoever opened it last is the one who plants.
Int Turn

; BSC_GardenBagRef
BSC_GardenBag Function Get() Global
	Return Game.GetFormFromFile(0x0F0090, BSC_Hall.PluginName()) as BSC_GardenBag
EndFunction

; The three spots of each bed, after it: BSC_GardenSpots.
FormList Function GetSpots() Global
	Return Game.GetFormFromFile(0x0F0091, BSC_Hall.PluginName()) as FormList
EndFunction

; The plants of the game, in the order of Items and Crops: BSC_GardenFlora. A save keeps the plants of the first version in its crops, so those do not say it.
FormList Function GetFlora() Global
	Return Game.GetFormFromFile(0x0F0092, BSC_Hall.PluginName()) as FormList
EndFunction

Form Function PlantOf(BSC_Crop akCrop)
	Return GetFlora().GetAt(Crops.Find(akCrop))
EndFunction

; Each bed takes one thing, in the order of the array, which ends with None.
Function Fill(BSC_GardenBed[] akBeds)
	Turn += 1
	Int Mine = Turn
	Actor Player = Game.GetPlayer()
	HandBack(Player) ; what a game that was cut short left here
	Activate(Player, True)
	WaitUntilClosed()
	; Opened again already: that handed back what was in it.
	If Mine != Turn || GetNumItems() == 0
		Return
	EndIf

	Int Planted = Plant(akBeds)
	If Mine != Turn
		Return
	EndIf
	Bool SomeLeft = GetNumItems() > 0
	HandBack(Player)
	If Planted == 0
		RefusedMessage.Show()
	ElseIf SomeLeft
		SomeBackMessage.Show(Planted)
	Else
		PlantedMessage.Show()
	EndIf
EndFunction

Function HandBack(Actor akPlayer)
	RemoveAllItems(akPlayer, True, True)
EndFunction

Function WaitUntilClosed()
	; Wait does not elapse while a menu pauses the game. The loop covers mods that keep the game running in menus.
	Utility.Wait(0.5)
	While UI.IsMenuOpen("ContainerMenu")
		Utility.Wait(0.5)
	EndWhile
EndFunction

; Returns the number of beds planted.
Int Function Plant(BSC_GardenBed[] akBeds)
	Form[] Kinds = GetContainerForms()
	Int Planted = 0
	Int Index = 0
	While Index < Kinds.Length && akBeds[Planted]
		BSC_Crop Crop = CropOf(Kinds[Index])
		If Crop
			Int Most = Planted + GetItemCount(Kinds[Index])
			Int Before = Planted
			While Planted < Most && akBeds[Planted]
				If akBeds[Planted].Sow(Crop)
					Planted += 1
				Else
					Most = Planted ; it grows there already
				EndIf
			EndWhile
			If Planted > Before
				RemoveItem(Kinds[Index], Planted - Before, True)
			EndIf
		EndIf
		Index += 1
	EndWhile
	Return Planted
EndFunction

; None for what does not grow in a bed.
BSC_Crop Function CropOf(Form akItem)
	Int Index = Items.Find(akItem)
	If Index < 0
		Return None
	EndIf
	Return Crops.GetAt(Index) as BSC_Crop
EndFunction
