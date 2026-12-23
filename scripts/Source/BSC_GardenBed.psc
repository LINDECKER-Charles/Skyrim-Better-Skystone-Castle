ScriptName BSC_GardenBed Extends BSC_Usable
{A bed of the Terraced Gardens, bare until the player plants something there. It then gives one harvest of it a day. Nothing runs meanwhile: the days are counted
when someone picks.}

BSC_Gardens Property Gardens Auto
BSC_GardenPart Property Part Auto
{Part of the gardens where it stands.}
Float Property Height Auto
{Of the soil, over the bed.}

; A save knows the variables below by their names: none of them may change.
; What the player planted, None in a bare bed, and what stands there: the second follows the first a moment later.
BSC_Crop Sown
BSC_Crop Standing
ObjectReference[] Plants
Bool Busy
; Game day of the last harvest.
Float PickedAt

; Six plants in two rows, along the length of the bed.
Int Property PlantCount = 6 AutoReadOnly Hidden
Float Property Step = 36.0 AutoReadOnly Hidden
Float Property RowOffset = 13.0 AutoReadOnly Hidden

Function Use()
	If !Part.IsOwned()
		Part.Propose()
	ElseIf !Sown
		Plant()
	ElseIf !Gardens.IsTended() && IsRipe()
		Pick()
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

Bool Function IsRipe()
	Return Sown && Utility.GetCurrentGameTime() - PickedAt >= 1.0
EndFunction

; By hand: a bed that nobody tends waits with one harvest, however long the player was away.
Function Pick()
	Int Days = TakeDays(Utility.GetCurrentGameTime(), 1)
	If Days > 0
		Game.GetPlayer().AddItem(Sown.Item, Days * Sown.Yield)
	EndIf
EndFunction

; Number of harvests since the last time, which are then taken. The hours of a day that has begun are kept.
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
	Sown = akCrop
	PickedAt = Utility.GetCurrentGameTime()
	Refresh()
	Return True
EndFunction

; What was ripe goes to the store, and what was planted to akTo: changing one's mind costs the day that has begun, nothing more.
Function Uproot(ObjectReference akTo)
	If !Sown
		Return
	EndIf
	Gardens.Keep(Sown, TakeDays(Utility.GetCurrentGameTime(), Gardens.GetMostDays()))
	akTo.AddItem(Sown.Item, 1, True)
	Sown = None
	Refresh()
EndFunction

; The part was bought or taken back. It has bare beds each time it is bought.
Function Open(Bool abOpen)
	If !abOpen
		Uproot(Gardens.Store)
	EndIf
	Refresh()
EndFunction

; A bed that was planted from afar, by the plan of its part, shows it when the player comes in.
Event OnLoad()
	Refresh()
EndEvent

Function Refresh()
	If Standing != Sown
		RegisterForSingleUpdate(0.1)
	EndIf
EndFunction

; Each bed grows on its own: a whole part takes no longer than one bed.
Event OnUpdate()
	If Busy
		Return
	EndIf
	Busy = True
	; Nothing is placed around a bed that is not there: it is planted when it shows.
	While Standing != Sown && (!Sown || Is3DLoaded())
		BSC_Crop Next = Sown
		Clear()
		If Next
			Grow(Next)
		EndIf
		Standing = Next
	EndWhile
	Busy = False
EndEvent

Function Clear()
	If !Plants
		Return
	EndIf
	Int Index = Plants.Length
	While Index > 0
		Index -= 1
		If Plants[Index]
			Plants[Index].DisableNoWait()
			Plants[Index].Delete()
			Plants[Index] = None
		EndIf
	EndWhile
EndFunction

Function Grow(BSC_Crop akCrop)
	Plants = new ObjectReference[6]
	Float Turn = GetAngleZ()
	Float Cosine = Math.Cos(Turn)
	Float Sine = Math.Sin(Turn)
	Int Index = 0
	While Index < PlantCount
		Float Along = (Index - (PlantCount - 1) / 2.0) * Step
		Float Across = RowOffset
		If Index % 2 == 1
			Across = -RowOffset
		EndIf
		ObjectReference Sprout = PlaceAtMe(akCrop.Plant, 1, False, True)
		(Sprout as BSC_GardenPlant).Bed = Self
		Sprout.SetScale(akCrop.Size)
		Sprout.SetPosition(X + Along * Cosine + Across * Sine, Y - Along * Sine + Across * Cosine, Z + Height)
		Sprout.SetAngle(0.0, 0.0, Turn + Index * 137.0)
		Sprout.EnableNoWait()
		Plants[Index] = Sprout
		Index += 1
	EndWhile
EndFunction
