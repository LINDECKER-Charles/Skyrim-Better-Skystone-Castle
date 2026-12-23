ScriptName BSC_HallMove Extends ObjectReference
{Closes the Display Hall of the castle, that the gallery of the guests replaces. In a new game it is closed from the start. In a save of an earlier version, its
door in the armory opens on it one last time: whatever the player left there goes into the chest at the entrance of the gallery while he looks around, then the
same door leads to the gallery for good. It stands in the Display Hall: the game only tells what a room holds while the player is in it.}

ObjectReference Property Chest Auto
{In the gallery, shown once it holds something.}

Bool Done
Bool Busy

BSC_HallMove Function Get() Global
	Return Game.GetFormFromFile(0x0F0080, BSC_Hall.PluginName()) as BSC_HallMove
EndFunction

; BSC_DisplayHallOpen: the old door of the armory shows while it is on, the one of the gallery while it is off.
ObjectReference Function Passage() Global
	Return Game.GetFormFromFile(0x0F0081, BSC_Hall.PluginName()) as ObjectReference
EndFunction

; For a save that knew the Display Hall. Needs no script on any reference: those that such a save has just met may not have theirs yet.
Function Reopen() Global
	ObjectReference Open = Passage()
	If Open
		Open.Enable()
		Debug.Notification("The door of the armory opens on the Display Hall one last time: what I left there will be carried to the gallery.")
	EndIf
EndFunction

Event OnCellAttach()
	Move()
EndEvent

; For whoever hears that a game was loaded: a save made inside sends no OnCellAttach.
Function Loaded()
	Busy = False
	If Game.GetPlayer().GetParentCell() == GetParentCell()
		Move()
	EndIf
EndFunction

Function Move()
	If Done || Busy || !Chest
		Return
	EndIf
	Busy = True
	; The scripts of the game hang the weapons and dress the mannequins again on each arrival: they go first.
	Utility.Wait(2.0)
	Cell Room = GetParentCell()
	If Room.IsAttached()
		EmptyChests(Room)
		Undress(Room)
		TakeDown(Room)
		Gather(Room, Chest, Self, 0.0)
		; He may have left meanwhile, and the room no longer counts what it holds: the next visit takes the rest.
		Done = Room.IsAttached()
	EndIf
	Busy = False
	Show(Chest)
	If Done
		Passage().Disable()
		If Chest.GetNumItems() > 0
			Debug.Notification("What the Display Hall held is in the chest at the entrance of the gallery. The hall is closed.")
		Else
			Debug.Notification("The Display Hall is empty and closed: the gallery takes its place.")
		EndIf
	EndIf
EndFunction

Function Show(ObjectReference akChest) Global
	If akChest.GetNumItems() > 0
		akChest.Enable()
	EndIf
EndFunction

Function EmptyChests(Cell akRoom)
	Int Index = akRoom.GetNumRefs(28)
	While Index > 0
		Index -= 1
		ObjectReference Box = akRoom.GetNthRef(Index, 28)
		If Box && Box.GetNumItems() > 0
			Box.RemoveAllItems(Chest, True, True)
		EndIf
	EndWhile
EndFunction

; What a mannequin remembers would be made anew the next time it dresses.
Function Undress(Cell akRoom)
	Int Index = akRoom.GetNumRefs(43)
	While Index > 0
		Index -= 1
		MannequinActivatorSCRIPT Body = akRoom.GetNthRef(Index, 43) as MannequinActivatorSCRIPT
		If Body
			(Body as ObjectReference).RemoveAllItems(Chest, True, True)
			Body.ArmorSlot01 = None
			Body.ArmorSlot02 = None
			Body.ArmorSlot03 = None
			Body.ArmorSlot04 = None
			Body.ArmorSlot05 = None
			Body.ArmorSlot06 = None
			Body.ArmorSlot07 = None
			Body.ArmorSlot08 = None
			Body.ArmorSlot09 = None
			Body.ArmorSlot10 = None
		EndIf
	EndWhile
EndFunction

; The stands of the castle and of the game destroy what is set on them, and only remember that they show it. Each gives back one of what it stands for.
; What hangs on a rack is a thing of its own: Gather picks it up.
Function TakeDown(Cell akRoom)
	Int Index = akRoom.GetNumRefs(24)
	While Index > 0
		Index -= 1
		TakeFrom(akRoom.GetNthRef(Index, 24))
	EndWhile
EndFunction

Function TakeFrom(ObjectReference akStand)
	LA_ArmorHolderScript OfArmor = akStand as LA_ArmorHolderScript
	LA_WeaponHolderScript OfWeapon = akStand as LA_WeaponHolderScript
	LA_GemHolderScript OfGem = akStand as LA_GemHolderScript
	LA_DragonClawHolderScript OfThing = akStand as LA_DragonClawHolderScript
	LA_DBMaskHolderScript OfMiraak = akStand as LA_DBMaskHolderScript
	LA_MaskBust OfMask = akStand as LA_MaskBust
	dunLabyrinthianMaskBustSCRIPT OfPriest = akStand as dunLabyrinthianMaskBustSCRIPT
	dunLabyrinthianUltraMaskBustSCRIPT OfKonahrik = akStand as dunLabyrinthianUltraMaskBustSCRIPT
	If OfArmor && OfArmor.isPlaced
		OfArmor.isPlaced = False
		GiveBack(akStand, OfArmor.ClawToPlace)
	ElseIf OfWeapon && OfWeapon.isPlaced
		OfWeapon.isPlaced = False
		GiveBack(akStand, OfWeapon.ClawToPlace)
	ElseIf OfGem && OfGem.isPlaced
		OfGem.isPlaced = False
		GiveBack(akStand, OfGem.ClawToPlace)
	ElseIf OfThing && OfThing.isPlaced
		OfThing.isPlaced = False
		GiveBack(akStand, OfThing.ClawToPlace)
	ElseIf OfMiraak && OfMiraak.isPlaced != 0
		Form Mask = MaskOf(OfMiraak)
		OfMiraak.isPlaced = 0
		GiveBack(akStand, Mask)
	ElseIf OfMask
		Try(akStand, OfMask.myMask)
	ElseIf OfPriest
		Try(akStand, OfPriest.myMask)
	ElseIf OfKonahrik && OfKonahrik.placed
		OfKonahrik.placed = False
		Chest.AddItem(OfKonahrik.ArmorDragonPriestMaskUltraHelmet, 1, True)
	EndIf
