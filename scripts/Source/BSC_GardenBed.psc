ScriptName BSC_GardenBed Extends BSC_Usable
{A bed of the Terraced Gardens. It gives one harvest a day of what the player chose to grow there. Nothing runs meanwhile: the days are counted
when someone picks.}

BSC_Gardens Property Gardens Auto
BSC_GardenPart Property Part Auto
{Part of the gardens where it stands.}
BSC_Crop Property FirstCrop Auto
{What grows there until the player chooses.}
Float Property Height Auto
{Of the soil, over the bed.}

; What the player chose, and what stands in the bed: the second follows the first a moment later.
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
	ElseIf !Gardens.IsTended() && IsRipe()
		Pick()
	Else
		BSC_Crop Choice = Gardens.ChooseCrop()
		If Choice
			Sow(Choice)
		EndIf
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

; What was ripe goes to the store first: changing one's mind costs the day that has begun, nothing more.
Function Sow(BSC_Crop akCrop)
	If akCrop == Sown
		Return
	EndIf
	If Sown
		Gardens.Keep(Sown, TakeDays(Utility.GetCurrentGameTime(), Gardens.GetMostDays()))
	EndIf
	Sown = akCrop
	PickedAt = Utility.GetCurrentGameTime()
	Refresh()
EndFunction

; The part was bought or taken back.
Function Open(Bool abOpen)
	If !abOpen
		Sown = None
	ElseIf !Sown
		Sown = FirstCrop
		PickedAt = Utility.GetCurrentGameTime()
	EndIf
	Refresh()
EndFunction

; The first part is bought from the garden of the castle: its beds are planted when the player comes in.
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
