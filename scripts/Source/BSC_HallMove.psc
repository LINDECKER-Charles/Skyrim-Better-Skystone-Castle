ScriptName BSC_HallMove Extends BSC_LastVisit
{Closes the Display Hall of the castle, that the gallery of the guests replaces. Its door in the armory stays open for one last visit, during which whatever the
player left there goes to the entrance of the gallery, then the same door leads to the gallery for good. The plugin starts with the hall open: only a new game,
where nobody can have been there, closes it unseen. It stands in the Display Hall.}

BSC_HallMove Function Get() Global
	Return Game.GetFormFromFile(0x0F0080, BSC_Hall.PluginName()) as BSC_HallMove
EndFunction

; Optional.
String Function UnofficialPatch() Global
	Return "unofficial skyrim special edition patch.esp"
EndFunction

; BSC_DisplayHallOpen: the old door of the armory shows while it is on, the one of the gallery while it is off.
ObjectReference Function Passage() Global
	Return Game.GetFormFromFile(0x0F0081, BSC_Hall.PluginName()) as ObjectReference
EndFunction

; BSC_DisplayHallVisit: the old door of the stairs, where the other door of the hall leads, is only there while the player is inside.
ObjectReference Function OtherWayOut() Global
	Return Game.GetFormFromFile(0x0F0083, BSC_Hall.PluginName()) as ObjectReference
EndFunction

; Also the first time that a save meets this version.
Event OnInit()
	If IsNewGame()
		Done = True
		SetWays(False)
	Else
		Loaded()
	EndIf
EndEvent

; The first minutes of the first day, at the first level, without the key of the castle. In doubt, no: an empty hall closes after one visit.
Bool Function IsNewGame()
	Return Utility.GetCurrentGameTime() < 1.5 && Game.GetRealHoursPassed() < 0.05 && Game.GetPlayer().GetLevel() == 1 && !BSC_Castle.IsOwned()
EndFunction

; For whoever hears that a game was loaded: a save made inside sends no OnCellAttach.
Function Loaded()
	SetWays(IsHere())
	If IsHere()
		RegisterForSingleUpdate(1.0)
	EndIf
EndFunction

Event OnCellAttach()
	SetWays(True)
	Begin()
EndEvent

Event OnCellDetach()
	Left = True
	SetWays(False)
EndEvent

; Whoever is inside finds both doors open, whatever brought him there. They only change behind him.
Function SetWays(Bool abInside)
	If abInside
		Passage().Enable()
		OtherWayOut().Enable()
	Else
		OtherWayOut().Disable()
		If Done
			Passage().Disable()
		EndIf
	EndIf
EndFunction

Function Greet()
	Debug.Notification("What I left in the Display Hall is being carried to the gallery: I wait here for a minute.")
EndFunction

Function Tell()
	If !Done && Left
		Debug.Notification("I left too early: the Display Hall is not emptied. I go back in and wait for a minute.")
		Debug.Notification("The gallery has another door, up the stairs of the main hall.")
	ElseIf !Done
		Debug.Notification("Something in the Display Hall cannot be carried: the hall stays open until I take it myself.")
	Else
		If Laid > 0 || Chest.GetNumItems() > 0
			Debug.Notification("What the Display Hall held is at the entrance of the gallery, in the chest and beside it.")
		EndIf
		Debug.Notification("The Display Hall is empty: I go out, and the same door leads to the gallery from now on.")
	EndIf
EndFunction

Function Carry(Cell akRoom, Int aiVisit)
	EmptyChests(akRoom, aiVisit)
	Undress(akRoom, aiVisit)
	TakeDown(akRoom, aiVisit)
	Gather(akRoom, aiVisit)
	SendPeople(akRoom, aiVisit)
EndFunction

Int Function CountRest(Cell akRoom)
	Return CountLoose(akRoom) + CountFull(akRoom, 28, False) + CountFull(akRoom, 43, True)
EndFunction

; Containers, or mannequins, that still hold something.
Int Function CountFull(Cell akRoom, Int aiKind, Bool abMannequins)
	Int Count = 0
	Int Index = akRoom.GetNumRefs(aiKind)
	While Index > 0 && !Left
		Index -= 1
		ObjectReference Holder = akRoom.GetNthRef(Index, aiKind)
		If Holder && Holder.GetNumItems() > 0
			If !abMannequins || Holder as MannequinActivatorSCRIPT
				Count += 1
			EndIf
		EndIf
	EndWhile
	Return Count
