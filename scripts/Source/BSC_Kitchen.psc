ScriptName BSC_Kitchen Extends BSC_Service
{Order book of the chef: a dish that is ordered is served at once at the table of the dining hall, where the guests join in and pay for their plate.}

BSC_Household Property Household Auto
Message Property Menu Auto
{One button per dish, then one to leave.}
Int[] Property Prices Auto
{What the ingredients of each dish cost.}
Potion[] Property Meals Auto
{What the player eats, in the order of the buttons.}
ObjectReference[] Property Dishes Auto
{Enable parent of what stands on the table for each dish.}
ObjectReference Property Laid Auto
{Enable parent of what lets the player eat.}
GlobalVariable Property Served Auto
{1 while the meal is on the table: the guests come and sit down.}
Float Property MealHours = 3.0 Auto
Message Property TooPoorMessage Auto
{Receives the price.}
Message Property ServedMessage Auto
Message Property EatenMessage Auto
Message Property AlreadyEatenMessage Auto
Message Property ColdMessage Auto
{The table was cleared before the player came.}

; Dish on the table, below 0 when there is none.
Int Ordered = -1
Bool Eaten = False
; In days, like the clock of the game.
Float NextStepAt = 0.0

; The game may have missed the hour while the player was away.
Function Use()
	MoveOn()
	Parent.Use()
EndFunction

Bool Function Serve()
	Int Dish = Menu.Show()
	If Dish < 0 || Dish >= Meals.Length
		Return False
	EndIf
	If !BSC_Purse.Pay(Prices[Dish])
		TooPoorMessage.Show(Prices[Dish])
		Return False
	EndIf

	; Still there when the hours were slept through.
	If Ordered >= 0 && !Eaten
		ColdMessage.Show()
	EndIf
	ClearTable()
	LayTable(Dish)
	Return True
EndFunction

Event OnUpdateGameTime()
	MoveOn()
EndEvent

; The meal is over after a few hours. The next step is set before anything else: a second call must find it.
Function MoveOn()
	Float Now = Utility.GetCurrentGameTime()
	; An update may come a few minutes early.
	If Ordered < 0 || Now < NextStepAt - 0.005
		Return
	EndIf
	NextStepAt = Now + MealHours / 24.0

	If Served.GetValueInt() == 0
		; Ordered with version 0.3.0 or before, which took half an hour to cook.
		LayTable(Ordered)
	Else
		If !Eaten
			ColdMessage.Show()
		EndIf
		ClearTable()
	EndIf
EndFunction

; Ordered comes last: until then, whoever wakes up in the middle finds nothing to do.
Function LayTable(Int aiDish)
	Eaten = False
	NextStepAt = Utility.GetCurrentGameTime() + MealHours / 24.0
	RegisterForSingleUpdateGameTime(MealHours)
	Served.SetValueInt(1)
	Ordered = aiDish
	Laid.EnableNoWait()
	Dishes[Ordered].EnableNoWait()
	ServedMessage.Show()
	Household.SellMeal()
	Household.Reconsider()
	BSC_TableService Service = BSC_TableService.Get()
	If Service
		Service.MealLaid()
	EndIf
EndFunction

Function ClearTable()
	If Ordered < 0
		Return
	EndIf
	Int Dish = Ordered
	Ordered = -1
	Served.SetValueInt(0)
	Laid.DisableNoWait()
	; It returns once this is done: the next meal may be laid right after, and with the same dish.
	Dishes[Dish].Disable()
	Household.Reconsider()
EndFunction

; Asked by the plate of the player.
Function Eat()
	If Ordered < 0
		Return
	EndIf
	If Eaten
		AlreadyEatenMessage.Show()
		Return
	EndIf
	Eaten = True
	Give(Meals[Ordered])
	EatenMessage.Show()
EndFunction