EndFunction

Function GiveBack(ObjectReference akStand, Form akItem)
	If akItem
		Chest.AddItem(akItem, 1, True)
	EndIf
	ObjectReference Shown = akStand.GetLinkedRef()
	If Shown
		Shown.DisableNoWait()
	EndIf
EndFunction

; By the number that the stand of the masks of Miraak remembers.
Form Function MaskOf(LA_DBMaskHolderScript akStand)
	If akStand.isPlaced == 1
		Return akStand.DLC2MKMiraakMask1L
	ElseIf akStand.isPlaced == 2
		Return akStand.DLC2MKMiraakMask2L
	ElseIf akStand.isPlaced == 3
		Return akStand.DLC2MKMiraakMask3L
	ElseIf akStand.isPlaced == 4
		Return akStand.DLC2MKMiraakMask1H
	ElseIf akStand.isPlaced == 5
		Return akStand.DLC2MKMiraakMask2H
	EndIf
	Return akStand.DLC2MKMiraakMask3H
EndFunction

; A bust does not tell whether it wears its mask. The chest offers it one: a bust that had none takes it, one that had its own hands that over.
Function Try(ObjectReference akBust, Form akMask)
	If !akMask
		Return
	EndIf
	Chest.AddItem(akMask, 1, True)
	Int Before = Chest.GetItemCount(akMask)
	akBust.Activate(Chest)
	Int After = CountOnceChanged(akMask, Before)
	If After < Before
		akBust.Activate(Chest)
		CountOnceChanged(akMask, After)
	EndIf
	; The one that was offered never existed. Nobody answered: the chest still holds it.
	Chest.RemoveItem(akMask, 1, True)
EndFunction

Int Function CountOnceChanged(Form akItem, Int aiCount)
	Int Tries = 30
	While Tries > 0 && Chest.GetItemCount(akItem) == aiCount
		Tries -= 1
		Utility.Wait(0.1)
	EndWhile
	Return Chest.GetItemCount(akItem)
EndFunction

; What lies on the floor, on a table or on a rack and was not there from the start goes into the chest. Followers left in the room come to a place of the
; caller. Only what is further than afBeyond from that place: the gallery shares its cell with the floors of the former Collection Hall.
Function Gather(Cell akRoom, ObjectReference akChest, ObjectReference akPlace, Float afBeyond) Global
	Collect(akRoom, 41, akChest, akPlace, afBeyond) ; weapons
	Collect(akRoom, 26, akChest, akPlace, afBeyond) ; armor and jewels
	Collect(akRoom, 42, akChest, akPlace, afBeyond) ; ammunition
	Collect(akRoom, 32, akChest, akPlace, afBeyond) ; miscellaneous
	Collect(akRoom, 27, akChest, akPlace, afBeyond) ; books
	Collect(akRoom, 46, akChest, akPlace, afBeyond) ; potions and food
	Collect(akRoom, 30, akChest, akPlace, afBeyond) ; ingredients
	Collect(akRoom, 52, akChest, akPlace, afBeyond) ; soul gems
	Collect(akRoom, 45, akChest, akPlace, afBeyond) ; keys
	Collect(akRoom, 23, akChest, akPlace, afBeyond) ; scrolls
	Collect(akRoom, 31, akChest, akPlace, afBeyond) ; torches
	Int Index = akRoom.GetNumRefs(43)
	While Index > 0
		Index -= 1
		Actor Who = akRoom.GetNthRef(Index, 43) as Actor
		If Who && Who.IsPlayerTeammate() && (afBeyond <= 0.0 || Who.GetDistance(akPlace) > afBeyond)
			Who.MoveTo(akPlace)
		EndIf
	EndWhile
EndFunction

Function Collect(Cell akRoom, Int aiType, ObjectReference akChest, ObjectReference akPlace, Float afBeyond) Global
	Int Index = akRoom.GetNumRefs(aiType)
	While Index > 0
		Index -= 1
		ObjectReference Piece = akRoom.GetNthRef(Index, aiType)
		If Piece && !Piece.IsDisabled() && WasBrought(Piece, akPlace) && (afBeyond <= 0.0 || Piece.GetDistance(akPlace) > afBeyond)
			akChest.AddItem(Piece, 1, True)
		EndIf
	EndWhile
EndFunction

; False for the scenery: placed by the castle, by this mod, or by a light plugin (FE), which are never told apart. The first two digits of a number say which
; plugin it comes from. A thing made during the game starts with FF, and one that belongs elsewhere was carried here.
Bool Function WasBrought(ObjectReference akPiece, ObjectReference akOurs) Global
	Int Origin = akPiece.GetFormID() / 0x1000000
	Return Origin != -1 && Origin != akOurs.GetFormID() / 0x1000000 && Origin != Game.GetFormFromFile(0x3EEDE2, "SkystoneCastle.esp").GetFormID() / 0x1000000
EndFunction