EndFunction

Function EmptyChests(Cell akRoom, Int aiVisit)
	Int Index = akRoom.GetNumRefs(28)
	While Index > 0 && Continues(aiVisit)
		Index -= 1
		ObjectReference Box = akRoom.GetNthRef(Index, 28)
		If Box && Box.GetNumItems() > 0 && GoesOn(aiVisit)
			Box.RemoveAllItems(Chest, True, True)
		EndIf
	EndWhile
EndFunction

; What a mannequin remembers would be made anew the next time it dresses.
Function Undress(Cell akRoom, Int aiVisit)
	Int Index = akRoom.GetNumRefs(43)
	While Index > 0 && Continues(aiVisit)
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
; What hangs on a rack is a thing of its own: Gather picks it up. One activator of the hall in seven is a stand.
; The stand forgets last: a visit that dies in between gives a second one the next time, and loses none.
Function TakeDown(Cell akRoom, Int aiVisit)
	Int Index = akRoom.GetNumRefs(24)
	While Index > 0 && Continues(aiVisit)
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
		GiveBack(akStand, OfArmor.ClawToPlace)
		OfArmor.isPlaced = False
	ElseIf OfWeapon && OfWeapon.isPlaced
		GiveBack(akStand, OfWeapon.ClawToPlace)
		OfWeapon.isPlaced = False
	ElseIf OfGem && OfGem.isPlaced
		GiveBack(akStand, OfGem.ClawToPlace)
		OfGem.isPlaced = False
	ElseIf OfThing && OfThing.isPlaced
		GiveBack(akStand, OfThing.ClawToPlace)
		OfThing.isPlaced = False
	ElseIf OfMiraak && OfMiraak.isPlaced != 0
		GiveBack(akStand, MaskOf(OfMiraak))
		OfMiraak.isPlaced = 0
	ElseIf OfMask
		Try(akStand, OfMask.myMask)
	ElseIf OfPriest
		Try(akStand, OfPriest.myMask)
	ElseIf OfKonahrik && OfKonahrik.placed
		TakeKonahrik(OfKonahrik.ArmorDragonPriestMaskUltraHelmet)
		OfKonahrik.placed = False
	EndIf
EndFunction

; The unofficial patch keeps the mask in a chest of its own, where the game destroys it. Asked for by number, as that patch does: without it, None.
Function TakeKonahrik(Form akMask)
	ObjectReference Kept = Game.GetFormFromFile(0x03B9F3, UnofficialPatch()) as ObjectReference
	If Kept && Kept.GetItemCount(akMask) > 0
		Kept.RemoveItem(akMask, 1, True, Chest)
	Else
		Chest.AddItem(akMask, 1, True)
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

; A bust does not tell whether it wears its mask. The chest offers it one: a bust that had none takes it, one that had its own hands that over. With the
; unofficial patch, a bust that has no chest of that patch destroys what it should hand over: it says nothing, then takes the mask that is offered again. The
; chest is put right by the count: one mask more than before if the bust wore one, as many otherwise.
Function Try(ObjectReference akBust, Form akMask)
	If !akMask
		Return
	EndIf
	Int Before = Chest.GetItemCount(akMask)
	Int Wanted = Before
	Chest.AddItem(akMask, 1, True)
	Int After = Ask(akBust, akMask)
	If After > Before + 1
		Wanted = Before + 1
	ElseIf After == Before + 1
		After = Ask(akBust, akMask)
		If After == Before + 1
			Unsure += 1 ; it does not answer at all: the hall stays open
		Else
			Wanted = Before + 1
		EndIf
	EndIf
	If After <= Before
		After = Ask(akBust, akMask) ; it wears the one that was offered
	EndIf
	If After > Wanted
		Chest.RemoveItem(akMask, After - Wanted, True)
	ElseIf After < Wanted
		Chest.AddItem(akMask, Wanted - After, True)
	EndIf
EndFunction

; How many the chest holds once the bust has answered.
Int Function Ask(ObjectReference akBust, Form akMask)
	Int Before = Chest.GetItemCount(akMask)
	akBust.Activate(Chest)
	Return CountOnceChanged(akMask, Before)
EndFunction

Int Function CountOnceChanged(Form akItem, Int aiCount)
	Int Tries = 30
	While Tries > 0 && Chest.GetItemCount(akItem) == aiCount
		Tries -= 1
		Utility.Wait(0.1)
	EndWhile
	Return Chest.GetItemCount(akItem)
EndFunction
