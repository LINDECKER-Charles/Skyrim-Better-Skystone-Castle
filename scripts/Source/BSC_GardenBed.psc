ScriptName BSC_GardenBed Extends BSC_Usable
{A bed of the Terraced Gardens: three spots of soil, bare until the player plants something there. Three plants of the game then come up, a day later, for the player to
pick; they grow again every three days, as in the planters of Hearthfire. What the gardener brings in is counted apart, by days, whatever the player picks.}

BSC_Gardens Property Gardens Auto
BSC_GardenPart Property Part Auto
{Part of the gardens where it stands.}
Float Property Height Auto
{Of the soil, over the bed. Only the first version used it: the plants now stand on their soil.}

; A save knows the variables below by their names: none of them may change.
; What the player planted, None in a bare bed, and what stands there: the second follows the first.
BSC_Crop Sown
BSC_Crop Standing
ObjectReference[] Plants
Bool Busy
; Game day of the last harvest of the gardener.
Float PickedAt

; Game day when it was planted, and when the plants that stand there came up. Both are 0 in a save of the first version, whose six plants only opened the menu of the
; bed: they are older than any real one, so three real plants of the same crop, already grown, take their place.
Float SownAt
Float GrownAt
; Something was asked since the last look at the bed.
Bool Changed

Int Property SpotCount = 3 AutoReadOnly Hidden
; In days, those of Hearthfire.
Float Property GrowDays = 1.0 AutoReadOnly Hidden
Float Property RegrowDays = 3.0 AutoReadOnly Hidden

Function Use()
	If !Part.IsOwned()
		Part.Propose()
	ElseIf !Sown
		Plant()
	Else
		Tend()
	EndIf
EndFunction

Function Plant()
	BSC_GardenBed[] Here = new BSC_GardenBed[2]
	Here[0] = Self
	BSC_GardenBag.Get().Fill(Here)
EndFunction

Function Tend()
	BSC_GardenBag Bag = BSC_GardenBag.Get()
	Int Choice = Bag.BedMenu.Show()
	If Choice == 0
		Plant()
	ElseIf Choice == 1
		Uproot(Game.GetPlayer())
		Bag.ClearedMessage.Show()
	EndIf
EndFunction

BSC_Crop Function GetCrop()
	Return Sown
EndFunction

; Number of harvests of the gardener since the last time, which are then taken. The hours of a day that has begun are kept.
Int Function TakeDays(Float afNow, Int aiMost)
	Int Days = Math.Floor(afNow - PickedAt)
	If !Sown || Days <= 0
		Return 0
	ElseIf Days > aiMost
		PickedAt = afNow
		Return aiMost
	EndIf
	PickedAt += Days
	Return Days
EndFunction

; False when that grows there already.
Bool Function Sow(BSC_Crop akCrop)
	If akCrop == Sown
		Return False
	EndIf
	Uproot(Game.GetPlayer())
	SownAt = Utility.GetCurrentGameTime()
	PickedAt = SownAt
	Sown = akCrop
	Part.Forget()
	Refresh()
	Return True
EndFunction

; What the gardener had ready goes to the store, and what was planted to akTo: changing one's mind costs the day that has begun, nothing more.
Function Uproot(ObjectReference akTo)
	If !Sown
		Return
	EndIf
	Gardens.Keep(Sown, TakeDays(Utility.GetCurrentGameTime(), Gardens.GetMostDays()))
	akTo.AddItem(Sown.Item, 1, True)
	Sown = None
	Part.Forget()
	Refresh()
EndFunction

; The part was bought or taken back, or a game was loaded a moment ago. It has bare beds each time it is bought.
Function Open(Bool abOpen)
	; A save made while the plants came up may not give the running call back: no other one would ever start.
	Busy = False
	If !abOpen
		Uproot(Gardens.Store)
	EndIf
	Refresh()
EndFunction

; Whatever happened while the player was away shows when they come in.
Event OnLoad()
	Refresh()
EndEvent

; The player waited, or slept, beside it.
Event OnUpdateGameTime()
	Refresh()
EndEvent

Function Refresh()
	Changed = True
	RegisterForSingleUpdate(0.1)
EndFunction

; Each bed grows on its own: a whole part takes no longer than one bed.
Event OnUpdate()
	If Busy
		Return
	EndIf
	Busy = True
	While Changed
		Changed = False
		Show()
	EndWhile
	Busy = False
EndEvent

; What stands there becomes what should stand there by now.
Function Show()
	BSC_Crop Wanted = Sown
	Float Now = Utility.GetCurrentGameTime()
	; Something else, or the same planted again, or three days old: whatever was picked grows again. This also takes away the plants of the first version.
	If (Plants || Standing) && (Standing != Wanted || GrownAt <= SownAt || Now - GrownAt >= RegrowDays)
		Clear()
	EndIf
	; Nothing is placed around a bed that is not there: that waits until it shows.
	If !Is3DLoaded()
		Return
	EndIf

	BSC_GardenSoil[] Spots = GetSpots()
	Int Index = 0
	While Index < SpotCount
		Spots[Index].Show(Wanted as Bool)
		Index += 1
	EndWhile
	If !Wanted
		Return
	EndIf

	Float Next = SownAt + GrowDays
	If Now >= Next
		If !Standing
			Grow(Wanted, Spots, Now)
		EndIf
		Next = GrownAt + RegrowDays
	EndIf
	; In hours, a little late rather than a little early.
	RegisterForSingleUpdateGameTime((Next - Now) * 24.0 + 0.1)
EndFunction

; The list gives each bed, then its spots.
BSC_GardenSoil[] Function GetSpots()
	FormList All = BSC_GardenBag.GetSpots()
	Int First = All.Find(Self) + 1
	BSC_GardenSoil[] Spots = new BSC_GardenSoil[3]
	Int Index = 0
	While Index < SpotCount
		Spots[Index] = All.GetAt(First + Index) as BSC_GardenSoil
		Index += 1
	EndWhile
	Return Spots
EndFunction

Function Clear()
	Int Index = 0
	If Plants
		Index = Plants.Length
	EndIf
	While Index > 0
		Index -= 1
		If Plants[Index]
			Plants[Index].DisableNoWait()
			Plants[Index].Delete()
			Plants[Index] = None
		EndIf
	EndWhile
	ObjectReference[] Nothing ; an empty list: the game cannot cast a None written here into one
	Plants = Nothing
	Standing = None
EndFunction

; The plants of the game themselves, without a script of ours: picking them is the business of the game.
Function Grow(BSC_Crop akCrop, BSC_GardenSoil[] akSpots, Float afNow)
	Form Kind = BSC_GardenBag.Get().PlantOf(akCrop)
	Plants = new ObjectReference[3]
	Int Index = 0
	While Index < SpotCount
		ObjectReference Sprout = akSpots[Index].PlaceAtMe(Kind, 1, False, True)
		Plants[Index] = Sprout
		Sprout.SetScale(akCrop.Size)
		Sprout.EnableNoWait()
		Index += 1
	EndWhile
	GrownAt = afNow
	Standing = akCrop
EndFunction
